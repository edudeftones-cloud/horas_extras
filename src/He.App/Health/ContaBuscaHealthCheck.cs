using He.App.Identity;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;

namespace He.App.Health;

/// Detecta senha da conta de busca do AD rejeitada (ex.: rotacionada no AD e não no ambiente).
/// Sem isso, todo login falha com 503 e o TCP check do LDAPS continua verde.
///
/// Degraded (não Unhealthy): a instância segue na rotação do balanceador; o problema é de
/// configuração, não de processo. Resultado em cache para não bindar no DC a cada probe.
public sealed class ContaBuscaHealthCheck(
    IContaBuscaVerificador verificador,
    IMemoryCache cache,
    IConfiguration cfg,
    ILogger<ContaBuscaHealthCheck> log) : IHealthCheck
{
    private const string ChaveCache = "ContaBusca:Status";
    private static readonly TimeSpan DuracaoCache = TimeSpan.FromMinutes(5);

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        if (cfg.GetValue("Auth:DevLdap:Enable", false))
            return HealthCheckResult.Healthy("Conta de busca não aplicável (DevLdap).");

        if (string.IsNullOrWhiteSpace(cfg["Auth:Ldap:Server"]))
            return HealthCheckResult.Healthy("Conta de busca não configurada (dev).");

        var status = await cache.GetOrCreateAsync(ChaveCache, async entrada =>
        {
            entrada.AbsoluteExpirationRelativeToNow = DuracaoCache;
            return await verificador.VerificarAsync(ct);
        });

        return Resultado(status);
    }

    private HealthCheckResult Resultado(ContaBuscaStatus status)
    {
        switch (status)
        {
            case ContaBuscaStatus.Ok:
                return HealthCheckResult.Healthy("Conta de busca LDAP autenticou.");
            case ContaBuscaStatus.CredencialRejeitada:
                log.LogError("LDAP: credencial da conta de busca rejeitada (Auth:Ldap:SearchPassword). Login de todos os usuários vai falhar.");
                return HealthCheckResult.Degraded("Credencial da conta de busca LDAP rejeitada.");
            default:
                log.LogWarning("LDAP: verificação da conta de busca não concluiu. Causa registrada em AdSearchService.");
                return HealthCheckResult.Degraded("Conta de busca LDAP indisponível.");
        }
    }
}
