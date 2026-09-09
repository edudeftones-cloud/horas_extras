using He.App.Identity;

namespace He.App.Tests.Fakes;

/// Fake de identidade: `Ok` controla o resultado do bind, `EhAuditor` controla o
/// revalidador (policy por request) e `GruposAuditor` controla se o memberOf
/// devolvido na autenticação contém o grupo de auditores (claim/papel no login).
/// `Falhar` simula indisponibilidade da infraestrutura LDAP (timeout → 503).
public sealed class FakeLdapLogin(bool ok, bool ehAuditor = false) : ILdapLogin, IAuditoriaRevalidador
{
    public const string SidFixo = "S-1-5-21-x-1001";

    public bool Ok { get; set; } = ok;
    public bool EhAuditor { get; set; } = ehAuditor;
    public bool GruposAuditor { get; set; } = ehAuditor;
    public bool Falhar { get; set; }
    public string? UltimoUsuario;
    public string? UltimaSenha;

    public Task<UsuarioAd?> AutenticarAsync(string usuario, string senha)
    {
        UltimoUsuario = usuario;
        UltimaSenha = senha;
        if (Falhar)
            throw new TimeoutException("DC indisponível (simulado).");
        if (!Ok) return Task.FromResult<UsuarioAd?>(null);
        return Task.FromResult<UsuarioAd?>(new UsuarioAd
        {
            Sam = LdapLoginService.SamDe(usuario),
            Sid = SidFixo,
            DisplayName = "Usuário Teste",
            Grupos = GruposAuditor
                ? new() { "CN=Auditores_HE,OU=Grupos,DC=chs,DC=local" }
                : new()
        });
    }

    public Task<bool> EhAuditorAsync(string sam) => Task.FromResult(EhAuditor);
}
