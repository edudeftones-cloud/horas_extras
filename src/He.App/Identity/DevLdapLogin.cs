namespace He.App.Identity;

/// Dev apenas (registrado somente quando Development + Auth:DevLdap:Enable).
/// Aceita login sem DC. `admin` = auditor; demais usuários = gestor.
public sealed class DevLdapLogin : ILdapLogin, IAuditoriaRevalidador
{
    public Task<UsuarioAd?> AutenticarAsync(string usuario, string senha)
    {
        var sam = LdapLoginService.SamDe(usuario);
        return Task.FromResult<UsuarioAd?>(new UsuarioAd
        {
            Sam = sam,
            Sid = "S-1-5-21-dev-" + sam,
            DisplayName = "Usuário DEV " + sam,
            Grupos = sam == "admin" ? new() { "CN=Auditores_HE,OU=Grupos,DC=chs,DC=local" } : new()
        });
    }

    public Task<bool> EhAuditorAsync(string sam) => Task.FromResult(LdapLoginService.SamDe(sam) == "admin");
}
