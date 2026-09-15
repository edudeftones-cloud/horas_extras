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
    public static void Map(WebApplication app)
    {
        app.MapGet("/api/antiforgery", (IAntiforgery f, HttpContext c) =>
                Results.Json(new { requestToken = f.GetAndStoreTokens(c).RequestToken }))
            .AllowAnonymous();

        app.MapPost("/api/login", async (LoginDto d, ILdapLogin ldap, HeStore store, IMemoryCache cache,
                IConfiguration cfg, HttpContext ctx, IAntiforgery af, ILoggerFactory lf) =>
            {
                try
                {
                    await af.ValidateRequestAsync(ctx);
                }
                catch (AntiforgeryValidationException)
                {
                    return Results.Json(new { erro = "Token antiforgery ausente ou inválido." }, statusCode: 400);
                }

                // Lockout normalizado por usuário (SamDe, impede bypass CHS\edu vs edu) + IP.
                if (string.IsNullOrWhiteSpace(d?.Usuario) || string.IsNullOrEmpty(d.Senha))
                    return Results.Json(new { erro = "Usuário ou senha inválidos." }, statusCode: 401);

                var chave = "lock:" + LdapLoginService.SamDe(d.Usuario) + ":" + ctx.Connection.RemoteIpAddress;
                var falhas = cache.Get<int>(chave);
                if (falhas >= 5)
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
                    // Diagnóstico exposto apenas quando Diagnostico:ExporErros=true (homologação).
                    lf.CreateLogger("AuthEndpoints").LogError(ex, "Falha de infraestrutura no /api/login");
                    var detalhe = cfg.GetValue("Diagnostico:ExporErros", false)
                        ? ex.ToString()
                        : null;
                    return Results.Json(new { erro = "Serviço indisponível.", detalhe }, statusCode: 503);
                }

                if (u == null)
                {
                    cache.Set(chave, falhas + 1, TimeSpan.FromMinutes(15));
                    await TrilhaAsync(store, LdapLoginService.SamDe(d.Usuario), "", "tentativa");
                    return Results.Json(new { erro = "Usuário ou senha inválidos." }, statusCode: 401);
                }

                cache.Remove(chave);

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
            .AllowAnonymous();

        app.MapPost("/api/logout", async (HttpContext ctx, IAntiforgery af) =>
            {
                try
                {
                    await af.ValidateRequestAsync(ctx);
                }
                catch (AntiforgeryValidationException)
                {
                    return Results.Json(new { erro = "Token antiforgery ausente ou inválido." }, statusCode: 400);
                }

                await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                return Results.NoContent();
            })
            .RequireAuthorization();
    }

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
