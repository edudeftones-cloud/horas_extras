namespace He.App.Services;

/// Backup consistente agendado (VACUUM INTO) com retenção, para o deploy sem sidecar.
/// Config: Backup:IntervaloHoras (24), Backup:RetercaoDias (30), Backup:PrimeiraExecucaoMinutos (10).
public sealed class BackupAgendado(IServiceScopeFactory scopeFactory, IConfiguration cfg, ILogger<BackupAgendado> log)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var horas = Math.Max(1, cfg.GetValue("Backup:IntervaloHoras", 24));
        var dias = Math.Max(1, cfg.GetValue("Backup:RetercaoDias", 30));
        var primeira = Math.Max(1, cfg.GetValue("Backup:PrimeiraExecucaoMinutos", 10));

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
