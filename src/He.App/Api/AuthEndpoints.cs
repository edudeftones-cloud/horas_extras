using System.Security.Claims;
using He.App.Data;
using He.App.Domain;
using He.App.Identity;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Caching.Memory;

namespace He.App.Api;

public sealed record LoginDto(string Usuario, string Senha);

public static class AuthEndpoints
{
    // Lockout por usuário, independente do IP: um atacante com muitos IPs não ganha tentativas
    // extras sobre a mesma conta. Limite por par usuário+IP continua valendo (5 falhas).
    internal const int MaxFalhasPorUsuario = 10;
    private static readonly TimeSpan JanelaLockout = TimeSpan.FromMinutes(15);

    public static void Map(WebApplication app)
    {
        app.MapGet("/api/antiforgery", (IAntiforgery f, HttpContext c) =>
                Results.Json(new { requestToken = f.GetAndStoreTokens(c).RequestToken }))
            .AllowAnonymous();

        app.MapPost("/api/login", async (LoginDto d, ILdapLogin ldap, HeStore store, IMemoryCache cache,
                IConfiguration cfg, HttpContext ctx, IAntiforgery af, ILoggerFactory lf, IWebHostEnvironment env) =>
            {
                if (await AdminEndpoints.ValidarAntiforgery(af, ctx) is { } err) return err;

                // Lockout normalizado por usuário (SamDe, impede bypass CHS\edu vs edu) + IP.
                if (string.IsNullOrWhiteSpace(d?.Usuario) || string.IsNullOrEmpty(d.Senha))
                    return Results.Json(new { erro = "Usuário ou senha inválidos." }, statusCode: 401);

                var chave = "lock:" + LdapLoginService.SamDe(d.Usuario) + ":" + ctx.Connection.RemoteIpAddress;
                var chaveUsuario = ChaveLockoutUsuario(d.Usuario);
                var falhas = cache.Get<int>(chave);
                if (falhas >= 5 || cache.Get<int>(chaveUsuario) >= MaxFalhasPorUsuario)
                    return Results.Json(new { erro = "Muitas tentativas. Tente novamente em 15 minutos." },
                        statusCode: 429);

                UsuarioAd? u;
                try
                {
                    u = await ldap.AutenticarAsync(d.Usuario, d.Senha);
                }
                catch (Exception ex)
                {
                    // Infraestrutura (DC/timeout/TLS) — nunca 401 e NÃO incrementa o lockout.
                    // Diagnóstico exposto apenas quando Diagnostico:ExporErros=true EM DEVELOPMENT.
                    lf.CreateLogger("AuthEndpoints").LogError(ex, "Falha de infraestrutura no /api/login");
                    var detalhe = env.IsDevelopment() && cfg.GetValue("Diagnostico:ExporErros", false)
                        ? ex.ToString()
                        : null;
                    return Results.Json(new { erro = "Serviço indisponível.", detalhe }, statusCode: 503);
                }

                if (u == null)
                {
                    cache.Set(chave, falhas + 1, JanelaLockout);
                    cache.Set(chaveUsuario, cache.Get<int>(chaveUsuario) + 1, JanelaLockout);
                    await TrilhaAsync(store, LdapLoginService.SamDe(d.Usuario), "", "tentativa");
                    return Results.Json(new { erro = "Usuário ou senha inválidos." }, statusCode: 401);
                }

                cache.Remove(chave);
                cache.Remove(chaveUsuario);

                var auditor = EhAuditor(u.Grupos, cfg);
                var claims = new List<Claim>
                {
                    new(ClaimTypes.Name, u.Sam),
                    new(ClaimTypes.GivenName, u.DisplayName),
                    new(ClaimTypes.PrimarySid, u.Sid),
                };
                // Claim de conveniência (UX); a autorização de auditor é sempre revalidada.
                if (auditor) claims.Add(new Claim(ClaimTypes.Role, "Auditor"));

                // Marca o instante do login dentro do ticket: o sliding refresh do cookie
                // reseta IssuedUtc, então o teto absoluto de 8h usa este carimbo.
                claims.Add(new Claim("he:autenticadoEm", DateTimeOffset.UtcNow.ToString("O")));

                var id = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
                await ctx.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(id));
                await TrilhaAsync(store, u.Sam, u.DisplayName, "login");
                return Results.Ok(new { papel = auditor ? "auditor" : "gestor" });
            })
            .AllowAnonymous()
            .RequireRateLimiting("login");

        app.MapPost("/api/logout", async (HttpContext ctx, IAntiforgery af) =>
            {
                if (await AdminEndpoints.ValidarAntiforgery(af, ctx) is { } err) return err;

                await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                return Results.NoContent();
            })
            .RequireAuthorization();
    }

    private static string ChaveLockoutUsuario(string usuario)
        => "lockuser:" + LdapLoginService.SamDe(usuario);

    private static bool EhAuditor(List<string> grupos, IConfiguration cfg)
    {
        var cns = (cfg.GetSection("Auth:Ldap:AuditoresGroups").Get<string[]>()
                   ?? System.Array.Empty<string>())
            .Select(LdapLoginService.CnDoGrupo)
            .Where(g => g.Length > 0)
            .ToArray();
        return grupos.Any(g => cns.Any(cn => LdapLoginService.EhMembro(g, cn)));
    }

    private static async Task TrilhaAsync(HeStore store, string sam, string display, string tipo)
    {
        await store.GravarEventoAsync(new EventoAcesso
        {
            Utc = DateTime.UtcNow,
            SamAccountName = sam,
            DisplayName = display,
            Tipo = tipo,
            Pagina = "login"
        });
    }
}
