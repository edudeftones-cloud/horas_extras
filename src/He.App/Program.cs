using System.Net;
using He.App.Api;
using He.App.Data;
using He.App.Identity;
using He.App.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var connStr = builder.Configuration.GetConnectionString("He") ?? "Data Source=/data/he.db";

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.LoginPath = "/login.html";
        o.ExpireTimeSpan = TimeSpan.FromMinutes(30);   // inatividade (sliding)
        o.SlidingExpiration = true;
        o.Cookie.Name = "he.sessao";
        o.Cookie.HttpOnly = true;
        o.Cookie.SameSite = SameSiteMode.Lax;
        o.Cookie.SecurePolicy = builder.Configuration.GetValue("Auth:Cookies:Secure", true)
            ? CookieSecurePolicy.Always
            : CookieSecurePolicy.SameAsRequest;
        o.Events.OnRedirectToLogin = ctx =>
        {
            if (ctx.Request.Path.StartsWithSegments("/api"))
                ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
            else
                ctx.Response.Redirect(ctx.RedirectUri);
            return Task.CompletedTask;
        };
        o.Events.OnRedirectToAccessDenied = ctx =>
        {
            if (ctx.Request.Path.StartsWithSegments("/api"))
                ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
            else
                ctx.Response.Redirect(ctx.RedirectUri);
            return Task.CompletedTask;
        };
        // Teto absoluto de 8h. O sliding refresh do cookie reseta IssuedUtc (ver
        // CookieAuthenticationHandler.RequestRefresh), então o instante real do login
        // fica num claim do ticket; IssuedUtc serve de fallback p/ sessões antigas.
        o.Events.OnValidatePrincipal = async ctx =>
        {
            // Sessões antigas (sem o claim) caem no IssuedUtc; sem nenhum carimbo a
            // função pura trata como expirado (fail-closed).
            var emitidoO = ctx.Principal?.FindFirst("he:autenticadoEm")?.Value
                           ?? ctx.Properties?.IssuedUtc?.ToString("O");
            if (Expirada(emitidoO, DateTimeOffset.UtcNow))
            {
                ctx.RejectPrincipal();
                await ctx.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            }
        };
    });
builder.Services.AddAuthorization(o =>
{
    o.FallbackPolicy = o.DefaultPolicy;
    o.AddPolicy("Auditor", p => p.RequireAuthenticatedUser().AddRequirements(new AuditorRequisito()));
});
// Scoped (não singleton): o handler depende do revalidador scoped; singleton criaria
// dependência cativa e quebraria a validação de escopos em Development.
builder.Services.AddScoped<IAuthorizationHandler, AuditorAuthorizationHandler>();

// Dev sem DC: DevLdapLogin só em Development com Auth:DevLdap:Enable=true (guard if/else).
// Em Production o DI SEMPRE resolve LdapLoginService (nunca o fake de dev).
var devLdap = builder.Environment.IsDevelopment()
    && builder.Configuration.GetValue("Auth:DevLdap:Enable", false);
if (devLdap)
    builder.Services.AddScoped<ILdapLogin, DevLdapLogin>();
else
    builder.Services.AddScoped<ILdapLogin, LdapLoginService>();
builder.Services.AddScoped<IAuditoriaRevalidador>(sp => (IAuditoriaRevalidador)sp.GetRequiredService<ILdapLogin>());
builder.Services.AddScoped<IAdSearch, AdSearchService>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddMemoryCache();

var keysDir = builder.Configuration["DataProtection:Path"] ?? "/data/keys";
Directory.CreateDirectory(keysDir);
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(keysDir))
    .SetApplicationName("HePainel");

builder.Services.AddSingleton<PragmaConnectionInterceptor>();
builder.Services.AddDbContext<AppDbContext>((sp, o) =>
    o.UseSqlite(connStr).AddInterceptors(sp.GetRequiredService<PragmaConnectionInterceptor>()));
builder.Services.AddScoped<HeStore>();
builder.Services.AddScoped<ImportacaoService>();
builder.Services.AddScoped<RelatorioService>();
builder.Services.AddAntiforgery(o => o.HeaderName = "X-XSRF-TOKEN");

var knownProxy = builder.Configuration["ForwardedHeaders:KnownProxy"];
if (!string.IsNullOrWhiteSpace(knownProxy) && IPAddress.TryParse(knownProxy.Trim(), out var proxyIp))
{
    // Forwarded headers restritos ao proxy do EasyPanel — nunca confiar em X-Forwarded-*
    // arbitrário (protege lockout/RemoteIpAddress/scheme).
    builder.Services.Configure<ForwardedHeadersOptions>(o =>
    {
        o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        o.KnownProxies.Add(proxyIp);
    });
}

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.EnsureCreatedAsync();
}

// Ordem de segurança: allowlist (anti-DNS-rebinding) é o primeiro middleware; os forwarded
// headers (restritos ao proxy) só entram com KnownProxy e antes de qualquer checagem que
// dependa de scheme/RemoteIpAddress (origem estrita e lockout).
var allowed = app.Configuration["AllowedHosts"]?
                  .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
              ?? new[] { "localhost" };
app.Use(async (ctx, next) =>
{
    if (!allowed.Contains(ctx.Request.Host.Host, StringComparer.OrdinalIgnoreCase))
    {
        ctx.Response.StatusCode = StatusCodes.Status400BadRequest;
        return;
    }
    await next();
});

if (!string.IsNullOrWhiteSpace(knownProxy) && IPAddress.TryParse(knownProxy.Trim(), out _))
    app.UseForwardedHeaders();

// Origem estrita: métodos de escrita exigem Origin presente, ≠ "null" e igual a scheme://host.
app.Use(async (ctx, next) =>
{
    var m = ctx.Request.Method;
    if (m is "POST" or "PUT" or "PATCH" or "DELETE")
    {
        var origin = ctx.Request.Headers.Origin.ToString();
        var esperado = ctx.Request.Scheme + "://" + ctx.Request.Host;
        if (origin.Length == 0 || string.Equals(origin, "null", StringComparison.OrdinalIgnoreCase)
            || !string.Equals(origin, esperado, StringComparison.OrdinalIgnoreCase))
        {
            ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }
    }
    await next();
});

app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

AuthEndpoints.Map(app);
PainelEndpoints.Map(app);
AdminEndpoints.Map(app);
app.MapFallbackToFile("painel.html");

app.Run();

public partial class Program
{
    // Teto absoluto de 8h da sessão autenticada. Função pura testada em ProgramTests:
    // carimbo ausente/inválido ⇒ expirado (fail-closed).
    internal static bool Expirada(string? emitidoO, DateTimeOffset agora)
    {
        if (!DateTimeOffset.TryParse(emitidoO, out var emitido))
            return true;
        return agora - emitido > TimeSpan.FromHours(8);
    }
}
