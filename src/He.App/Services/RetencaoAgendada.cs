namespace He.App.Services;

/// Executa a purga de retenção diariamente no horário configurado (UTC).
/// Espelha o padrão do BackupAgendado: escopo novo por iteração, cancelamento tratado,
/// e falha logada sem derrubar o host — purge que falha não pode tirar o painel do ar.
public sealed class RetencaoAgendada(
    IServiceScopeFactory scopeFactory,
    IConfiguration cfg,
    ILogger<RetencaoAgendada> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var dias = cfg.GetValue("Lgpd:RetencaoDias", 365);
        var hora = cfg.GetValue("Lgpd:HoraPurgeUtc", 3);

        if (dias < 1)
        {
            log.LogError(
                "Lgpd:RetencaoDias inválido ({Dias}) — purge de retenção desligado. Corrija a configuração.",
                dias);
            return;
        }
        if (hora is < 0 or > 23)
        {
            log.LogWarning("Lgpd:HoraPurgeUtc inválido ({Hora}) — usando 3.", hora);
            hora = 3;
        }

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
