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
    public async Task Sem_sessao_me_e_dados_401()
    {
        using var host = await CriarAsync();
        using var c = new Cliente(host.Factory);

        Assert.Equal(401, (int)(await c.GetAsync("/api/me")).StatusCode);
        Assert.Equal(401, (int)(await c.GetAsync("/api/dados")).StatusCode);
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

    [Fact]
    public async Task Evolucao_agrega_folha_e_respeita_escopo_do_gestor()
    {
        using var host = await CriarAsync();
        await SeedVinculoAsync(host.Factory, FakeLdapLogin.SidFixo, "edu", Texto.Norm(Ger));
        await SeedFolhaAsync(host.Factory, new FolhaDados
        {
            Nome = "03/2026",
            Ano = 2026,
            Mes = 3,
            Lancamentos =
            {
                new FolhaLancamentoDados { Chapa = "000001", Nome = "JOAO", Funcao = "F", Secao = "SECAO ALFA", Supervisor = "SUP A", Gerencia = Ger, Diretoria = "DIR A", Evento = "HE60", Horas = 10, Valor = 100 },
                new FolhaLancamentoDados { Chapa = "000002", Nome = "MARIA", Funcao = "F", Secao = "SECAO BETA", Supervisor = "SUP B", Gerencia = "MARIA OUTRA", Diretoria = "DIR B", Evento = "DSR", Horas = 0, Valor = 50 },
            }
        });
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "edu", senha = "x" });

        var r = await c.GetAsync("/api/evolucao");
        Assert.Equal(200, (int)r.StatusCode);
        Assert.True(r.Headers.TryGetValues("Cache-Control", out var cc)
            && cc.Contains("no-store", StringComparer.OrdinalIgnoreCase));

        using var doc = Json(await r.Content.ReadAsStringAsync());
        var kpis = doc.RootElement.GetProperty("kpis");
        Assert.Equal(100m, kpis.GetProperty("valor").GetDecimal());
        Assert.Equal(1, kpis.GetProperty("colaboradores").GetInt32());
        Assert.Equal(10m, kpis.GetProperty("horas").GetDecimal());

        var colabs = doc.RootElement.GetProperty("colaboradores").EnumerateArray().ToList();
        Assert.Single(colabs);
        Assert.Equal("000001", colabs[0].GetProperty("chapa").GetString());
    }

    [Fact]
    public async Task Evolucao_auditor_ve_tudo_e_sem_folha_404()
    {
        using var host = await CriarAsync(configFake: f => { f.EhAuditor = true; f.GruposAuditor = true; });
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var semFolha = await c.GetAsync("/api/evolucao");
        Assert.Equal(404, (int)semFolha.StatusCode);
        using (var vazio = Json(await semFolha.Content.ReadAsStringAsync()))
            Assert.Equal("semFolha", vazio.RootElement.GetProperty("motivo").GetString());

        await SeedFolhaAsync(host.Factory, new FolhaDados
        {
            Nome = "04/2026",
            Ano = 2026,
            Mes = 4,
            Lancamentos =
            {
                new FolhaLancamentoDados { Chapa = "1", Nome = "A", Secao = "S1", Supervisor = "X", Gerencia = "G1", Diretoria = "D1", Evento = "HE100", Horas = 5, Valor = 200 },
                new FolhaLancamentoDados { Chapa = "2", Nome = "B", Secao = "S2", Supervisor = "Y", Gerencia = "G2", Diretoria = "D2", Evento = "HE60", Horas = 3, Valor = 90 },
            }
        });

        var r = await c.GetAsync("/api/evolucao");
        Assert.Equal(200, (int)r.StatusCode);
        using var doc = Json(await r.Content.ReadAsStringAsync());
        Assert.Equal(2, doc.RootElement.GetProperty("colaboradores").EnumerateArray().Count());
        Assert.Equal(290m, doc.RootElement.GetProperty("kpis").GetProperty("valor").GetDecimal());
        Assert.Single(doc.RootElement.GetProperty("meses").EnumerateArray());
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

    private static async Task<Host> CriarAsync(bool usarFake = true, Action<FakeLdapLogin>? configFake = null)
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

        public async Task<HttpResponseMessage> PostJsonAsync(string url, object corpo)
        {
            await GarantirXsrfAsync();
            using var req = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(corpo) };
            Anexar(req);
            req.Headers.Add("X-XSRF-TOKEN", _xsrf!);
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
