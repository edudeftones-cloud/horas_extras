using System.Collections.Generic;

namespace He.App.Identity;

public sealed class UsuarioAd
{
    public string Sam { get; set; } = "";
    public string Sid { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public List<string> Grupos { get; set; } = new();
}

public interface IAuditoriaRevalidador
{
    Task<bool> EhAuditorAsync(string sam);
}

public interface ILdapLogin
{
    Task<UsuarioAd?> AutenticarAsync(string usuario, string senha);
    Task<bool> EhAuditorAsync(string sam);
}
