using System.Net;
using System.Threading.RateLimiting;
using He.App;
using He.App.Api;
using He.App.Data;
using He.App.Health;
using He.App.Identity;
using He.App.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using NetEscapades.AspNetCore.SecurityHeaders;
using He.App.Observabilidade;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// Log em arquivo (auditoria comercial, item 1.1). O console continua sendo a fonte que o
// EasyPanel mostra via stdout do contêiner; o arquivo existe porque esse buffer rola e não
// serve para investigar incidente de dias atrás. Rolling diário, retenção Logs:RetencaoDias.
// O diretório pode não ser gravável (volume ausente, sandbox de teste): nesse caso só o
// sink de arquivo é omitido — logar é melhor-esforço, nunca motivo para o app não subir.
var logsDir = builder.Configuration["Logs:Path"] ?? "/data/logs";
var logRetencaoDias = LogOpcoes.RetencaoDias(builder.Configuration, out var logAvisoRetencao);
var logEmArquivo = LogOpcoes.DiretorioUtilizavel(logsDir, out var logErroDir);
if (!logEmArquivo)
    Console.Error.WriteLine($"[log] sink de arquivo desligado ({logsDir}): {logErroDir}");
// shared: true permite que processos no mesmo host escrevam no mesmo arquivo. Vale para a
// réplica única do deploy atual; com mais de uma réplica no mesmo volume a poda por
// retenção passa a competir entre processos (dar um subdiretório por réplica, se acontecer).
builder.Host.UseSerilog((ctx, cfg) =>
{
    cfg.ReadFrom.Configuration(ctx.Configuration)
        .Enrich.FromLogContext()
        .Destructure.With<PiiDestructuringPolicy>()
        .WriteTo.Console();
    if (logEmArquivo)
        cfg.WriteTo.File(
            Path.Combine(logsDir, "he-.log"),
            rollingInterval: RollingInterval.Day,
            retainedFileCountLimit: logRetencaoDias,
            shared: true);
});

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
builder.Services.AddScoped<IContaBuscaVerificador, AdSearchService>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddMemoryCache();

// Limite por IP no login (janela fixa de 1 min). Protege contra varredura de contas a partir de
// um mesmo IP; o lockout por conta (AuthEndpoints) cobre a força bruta sobre um usuário.
var limiteLoginPorIp = ConfigSeguro.Inteiro(builder.Configuration, 60, 1, out var avisoLimiteLogin,
    "Auth:Login:LimitePorIpPorMinuto");
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("login", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "desconhecido",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = limiteLoginPorIp,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
        }));
});

var keysDir = builder.Configuration["DataProtection:Path"] ?? "/data/keys";
Directory.CreateDirectory(keysDir);
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(keysDir))
    .SetApplicationName("HePainel");

builder.Services.AddSingleton<PragmaConnectionInterceptor>();
builder.Services.AddDbContext<AppDbContext>((sp, o) =>
    o.UseSqlite(connStr).AddInterceptors(sp.GetRequiredService<PragmaConnectionInterceptor>()));
builder.Services.AddScoped<HeStore>();
builder.Services.AddScoped<AcessoStore>();
builder.Services.AddScoped<AcessoService>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<ImportacaoService>();
builder.Services.AddScoped<FolhaImportacaoService>();
builder.Services.AddScoped<DivergenciaImportacaoService>();
builder.Services.AddScoped<EvolucaoService>();
builder.Services.AddScoped<RelatorioService>();
builder.Services.AddScoped<BackupService>();
builder.Services.AddSingleton<ISalLgpd, SalLgpd>();
builder.Services.AddScoped<AnonimizacaoService>();
builder.Services.AddScoped<TitularService>();
builder.Services.AddHostedService<BackupAgendado>();
builder.Services.AddScoped<RetencaoService>();
builder.Services.AddHostedService<RetencaoAgendada>();
builder.Services.AddAntiforgery(o => o.HeaderName = "X-XSRF-TOKEN");
builder.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(o =>
    o.MultipartBodyLengthLimit = 52_428_800);

// Saúde: "live" só o processo; "ready" inclui banco e alcançabilidade do LDAPS.
builder.Services.AddHealthChecks()
    .AddCheck("self", () => HealthCheckResult.Healthy(), tags: new[] { "live" })
    .AddCheck<SqliteHealthCheck>("sqlite", tags: new[] { "ready" })
    .AddCheck<LdapHealthCheck>("ldap", tags: new[] { "ready" })
    .AddCheck<ContaBuscaHealthCheck>("conta-busca-ldap", tags: new[] { "ready" });

// Forwarded headers restritos (anti-spoofing): confia no proxy apenas quando um IP
// (ForwardedHeaders:KnownProxy) ou uma sub-rede CIDR (ForwardedHeaders:KnownNetwork) é
// configurada — cobre o Traefik do EasyPanel, cujo IP pode variar entre deploys.
var knownProxy = builder.Configuration["ForwardedHeaders:KnownProxy"];
var knownNetwork = builder.Configuration["ForwardedHeaders:KnownNetwork"];
IPAddress? proxyIp = IPAddress.TryParse(knownProxy?.Trim(), out var ip) ? ip : null;
System.Net.IPNetwork? proxyNet = System.Net.IPNetwork.TryParse(knownNetwork?.Trim(), out var net) ? net : null;
if (proxyIp is not null || proxyNet is not null)
{
    builder.Services.Configure<ForwardedHeadersOptions>(o =>
    {
        o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        if (proxyIp is not null) o.KnownProxies.Add(proxyIp);
        if (proxyNet is not null) o.KnownIPNetworks.Add(proxyNet.Value);
    });
}

var app = builder.Build();

// Aviso: ExporErros deve estar desabilitado em produção.
if (!app.Environment.IsDevelopment()
    && app.Configuration.GetValue("Diagnostico:ExporErros", false))
{
    app.Logger.LogWarning("Diagnostico:ExporErros está ativo fora de Development — flag será ignorado em runtime.");
}

// Aviso: fora de Development o log precisa cair no volume persistente. Caminho relativo
// resolve para dentro da imagem e é perdido no próximo deploy — falha silenciosa de
// configuração, então o startup reclama alto em vez de deixar passar.
if (!app.Environment.IsDevelopment() && !Path.IsPathRooted(logsDir))
{
    app.Logger.LogWarning(
        "Logs:Path é relativo ({LogsDir}) fora de Development — o log será perdido no próximo deploy. Defina Logs__Path=/data/logs.",
        logsDir);
}
if (logAvisoRetencao is not null)
    app.Logger.LogWarning("Configuração de log corrigida: {Aviso}", logAvisoRetencao);
if (avisoLimiteLogin is not null)
    app.Logger.LogWarning("Configuração de login corrigida: {Aviso}", avisoLimiteLogin);
// Sem proxy confiável o RemoteIpAddress é sempre o IP do Traefik: o limite por IP vira global.
if (proxyIp is null && proxyNet is null)
    app.Logger.LogWarning("limite de login por IP é global sem ForwardedHeaders configurado "
        + "(defina ForwardedHeaders:KnownNetwork com a sub-rede do Traefik).");
if (!logEmArquivo)
    app.Logger.LogWarning("Log em arquivo desligado ({LogsDir}): {Erro}", logsDir, logErroDir);

// Flag da anonimizacao: valor presente mas ilegivel deixa a operacao DESLIGADA (lado seguro),
// e um valor como "1" ou "yes" seria desligamento silencioso -- quem escreveu esperava ligar.
// Avisa alto no startup em vez de deixar a descoberta para o dia do pedido legal.
var anonBruto = builder.Configuration["Lgpd:AnonimizacaoHabilitada"];
if (!string.IsNullOrWhiteSpace(anonBruto) && !bool.TryParse(anonBruto.Trim(), out _))
{
    app.Logger.LogWarning(
        "Lgpd:AnonimizacaoHabilitada tem valor nao-booleano ({Valor}) — anonimizacao permanece "
        + "DESLIGADA. Use exatamente true ou false.", anonBruto);
}
else if (DadosPessoaisEndpoints.AnonimizacaoHabilitada(builder.Configuration))
{
    app.Logger.LogWarning(
        "Anonimizacao LGPD HABILITADA: operacao irreversivel disponivel para auditores.");
}

// Aquece o sal da anonimizacao no startup. Ele e resolvido sob demanda (Lazy), e sem este
// toque uma configuracao quebrada (diretorio nao-gravavel) so apareceria na primeira
// anonimizacao -- isto e, em producao, no instante em que alguem tenta atender um pedido
// legal de eliminacao. Falhar aqui NAO derruba o app: o painel inteiro nao pode cair por
// causa do sal, mas o operador precisa ver o problema no deploy, nao meses depois.
try
{
    _ = app.Services.GetRequiredService<ISalLgpd>().Valor;
}
catch (Exception ex)
{
    app.Logger.LogError(ex,
        "Sal LGPD indisponivel no startup — a anonimizacao vai falhar quando for pedida. "
        + "Configure Lgpd:HashSalt ou torne DataProtection:Path gravavel.");
}

// Headers de segurança. CSP estrita: scripts/estilos são arquivos externos (sem inline),
// então não é preciso 'unsafe-inline'. HSTS só fora de Development (deploy atrás de TLS).
var headersPolicy = new HeaderPolicyCollection()
    .AddDefaultSecurityHeaders()
    .AddReferrerPolicyNoReferrer()
    .AddPermissionsPolicy(p =>
    {
        p.AddCamera().None();
        p.AddMicrophone().None();
        p.AddGeolocation().None();
        p.AddPayment().None();
    })
    .AddCrossOriginOpenerPolicy(x => x.SameOrigin())
    .AddContentSecurityPolicy(b =>
    {
        b.AddDefaultSrc().Self();
        b.AddScriptSrc().Self();
        b.AddStyleSrc().Self();
        b.AddImgSrc().Self().Data();
        b.AddFontSrc().Self();
        b.AddConnectSrc().Self();
        b.AddBaseUri().Self();
        b.AddFormAction().Self();
        b.AddFrameAncestors().None();
        b.AddObjectSrc().None();
    });
if (!app.Environment.IsDevelopment())
    headersPolicy.AddStrictTransportSecurityMaxAgeIncludeSubDomains(maxAgeInSeconds: 31_536_000);
app.UseSecurityHeaders(headersPolicy);

await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.EnsureCreatedAsync();
    await SchemaFolha.GarantirAsync(db);
    await SchemaDivergencia.GarantirAsync(db);
    await SchemaAcessos.GarantirAsync(db);
    await SchemaNormalizacao.GarantirAsync(db, app.Logger);
}

// Ordem de segurança: allowlist (anti-DNS-rebinding) é o primeiro middleware; os forwarded
// headers (restritos ao proxy) só entram com KnownProxy e antes de qualquer checagem que
// dependa de scheme/RemoteIpAddress (origem estrita e lockout).
var allowed = app.Configuration["AllowedHosts"]?
                  .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
              ?? new[] { "localhost" };
app.Use(async (ctx, next) =>
{
    // /health fica fora da allowlist: sondas do proxy/EasyPanel usam o host do contêiner.
    if (!ctx.Request.Path.StartsWithSegments("/health")
        && !allowed.Contains(ctx.Request.Host.Host, StringComparer.OrdinalIgnoreCase))
    {
        ctx.Response.StatusCode = StatusCodes.Status400BadRequest;
        return;
    }
    await next();
});

if (proxyIp is not null || proxyNet is not null)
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

// Charset explícito nos estáticos: sem isto o navegador pode adivinhar a codificação
// (e exibir acentos corrompidos) quando o Content-Type não traz "; charset=utf-8".
var tiposEstaticos = new FileExtensionContentTypeProvider();
tiposEstaticos.Mappings[".html"] = "text/html; charset=utf-8";
tiposEstaticos.Mappings[".css"] = "text/css; charset=utf-8";
tiposEstaticos.Mappings[".js"] = "text/javascript; charset=utf-8";
tiposEstaticos.Mappings[".json"] = "application/json; charset=utf-8";
tiposEstaticos.Mappings[".svg"] = "image/svg+xml; charset=utf-8";
var opcoesEstaticas = new StaticFileOptions
{
    ContentTypeProvider = tiposEstaticos,
    // Sem isto o navegador cacheia HTML/JS estático por heurística (sem Cache-Control
    // explícito) mesmo depois de um redeploy — troca de conteúdo passa despercebida até
    // um hard refresh manual. "no-cache" revalida sempre (ETag/Last-Modified), barato.
    OnPrepareResponse = ctx =>
        ctx.Context.Response.Headers.CacheControl = "no-cache",
};

app.UseAuthentication();

// Área administrativa restrita a auditores (membros do grupo configurado, ex.: horas-extras).
// Vale também para os arquivos estáticos de /admin/*, que de outra forma seriam servidos sem
// checagem. Não-auditor é mandado para sem-acesso; não-autenticado, para o login.
app.Use(async (ctx, next) =>
{
    if (ctx.Request.Path.StartsWithSegments("/admin"))
    {
        if (ctx.User.Identity?.IsAuthenticated != true)
        {
            ctx.Response.Redirect("/login.html");
            return;
        }
        var authz = ctx.RequestServices.GetRequiredService<IAuthorizationService>();
        if (!(await authz.AuthorizeAsync(ctx.User, "Auditor")).Succeeded)
        {
            ctx.Response.Redirect("/sem-acesso.html");
            return;
        }
    }
    await next();
});

app.UseStaticFiles(opcoesEstaticas);
app.UseRouting();
app.UseRateLimiter();
app.UseAuthorization();

AuthEndpoints.Map(app);
PainelEndpoints.Map(app);
AdminEndpoints.Map(app);
AcessosEndpoints.Map(app);
DadosPessoaisEndpoints.Map(app);

var incluirDetalhes = app.Environment.IsDevelopment();
app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = r => r.Tags.Contains("live"),
    ResponseWriter = (ctx, rep) => HealthJson.Write(ctx, rep, incluirDetalhes),
}).AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = r => r.Tags.Contains("ready"),
    ResponseWriter = (ctx, rep) => HealthJson.Write(ctx, rep, incluirDetalhes),
}).AllowAnonymous();

// Expires calculado UMA vez no boot: recalcular por request faria o campo valer sempre
// "agora + 1 ano", nunca expirando — o que anula o proposito dele na RFC 9116.
var securityExpiresPadrao = DateTime.UtcNow.AddYears(1).ToString("yyyy-MM-ddTHH:mm:ssZ");

// security.txt (RFC 9116). Mapeado como endpoint, não como arquivo em wwwroot/.well-known:
// o PhysicalFileProvider exclui diretório com prefixo "." por padrão
// (ExclusionFilters.Sensitive), então o arquivo estático simplesmente não seria servido.
// Precisa responder sem autenticação — é para quem está FORA e achou uma falha.
//
// Sem Security:Contact configurado devolve 404 de propósito: publicar security.txt com
// contato placeholder é pior que não publicar, porque manda o pesquisador escrever para
// ninguém e a falha fica sem reporte.
app.MapGet("/.well-known/security.txt", (IConfiguration cfg) =>
{
    var contato = cfg["Security:Contact"];
    if (string.IsNullOrWhiteSpace(contato))
        return Results.NotFound();

    var expira = string.IsNullOrWhiteSpace(cfg["Security:Expires"])
        ? securityExpiresPadrao
        : cfg["Security:Expires"]!;

    var corpo = string.Join('\n', new[]
    {
        "Contact: " + contato.Trim(),
        "Expires: " + expira.Trim(),
        "Preferred-Languages: pt-BR, en",
        "",
    });
    return Results.Text(corpo, "text/plain; charset=utf-8");
}).AllowAnonymous();

app.MapFallbackToFile("painel.html", opcoesEstaticas);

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
