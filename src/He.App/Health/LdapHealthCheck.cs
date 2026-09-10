using System.Net.Sockets;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace He.App.Health;

/// Checa a alcançabilidade do DC LDAPS (host:porta). Sem servidor configurado (dev),
/// retorna saudável — não faz sentido falhar homologação local sem DC.
public sealed class LdapHealthCheck(IConfiguration cfg) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        // Em dev (DevLdap) não há DC: não faz sentido reprovar a prontidão.
        if (cfg.GetValue("Auth:DevLdap:Enable", false))
            return HealthCheckResult.Healthy("LDAP não aplicável (DevLdap).");

        var server = cfg["Auth:Ldap:Server"];
        if (string.IsNullOrWhiteSpace(server))
            return HealthCheckResult.Healthy("LDAP não configurado (dev).");

        var host = server;
        var port = 636;
        var sep = server.LastIndexOf(':');
        if (sep > 0 && int.TryParse(server[(sep + 1)..], out var p))
        {
            host = server[..sep];
            port = p;
        }

        try
        {
            using var client = new TcpClient();
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(2));
            await client.ConnectAsync(host, port, cts.Token);
            return HealthCheckResult.Healthy($"LDAPS acessível em {host}:{port}.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy($"LDAPS inacessível em {host}:{port}.", ex);
        }
    }
}
