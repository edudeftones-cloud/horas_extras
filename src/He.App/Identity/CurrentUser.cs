using System.Security.Claims;
using Microsoft.AspNetCore.Http;

namespace He.App.Identity;

/// Usuário autenticado lido dos claims do cookie de autenticação
/// (Name = sam, GivenName = displayName, PrimarySid = sid).
public sealed class CurrentUser(IHttpContextAccessor http) : ICurrentUser
{
    public string Sam => http.HttpContext?.User.Identity?.Name ?? "";

    public string Sid => http.HttpContext?.User.FindFirst(ClaimTypes.PrimarySid)?.Value ?? "";

    public string DisplayName => http.HttpContext?.User.FindFirst(ClaimTypes.GivenName)?.Value ?? "";
}
