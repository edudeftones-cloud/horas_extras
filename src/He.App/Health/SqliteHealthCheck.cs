using He.App.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace He.App.Health;

/// Verifica a disponibilidade do banco SQLite com um SELECT trivial.
public sealed class SqliteHealthCheck(AppDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        try
        {
            await db.Database.ExecuteSqlRawAsync("SELECT 1", ct);
            return HealthCheckResult.Healthy("SQLite acessível.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("SQLite inacessível.", ex);
        }
    }
}
