using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using He.App.Data;
using He.App.Identity;
using He.App.Tests.Fakes;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

public class MatrizAutorizacaoTests
{
    private const string NomeCookieSessao = "he.sessao";
    private const string ClaimCarimbo = "he:autenticadoEm";

    // Exceção deliberada: /api/admin/evolucao não exige Auditor (gestor acessa no próprio
    // recorte, aplicado no handler). Qualquer outra rota /api/admin deve barrar o gestor.
    private static readonly string[] RotasComAcessoDeGestor = ["/api/admin/evolucao"];

    [Fact]
    public async Task Gestor_recebe_403_em_todas_as_rotas_admin()
    {
        using var host = CriarHost();
        using var c = new ClienteGestor(host.Factory);
        await c.LogarAsync("edu");

        var rotas = RotasAdmin(host.Factory);
        Assert.Contains(rotas, r => r.Rota == "/api/admin/import");
        Assert.Contains(rotas, r => r.Rota == "/api/admin/dados/exportar");

        var falhas = new List<string>();
        foreach (var (metodo, rota) in rotas.Where(r => !RotasComAcessoDeGestor.Contains(r.Rota)))
        {
            var status = (int)(await c.EnviarAsync(new HttpMethod(metodo), PreencherParametros(rota))).StatusCode;
            if (status != 401 && status != 403)
                falhas.Add($"{metodo} {rota} -> {status}");
        }

        Assert.True(falhas.Count == 0,
            $"Gestor obteve resposta diferente de 401/403 em {falhas.Count} rota(s) admin:\n" + string.Join("\n", falhas));
    }

    [Fact]
    public async Task Cookie_com_9_horas_da_401()
    {
        using var host = CriarHost();
        using var c = new ClienteGestor(host.Factory);
        await c.LogarAsync("edu");

        // Controle: sessão recém-emitida passa na autenticação (404 = sem competência semeada).
        Assert.Equal(404, (int)(await c.EnviarAsync(HttpMethod.Get, "/api/dados")).StatusCode);

        c.DefinirCookie(NomeCookieSessao, EnvelhecerSessao(host.Factory, c.ValorCookie(NomeCookieSessao), TimeSpan.FromHours(9)));

        Assert.Equal(401, (int)(await c.EnviarAsync(HttpMethod.Get, "/api/dados")).StatusCode);
    }

    private static List<(string Metodo, string Rota)> RotasAdmin(WebApplicationFactory<Program> factory)
    {
        var fonte = factory.Services.GetRequiredService<EndpointDataSource>();
        return fonte.Endpoints.OfType<RouteEndpoint>()
            .Select(e => (Rota: e.RoutePattern.RawText ?? "", Endpoint: e))
            .Where(x => x.Rota == "/api/admin" || x.Rota.StartsWith("/api/admin/", StringComparison.Ordinal))
            .SelectMany(x => (x.Endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["GET"])
                .Select(m => (Metodo: m, x.Rota)))
            .Distinct()
            .OrderBy(x => x.Rota, StringComparer.Ordinal)
            .ThenBy(x => x.Metodo, StringComparer.Ordinal)
            .ToList();
    }

    private static string PreencherParametros(string rota)
        => Regex.Replace(rota, @"\{[^}]+\}", "1");

    // Recria o ticket com o carimbo de login recuado; o cookie continua válido para o
    // ticket format, então só o teto de 8h (Program.Expirada) pode rejeitá-lo.
    private static string EnvelhecerSessao(WebApplicationFactory<Program> factory, string valorCookie, TimeSpan idade)
    {
        var protetor = factory.Services.GetRequiredService<IDataProtectionProvider>()
            .CreateProtector("Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationMiddleware",
                CookieAuthenticationDefaults.AuthenticationScheme, "v2");
        var formato = new TicketDataFormat(protetor);
        var ticket = formato.Unprotect(valorCookie)
            ?? throw new InvalidOperationException("Cookie de sessão não decifrou: propósito do protetor mudou?");

        var claims = ticket.Principal.Claims
            .Where(cl => cl.Type != ClaimCarimbo)
            .Append(new Claim(ClaimCarimbo, DateTimeOffset.UtcNow.Subtract(idade).ToString("O")))
            .ToList();
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
        return formato.Protect(new AuthenticationTicket(principal, ticket.Properties, ticket.AuthenticationScheme));
    }

    private static Host CriarHost()
    {
        var dir = Path.Combine(Path.GetTempPath(), "he-matriz-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var cs = "Data Source=" + Path.Combine(dir, "matriz.db") + ";Foreign Keys=True";

        // Identidade: "edu" não é auditor (grupo e revalidação negados).
        var ldap = new FakeLdapLogin(true, ehAuditor: false);
        var ad = new FakeAdSearch();

        var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Production");
            b.ConfigureServices(svc =>
            {
                svc.AddScoped(_ =>
                {
                    var ob = new DbContextOptionsBuilder<AppDbContext>();
                    ob.UseSqlite(cs);
                    return ob.Options;
                });
                svc.AddSingleton(ldap);
                svc.AddSingleton<ILdapLogin>(ldap);
                svc.AddSingleton<IAuditoriaRevalidador>(ldap);
                svc.AddSingleton<IAdSearch>(ad);
            });
        });
        return new Host(factory, dir);
    }

    private sealed class Host(WebApplicationFactory<Program> factory, string dir) : IDisposable
    {
        public WebApplicationFactory<Program> Factory { get; } = factory;

        public void Dispose()
        {
            Factory.Dispose();
            try { Directory.Delete(dir, recursive: true); } catch (IOException) { }
        }
    }

    // Cliente mínimo com cookie jar e antiforgery: token obtido já logado como gestor.
    private sealed class ClienteGestor : IDisposable
    {
        private const string Origin = "http://localhost";
        private readonly HttpClient _http;
        private readonly Dictionary<string, string> _cookies = new(StringComparer.OrdinalIgnoreCase);
        private string? _xsrf;

        public ClienteGestor(WebApplicationFactory<Program> factory)
            => _http = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        public void Dispose() => _http.Dispose();

        public string ValorCookie(string nome) => _cookies[nome];

        public void DefinirCookie(string nome, string valor) => _cookies[nome] = valor;

        public async Task LogarAsync(string usuario)
        {
            var r = await EnviarAsync(HttpMethod.Post, "/api/login", new { usuario, senha = "x" });
            if (r.StatusCode != System.Net.HttpStatusCode.OK)
                throw new InvalidOperationException($"Login de teste falhou: {(int)r.StatusCode}");
            _xsrf = null; // token é vinculado à identidade: após login, obter outro
        }

        public async Task<HttpResponseMessage> EnviarAsync(HttpMethod metodo, string url, object? corpo = null)
        {
            using var req = new HttpRequestMessage(metodo, url);
            if (!EhSeguro(metodo))
            {
                await GarantirXsrfAsync();
                req.Content = JsonContent.Create(corpo ?? new { });
                req.Headers.Add("X-XSRF-TOKEN", _xsrf!);
            }
            Anexar(req);
            var r = await _http.SendAsync(req);
            Coletar(r);
            return r;
        }

        private static bool EhSeguro(HttpMethod metodo)
            => metodo == HttpMethod.Get || metodo == HttpMethod.Head || metodo == HttpMethod.Options;

        private async Task GarantirXsrfAsync()
        {
            if (_xsrf is not null) return;
            using var resp = await EnviarAsync(HttpMethod.Get, "/api/antiforgery");
            using var doc = System.Text.Json.JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            _xsrf = doc.RootElement.GetProperty("requestToken").GetString();
        }

        private void Anexar(HttpRequestMessage req)
        {
            if (_cookies.Count > 0)
                req.Headers.Add("Cookie", string.Join("; ", _cookies.Select(k => k.Key + "=" + k.Value)));
            req.Headers.Add("Origin", Origin);
        }

        private void Coletar(HttpResponseMessage r)
        {
            if (!r.Headers.TryGetValues("Set-Cookie", out var set)) return;
            foreach (var v in set)
            {
                var s = v.Split(';')[0];
                var i = s.IndexOf('=');
                if (i <= 0) continue;
                var nome = s[..i].Trim();
                var valor = s[(i + 1)..];
                if (valor.Length == 0) _cookies.Remove(nome);
                else _cookies[nome] = valor;
            }
        }
    }
}
