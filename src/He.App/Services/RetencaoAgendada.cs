namespace He.App.Services;

/// Executa a purga de retenção diariamente no horário configurado (UTC).
/// Espelha o padrão do BackupAgendado: escopo novo por iteração, cancelamento tratado,
/// e falha logada sem derrubar o host — purge que falha não pode tirar o painel do ar.
public sealed class RetencaoAgendada(
    IServiceScopeFactory scopeFactory,
    IConfiguration cfg,
    ILogger<RetencaoAgendada> log) : BackgroundService
{
    private const int DiasPadrao = 365;
    private const int DiasMaximo = 3650;
    private const int HoraPadrao = 3;

    /// ConfigSeguro e não GetValue&lt;int&gt;: estas leituras ficam no topo do BackgroundService,
    /// fora de qualquer try. Valor não-numérico faria o serviço falhar e o StopHost do .NET 8+
    /// derrubaria o painel (mesma falha corrigida no BackupAgendado em e978738). Valor inválido
    /// vira o padrão com aviso — nunca desliga a purga em silêncio, que é obrigação de LGPD.
    internal static (int Dias, int Hora, IReadOnlyList<string> Avisos) LerConfiguracao(IConfiguration cfg)
    {
        var avisos = new List<string>();

        var dias = ConfigSeguro.Inteiro(cfg, DiasPadrao, minimo: 1, out var avisoDias, "Lgpd:RetencaoDias");
        if (avisoDias is not null) avisos.Add(avisoDias);
        if (dias > DiasMaximo)
        {
            avisos.Add($"Lgpd:RetencaoDias acima de {DiasMaximo} (recebido {dias}) — usando {DiasPadrao}.");
            dias = DiasPadrao;
        }

        var hora = ConfigSeguro.Inteiro(cfg, HoraPadrao, minimo: 0, out var avisoHora, "Lgpd:HoraPurgeUtc");
        if (avisoHora is not null) avisos.Add(avisoHora);
        if (hora > 23)
        {
            avisos.Add($"Lgpd:HoraPurgeUtc deve estar entre 0 e 23 (recebido {hora}) — usando {HoraPadrao}.");
            hora = HoraPadrao;
        }

        return (dias, hora, avisos);
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var (dias, hora, avisos) = LerConfiguracao(cfg);
        foreach (var aviso in avisos)
            log.LogWarning("Configuração de retenção LGPD corrigida: {Aviso}", aviso);

        while (!ct.IsCancellationRequested)
        {
            try { await Task.Delay(RetencaoService.AteProximaHora(DateTime.UtcNow, hora), ct); }
            catch (OperationCanceledException) { break; }

            try
            {
                using var scope = scopeFactory.CreateScope();
                var svc = scope.ServiceProvider.GetRequiredService<RetencaoService>();
                await svc.PurgarAsync(dias, ct);
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex) { log.LogError(ex, "Falha no purge de retenção LGPD"); }
        }
    }
}
