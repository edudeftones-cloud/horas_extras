namespace He.App.Services;

/// Backup consistente agendado (VACUUM INTO) com retenção, para o deploy sem sidecar.
/// Config: Backup:IntervaloHoras (24), Backup:RetencaoDias (30), Backup:PrimeiraExecucaoMinutos (10).
///
/// `Backup:RetercaoDias` (com o typo herdado, "Reterção") continua aceito como chave legada:
/// renomear sem fallback faria quem já tem a antiga no ambiente cair no default em silêncio.
public sealed class BackupAgendado(IServiceScopeFactory scopeFactory, IConfiguration cfg, ILogger<BackupAgendado> log)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        // ConfigSeguro e não GetValue<int>: estas três leituras ficam no topo do
        // BackgroundService, fora de qualquer try. Um valor não-numérico aqui faria o
        // serviço falhar, e o padrão do .NET 8+ (StopHost) derrubaria o painel inteiro —
        // o app sairia do ar por causa de um erro de digitação numa variável de ambiente.
        var horas = ConfigSeguro.Inteiro(cfg, 24, minimo: 1, out var avisoHoras,
            "Backup:IntervaloHoras");
        var dias = ConfigSeguro.Inteiro(cfg, 30, minimo: 1, out var avisoDias,
            "Backup:RetencaoDias", "Backup:RetercaoDias");
        var primeira = ConfigSeguro.Inteiro(cfg, 10, minimo: 1, out var avisoPrimeira,
            "Backup:PrimeiraExecucaoMinutos");

        foreach (var aviso in new[] { avisoHoras, avisoDias, avisoPrimeira })
            if (aviso is not null)
                log.LogWarning("Configuração de backup corrigida: {Aviso}", aviso);

        try { await Task.Delay(TimeSpan.FromMinutes(primeira), ct); }
        catch (OperationCanceledException) { return; }

        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var svc = scope.ServiceProvider.GetRequiredService<BackupService>();
                var destino = await svc.ExecutarAsync("sistema", ct);
                var podados = svc.PodarAntigos(dias);
                log.LogInformation("Backup agendado criado: {Destino} (podados: {Podados})", destino, podados);
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex) { log.LogError(ex, "Falha no backup agendado"); }

            try { await Task.Delay(TimeSpan.FromHours(horas), ct); }
            catch (OperationCanceledException) { break; }
        }
    }
}
