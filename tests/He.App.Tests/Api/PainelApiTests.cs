using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using He.App.Data;
using He.App.Domain;
using He.App.Identity;
using He.App.Tests.Fakes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

public class PainelApiTests
{
    private const string Ger = "LOURDES SOANE GUIMARAES ALVES";

    [Fact]
    public async Task Login_ok_cria_cookie_e_me_autentica()
    {
        using var host = await CriarAsync();
        using var c = new Cliente(host.Factory);

        var login = await c.PostJsonAsync("/api/login", new { usuario = "edu", senha = "x" });
        Assert.Equal(200, (int)login.StatusCode);
        Assert.True(login.Headers.TryGetValues("Set-Cookie", out var cookies));
        var cookie = cookies.First(v => v.Contains("he.sessao=", StringComparison.Ordinal));
        Assert.Contains("samesite=lax", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);

        var me = await c.GetAsync("/api/me");
        Assert.Equal(200, (int)me.StatusCode);
        var doc = Json(await me.Content.ReadAsStringAsync());
        Assert.Equal("edu", doc.RootElement.GetProperty("sam").GetString());
        Assert.Equal("Usuário Teste", doc.RootElement.GetProperty("displayName").GetString());
        Assert.Equal("semVinculo", doc.RootElement.GetProperty("papel").GetString());
    }

    [Fact]
    public async Task Login_senha_errada_401_mensagem_generica()
    {
        using var host = await CriarAsync(configFake: f => f.Ok = false);
        using var c = new Cliente(host.Factory);

        var login = await c.PostJsonAsync("/api/login", new { usuario = "edu", senha = "errada" });
        Assert.Equal(401, (int)login.StatusCode);
        using var doc = Json(await login.Content.ReadAsStringAsync());
        var erro = doc.RootElement.GetProperty("erro").GetString();
        Assert.NotNull(erro);
        Assert.Equal("Usuário ou senha inválidos.", erro);
    }

    [Fact]
    public async Task Infra_ldap_503_nao_incrementa_lock()
    {
        using var host = await CriarAsync(configFake: f => f.Falhar = true);
        using var c = new Cliente(host.Factory);

        for (var i = 0; i < 5; i++)
        {
            var r = await c.PostJsonAsync("/api/login", new { usuario = "edu", senha = "x" });
            Assert.Equal(503, (int)r.StatusCode);
        }

        host.Ldap.Falhar = false;
        host.Ldap.Ok = false; // senha errada de agora em diante
        var depois = await c.PostJsonAsync("/api/login", new { usuario = "edu", senha = "x" });
        Assert.Equal(401, (int)depois.StatusCode); // NÃO 429 → 503 não contou como falha
    }

    [Fact]
    public async Task Cinco_falhas_locka_15min_e_429()
    {
        using var host = await CriarAsync(configFake: f => f.Ok = false);
        using var c = new Cliente(host.Factory);

        for (var i = 0; i < 5; i++)
        {
            var r = await c.PostJsonAsync("/api/login", new { usuario = "edu", senha = "errada" });
            Assert.Equal(401, (int)r.StatusCode);
        }

        var sexta = await c.PostJsonAsync("/api/login", new { usuario = "edu", senha = "qualquer" });
        Assert.Equal(429, (int)sexta.StatusCode);
        using var doc = Json(await sexta.Content.ReadAsStringAsync());
        Assert.NotNull(doc.RootElement.GetProperty("erro").GetString());
    }

    [Fact]
    public async Task Login_21_tentativas_do_mesmo_ip_com_usuarios_diferentes_da_429()
    {
        using var host = await CriarAsync(configFake: f => f.Ok = false,
            config: new Dictionary<string, string?> { ["Auth:Login:LimitePorIpPorMinuto"] = "20" });
        using var c = new Cliente(host.Factory);

        for (var i = 0; i < 20; i++)
        {
            var r = await c.PostJsonAsync("/api/login", new { usuario = "usuario" + i, senha = "x" });
            Assert.Equal(401, (int)r.StatusCode);
        }

        var vigesimaPrimeira = await c.PostJsonAsync("/api/login", new { usuario = "outro", senha = "x" });
        Assert.Equal(429, (int)vigesimaPrimeira.StatusCode);
    }

    [Fact]
    public async Task Login_11_falhas_mesmo_usuario_ips_diferentes_da_429()
    {
        using var host = await CriarAsync(configFake: f => f.Ok = false,
            config: new Dictionary<string, string?> { ["ForwardedHeaders:KnownNetwork"] = "0.0.0.0/0" });
        using var c = new Cliente(host.Factory);

        for (var i = 1; i <= 10; i++)
        {
            var r = await c.PostJsonAsync("/api/login", new { usuario = "edu", senha = "x" },
                xForwardedFor: "10.0.0." + i);
            Assert.Equal(401, (int)r.StatusCode);
        }

        var decimaPrimeira = await c.PostJsonAsync("/api/login", new { usuario = "edu", senha = "x" },
            xForwardedFor: "10.0.0.99");
        Assert.Equal(429, (int)decimaPrimeira.StatusCode);
    }

    [Fact]
    public async Task Resposta_tem_permissions_policy_e_coop()
    {
        using var host = await CriarAsync();
        using var c = new Cliente(host.Factory);

        var r = await c.GetAsync("/api/antiforgery");

        Assert.True(r.Headers.TryGetValues("Permissions-Policy", out var politicas));
        var politica = string.Join(",", politicas);
        foreach (var recurso in new[] { "camera=()", "microphone=()", "geolocation=()", "payment=()" })
            Assert.Contains(recurso, politica);
        Assert.True(r.Headers.TryGetValues("Cross-Origin-Opener-Policy", out var coop));
        Assert.Equal("same-origin", coop.Single());
    }

    [Fact]
    public async Task Sem_sessao_me_e_dados_401()
    {
        using var host = await CriarAsync();
        using var c = new Cliente(host.Factory);

        Assert.Equal(401, (int)(await c.GetAsync("/api/me")).StatusCode);
        Assert.Equal(401, (int)(await c.GetAsync("/api/dados")).StatusCode);
        Assert.Equal(401, (int)(await c.GetAsync("/api/admin/evolucao")).StatusCode);
    }

    [Fact]
    public async Task Logout_204_e_me_volta_a_401()
    {
        using var host = await CriarAsync();
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "edu", senha = "x" });

        var logout = await c.PostJsonAsync("/api/logout", new { });
        Assert.Equal(204, (int)logout.StatusCode);

        var me = await c.GetAsync("/api/me");
        Assert.Equal(401, (int)me.StatusCode);
    }

    [Fact]
    public async Task Gestor_vinculado_recebe_so_o_escopo_e_grava_open()
    {
        using var host = await CriarAsync();
        await SeedVinculoAsync(host.Factory, FakeLdapLogin.SidFixo, "edu", Texto.Norm(Ger));
        await SeedCompetenciaAsync(host.Factory, Cenario());
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "edu", senha = "x" });

        var dados = await c.GetAsync("/api/dados");
        Assert.Equal(200, (int)dados.StatusCode);
        Assert.True(dados.Headers.TryGetValues("Cache-Control", out var cc)
            && cc.Contains("no-store", StringComparer.OrdinalIgnoreCase));

        using var doc = Json(await dados.Content.ReadAsStringAsync());
        var root = doc.RootElement;
        Assert.False(root.GetProperty("scope").GetProperty("ehAuditor").GetBoolean());
        Assert.Equal("Gerência — " + Ger, root.GetProperty("scope").GetProperty("rotulo").GetString());

        var secoes = root.GetProperty("scope").GetProperty("secoes").EnumerateArray().Select(x => x.GetString()!).ToList();
        Assert.Contains("SECAO ALFA", secoes);
        Assert.DoesNotContain("SECAO BETA", secoes);

        var collabs = root.GetProperty("collabs").EnumerateArray().ToList();
        Assert.Equal(2, collabs.Count);
        var chapas = collabs.Select(x => x[0].GetString()!).ToHashSet();
        Assert.Equal(new[] { "000001", "000002" }.ToHashSet(), chapas);
        Assert.DoesNotContain("000003", chapas);
        Assert.Equal(Ger, collabs.Single(x => x[0].GetString() == "000001")[3].GetString());

        var rows = root.GetProperty("rows").EnumerateArray().ToList();
        Assert.Equal(2, rows.Count);
        var d20 = new DateOnly(2026, 8, 20);
        Assert.Contains(rows, r => r[1].GetString() == "20/08"
            && r[2].GetString() == Dia(d20) && r[3].GetInt32() == 60);

        Assert.True(await ExisteEventoAsync(host.Factory, "edu", "open"));
    }

    [Fact]
    public async Task Gestor_sem_vinculo_dados_403_semVinculo_no_store()
    {
        using var host = await CriarAsync();
        await SeedCompetenciaAsync(host.Factory, Cenario());
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "edu", senha = "x" });

        var dados = await c.GetAsync("/api/dados");
        Assert.Equal(403, (int)dados.StatusCode);
        Assert.True(dados.Headers.TryGetValues("Cache-Control", out var cc)
            && cc.Contains("no-store", StringComparer.OrdinalIgnoreCase));
        using var doc = Json(await dados.Content.ReadAsStringAsync());
        Assert.Equal("semVinculo", doc.RootElement.GetProperty("motivo").GetString());
    }

    [Fact]
    public async Task Auditor_ve_todas_as_secoes_e_nao_grava_open()
    {
        using var host = await CriarAsync(configFake: f => { f.EhAuditor = true; f.GruposAuditor = true; });
        await SeedCompetenciaAsync(host.Factory, Cenario());
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var me = await c.GetAsync("/api/me");
        using var meDoc = Json(await me.Content.ReadAsStringAsync());
        Assert.Equal("auditor", meDoc.RootElement.GetProperty("papel").GetString());

        var dados = await c.GetAsync("/api/dados");
        Assert.Equal(200, (int)dados.StatusCode);
        using var doc = Json(await dados.Content.ReadAsStringAsync());
        var root = doc.RootElement;
        Assert.True(root.GetProperty("scope").GetProperty("ehAuditor").GetBoolean());

        var secoes = root.GetProperty("scope").GetProperty("secoes").EnumerateArray().Select(x => x.GetString()!).ToList();
        Assert.Contains("SECAO ALFA", secoes);
        Assert.Contains("SECAO BETA", secoes);

        var collabs = root.GetProperty("collabs").EnumerateArray().ToList();
        Assert.Equal(3, collabs.Count);
        Assert.Equal(3, root.GetProperty("rows").EnumerateArray().Count());

        Assert.False(await ExisteEventoAsync(host.Factory, "admin", "open"));
    }

    // "21975" e "021975" são a mesma pessoa: o painel não pode contá-la duas vezes.
    [Fact]
    public async Task Payload_agrupa_chapa_com_e_sem_zeros_como_uma_pessoa()
    {
        using var host = await CriarAsync(configFake: f => { f.EhAuditor = true; f.GruposAuditor = true; });
        await SeedCompetenciaAsync(host.Factory, new CompetenciaDados
        {
            Nome = "Setembro/2026",
            PeriodoInicio = new DateOnly(2026, 8, 20),
            PeriodoFim = new DateOnly(2026, 9, 19),
            Secoes = { new SecaoDados { Descricao = "SECAO ALFA", Supervisor = "SUP A", Gerencia = Ger, Diretoria = "DIR A" } },
            Lancamentos =
            {
                new LancamentoDados { Chapa = "21975", Nome = "JOAO", Funcao = "F", Secao = "SECAO ALFA", Data = new DateOnly(2026, 8, 20), Minutos = 60 },
                new LancamentoDados { Chapa = "021975", Nome = "JOAO", Funcao = "F", Secao = "SECAO ALFA", Data = new DateOnly(2026, 8, 21), Minutos = 30 },
            }
        });
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        using var doc = Json(await (await c.GetAsync("/api/dados")).Content.ReadAsStringAsync());
        var root = doc.RootElement;
        Assert.Single(root.GetProperty("collabs").EnumerateArray());
        var rows = root.GetProperty("rows").EnumerateArray().ToList();
        Assert.Equal(2, rows.Count);
        Assert.All(rows, r => Assert.Equal(0, r[0].GetInt32()));
    }

    [Fact]
    public async Task Me_papel_vem_do_revalidador_nao_do_claim()
    {
        // EhAuditorAsync=true, mas memberOf SEM o grupo → o login não emite claim Role;
        // mesmo assim /api/me deve reportar auditor (policy → revalidador).
        using var host = await CriarAsync(configFake: f => { f.EhAuditor = true; f.GruposAuditor = false; });
        using var c = new Cliente(host.Factory);

        var login = await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });
        using var loginDoc = Json(await login.Content.ReadAsStringAsync());
        Assert.Equal("gestor", loginDoc.RootElement.GetProperty("papel").GetString());

        var me = await c.GetAsync("/api/me");
        using var meDoc = Json(await me.Content.ReadAsStringAsync());
        Assert.Equal("auditor", meDoc.RootElement.GetProperty("papel").GetString());
    }

    [Fact]
    public async Task Audit_valido_204_persiste_e_tipo_invalido_400()
    {
        using var host = await CriarAsync();
        await SeedCompetenciaAsync(host.Factory, Cenario());
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "edu", senha = "x" });

        var valido = await c.PostJsonAsync("/api/audit", new { tipo = "heartbeat" });
        Assert.Equal(204, (int)valido.StatusCode);
        Assert.True(await ExisteEventoAsync(host.Factory, "edu", "heartbeat"));

        var invalido = await c.PostJsonAsync("/api/audit", new { tipo = "explodir" });
        Assert.Equal(400, (int)invalido.StatusCode);
    }

    [Fact]
    public async Task Audit_sem_token_antiforgery_valido_400()
    {
        using var host = await CriarAsync();
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "edu", senha = "x" });

        var semToken = await c.PostCruAsync("/api/audit", new { tipo = "heartbeat" }, Cliente.Origin, null);
        Assert.Equal(400, (int)semToken.StatusCode);

        var tokenInvalido = await c.PostCruAsync("/api/audit", new { tipo = "heartbeat" }, Cliente.Origin, "token-lixo");
        Assert.Equal(400, (int)tokenInvalido.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("null")]
    [InlineData("http://outra.origem")]
    public async Task Escrita_com_origin_ausente_null_ou_cruzada_403(string? origin)
    {
        using var host = await CriarAsync();
        using var c = new Cliente(host.Factory);

        var r = await c.PostCruAsync("/api/audit", new { tipo = "heartbeat" }, origin, null);
        Assert.Equal(403, (int)r.StatusCode);
    }

    [Fact]
    public async Task Em_production_o_di_resolve_LdapLoginService()
    {
        // Em Production o fake de dev (DevLdapLogin) nunca é registrado: o DI resolve o real.
        using var host = await CriarAsync(usarFake: false);
        using var scope = host.Factory.Services.CreateScope();
        var ldap = scope.ServiceProvider.GetRequiredService<ILdapLogin>();
        Assert.IsType<LdapLoginService>(ldap);
    }

    // ----- helpers ---------------------------------------------------------

    private static CompetenciaDados Cenario() => new()
    {
        Nome = "Setembro/2026",
        PeriodoInicio = new DateOnly(2026, 8, 20),
        PeriodoFim = new DateOnly(2026, 9, 19),
        Secoes =
        {
            new SecaoDados { Descricao = "SECAO ALFA", Supervisor = "SUP A", Gerencia = Ger, Diretoria = "DIR A" },
            new SecaoDados { Descricao = "SECAO BETA", Supervisor = "SUP B", Gerencia = "MARIA OUTRA", Diretoria = "DIR B" },
        },
        Lancamentos =
        {
            new LancamentoDados { Chapa = "000001", Nome = "JOAO", Funcao = "F", Secao = "SECAO ALFA", Data = new DateOnly(2026, 8, 20), Minutos = 60 },
            new LancamentoDados { Chapa = "000002", Nome = "MARIA", Funcao = "F", Secao = "SECAO ALFA", Data = new DateOnly(2026, 8, 21), Minutos = 120 },
            new LancamentoDados { Chapa = "000003", Nome = "PEDRO", Funcao = "F", Secao = "SECAO BETA", Data = new DateOnly(2026, 8, 20), Minutos = 45 },
        }
    };

    private static string Dia(DateOnly d)
    {
        var nome = CultureInfo.GetCultureInfo("pt-BR").DateTimeFormat.GetDayName(d.DayOfWeek);
        return char.ToUpperInvariant(nome[0]) + nome[1..];
    }

    private static async Task<Host> CriarAsync(bool usarFake = true, Action<FakeLdapLogin>? configFake = null,
        IDictionary<string, string?>? config = null)
    {
        var dir = Path.Combine(Path.GetTempPath(), "he-api-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var db = Path.Combine(dir, "api.db");
        var cs = "Data Source=" + db + ";Foreign Keys=True";

        var ldap = new FakeLdapLogin(true);
        configFake?.Invoke(ldap);

        var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Production");
            if (config is not null)
                foreach (var kv in config)
                    b.UseSetting(kv.Key, kv.Value);
            b.ConfigureServices(svc =>
            {
                // O appsettings do content root vence a config de teste no WebApplicationFactory;
                // por isso o banco é trocado por override de serviço (último registro vence).
                svc.AddScoped(_ =>
                {
                    var ob = new DbContextOptionsBuilder<AppDbContext>();
                    ob.UseSqlite(cs);
                    return ob.Options;
                });
                if (usarFake)
                {
                    svc.AddSingleton(ldap);
                    svc.AddSingleton<ILdapLogin>(ldap);
                    svc.AddSingleton<IAuditoriaRevalidador>(ldap);
                }
            });
        });

        return new Host(factory, ldap, dir);
    }

    private static async Task SeedCompetenciaAsync(WebApplicationFactory<Program> factory, CompetenciaDados dados)
    {
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<HeStore>();
        await store.SubstituirCompetenciaAsync(dados, "admin");
    }

    private static async Task SeedVinculoAsync(WebApplicationFactory<Program> factory, string sid, string sam, string norm)
    {
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<HeStore>();
        await store.VincularAsync(sid, sam, "Usuário Teste", norm, "admin");
    }

    private static async Task SeedFolhaAsync(WebApplicationFactory<Program> factory, FolhaDados dados)
    {
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<HeStore>();
        await store.SubstituirFolhaAsync(dados, "admin");
    }

    private static async Task<bool> ExisteEventoAsync(WebApplicationFactory<Program> factory, string sam, string tipo)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.EventosAcesso.AsNoTracking().AnyAsync(e => e.SamAccountName == sam && e.Tipo == tipo);
    }

    private static JsonDocument Json(string body) => JsonDocument.Parse(body);

    private sealed class Host : IDisposable
    {
        public WebApplicationFactory<Program> Factory;
        public FakeLdapLogin Ldap;
        private readonly string _dir;

        public Host(WebApplicationFactory<Program> factory, FakeLdapLogin ldap, string dir)
        {
            Factory = factory;
            Ldap = ldap;
            _dir = dir;
        }

        public void Dispose()
        {
            Factory.Dispose();
            try { Directory.Delete(_dir, recursive: true); } catch (IOException) { }
        }
    }

    private sealed class Cliente : IDisposable
    {
        internal const string Origin = "http://localhost";
        private readonly HttpClient _http;
        private readonly Dictionary<string, string> _cookies = new(StringComparer.OrdinalIgnoreCase);
        private string? _xsrf;

        public Cliente(WebApplicationFactory<Program> factory)
            => _http = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        public void Dispose() => _http.Dispose();

        // POST cru sem renovação de XSRF: permite forjar/omitir token e Origin nos
        // testes negativos de antiforgery/origem estrita.
        public async Task<HttpResponseMessage> PostCruAsync(string url, object corpo, string? origin, string? xsrf)
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(corpo) };
            if (_cookies.Count > 0)
                req.Headers.Add("Cookie", string.Join("; ", _cookies.Select(k => k.Key + "=" + k.Value)));
            if (origin is not null)
                req.Headers.Add("Origin", origin);
            if (xsrf is not null)
                req.Headers.Add("X-XSRF-TOKEN", xsrf);
            var r = await _http.SendAsync(req);
            Coletar(r);
            return r;
        }

        public async Task<HttpResponseMessage> GetAsync(string url)
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            Anexar(req);
            var r = await _http.SendAsync(req);
            Coletar(r);
            return r;
        }

        public async Task<HttpResponseMessage> PostJsonAsync(string url, object corpo, string? xForwardedFor = null)
        {
            await GarantirXsrfAsync();
            using var req = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(corpo) };
            Anexar(req);
            req.Headers.Add("X-XSRF-TOKEN", _xsrf!);
            if (xForwardedFor is not null)
                req.Headers.Add("X-Forwarded-For", xForwardedFor);
            var r = await _http.SendAsync(req);
            Coletar(r);

            // O token antiforgery é vinculado à identidade autenticada no momento da emissão:
            // após login/logout o token antigo deixa de valer — força renovação na próxima escrita.
            if ((url == "/api/login" && r.StatusCode == HttpStatusCode.OK)
                || (url == "/api/logout" && r.StatusCode == HttpStatusCode.NoContent))
            {
                _xsrf = null;
            }
            return r;
        }

        private async Task GarantirXsrfAsync()
        {
            if (_xsrf is not null) return;
            using var resp = await GetAsync("/api/antiforgery");
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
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
