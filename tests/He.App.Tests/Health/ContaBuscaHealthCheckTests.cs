using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using He.App.Data;
using He.App.Health;
using He.App.Identity;
using He.App.Tests.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;

namespace He.App.Tests.Health;

public class ContaBuscaHealthCheckTests : IDisposable
{
    private const string MensagemCredencial =
        "LDAP: credencial da conta de busca rejeitada (Auth:Ldap:SearchPassword). Login de todos os usuários vai falhar.";

    private readonly List<MemoryCache> _caches = new();

    public void Dispose()
    {
        foreach (var cache in _caches) cache.Dispose();
    }

    [Fact]
    public async Task Credencial_rejeitada_e_Degraded_e_loga_erro()
    {
        var verificador = new FakeVerificador(ContaBuscaStatus.CredencialRejeitada);
        var log = new FakeLogger<ContaBuscaHealthCheck>();
        var check = Criar(verificador, log, ServidorConfigurado());

        var resultado = await check.CheckHealthAsync(new HealthCheckContext());

        Assert.Equal(HealthStatus.Degraded, resultado.Status);
        Assert.Contains(log.Entries, e => e.Level == LogLevel.Error && e.Message == MensagemCredencial);
    }

    [Fact]
    public async Task Ok_e_Healthy()
    {
        var verificador = new FakeVerificador(ContaBuscaStatus.Ok);
        var check = Criar(verificador, new FakeLogger<ContaBuscaHealthCheck>(), ServidorConfigurado());

        var resultado = await check.CheckHealthAsync(new HealthCheckContext());

        Assert.Equal(HealthStatus.Healthy, resultado.Status);
    }

    [Fact]
    public async Task Indisponivel_e_Degraded()
    {
        var verificador = new FakeVerificador(ContaBuscaStatus.Indisponivel);
        var check = Criar(verificador, new FakeLogger<ContaBuscaHealthCheck>(), ServidorConfigurado());

        var resultado = await check.CheckHealthAsync(new HealthCheckContext());

        Assert.Equal(HealthStatus.Degraded, resultado.Status);
    }

    [Fact]
    public async Task Resultado_fica_em_cache_5_min()
    {
        var verificador = new FakeVerificador(ContaBuscaStatus.Ok);
        var check = Criar(verificador, new FakeLogger<ContaBuscaHealthCheck>(), ServidorConfigurado());

        await check.CheckHealthAsync(new HealthCheckContext());
        await check.CheckHealthAsync(new HealthCheckContext());

        Assert.Equal(1, verificador.Chamadas);
    }

    [Fact]
    public async Task DevLdap_e_Healthy_sem_chamar_verificador()
    {
        var verificador = new FakeVerificador(ContaBuscaStatus.CredencialRejeitada);
        var cfg = Configuracao(new Dictionary<string, string?>
        {
            ["Auth:DevLdap:Enable"] = "true",
            ["Auth:Ldap:Server"] = "dc01.chs.local:636",
        });
        var check = Criar(verificador, new FakeLogger<ContaBuscaHealthCheck>(), cfg);

        var resultado = await check.CheckHealthAsync(new HealthCheckContext());

        Assert.Equal(HealthStatus.Healthy, resultado.Status);
        Assert.Equal(0, verificador.Chamadas);
    }

    [Fact]
    public async Task Server_vazio_e_Healthy_sem_chamar_verificador()
    {
        var verificador = new FakeVerificador(ContaBuscaStatus.CredencialRejeitada);
        var check = Criar(verificador, new FakeLogger<ContaBuscaHealthCheck>(), Configuracao(new()));

        var resultado = await check.CheckHealthAsync(new HealthCheckContext());

        Assert.Equal(HealthStatus.Healthy, resultado.Status);
        Assert.Equal(0, verificador.Chamadas);
    }

    private static IConfiguration ServidorConfigurado() => Configuracao(new Dictionary<string, string?>
    {
        ["Auth:Ldap:Server"] = "dc01.chs.local:636",
    });

    private static IConfiguration Configuracao(Dictionary<string, string?> valores)
        => new ConfigurationBuilder().AddInMemoryCollection(valores).Build();

    private ContaBuscaHealthCheck Criar(
        IContaBuscaVerificador verificador, FakeLogger<ContaBuscaHealthCheck> log, IConfiguration cfg)
    {
        var cache = new MemoryCache(new MemoryCacheOptions());
        _caches.Add(cache);
        return new ContaBuscaHealthCheck(verificador, cache, cfg, log);
    }

}

public class AdSearchVerificacaoTests
{
    private const string Servidor = "127.0.0.1:1"; // porta fechada: conexão recusa sem tocar em DC

    [Theory]
    [InlineData("", "senha")]
    [InlineData("svc", "")]
    [InlineData("  ", "senha")]
    [InlineData("svc", null)]
    public async Task Credencial_de_busca_vazia_e_CredencialRejeitada_sem_bind(string? usuario, string? senha)
    {
        // Sem a checagem prévia, o bind anônimo/vazio poderia responder Ok; aqui o servidor
        // inalcançável faria o resultado ser Indisponivel se houvesse tentativa de bind.
        var servico = Criar(usuario, senha, new FakeLogger<AdSearchService>());

        var status = await servico.VerificarAsync(CancellationToken.None);

        Assert.Equal(ContaBuscaStatus.CredencialRejeitada, status);
    }

    [Fact]
    public async Task Falha_de_conexao_e_Indisponivel_logando_tipo_sem_expor_senha()
    {
        const string senha = "senha-secreta-de-teste";
        var log = new FakeLogger<AdSearchService>();
        var servico = Criar("svc", senha, log);

        var status = await servico.VerificarAsync(CancellationToken.None);

        Assert.Equal(ContaBuscaStatus.Indisponivel, status);
        var aviso = Assert.Single(log.Entries, e => e.Level == LogLevel.Warning);
        Assert.Contains("Verificação da conta de busca falhou", aviso.Message);
        Assert.Contains("codigo", aviso.Message);
        Assert.DoesNotContain(senha, aviso.Message);
    }

    private static AdSearchService Criar(string? usuario, string? senha, FakeLogger<AdSearchService> log)
    {
        var cfg = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Auth:Ldap:UseSsl"] = "true",
            ["Auth:Ldap:Server"] = Servidor,
            ["Auth:Ldap:SearchUser"] = usuario,
            ["Auth:Ldap:SearchPassword"] = senha,
        }).Build();
        return new AdSearchService(cfg, log);
    }
}

internal sealed class FakeVerificador(ContaBuscaStatus status) : IContaBuscaVerificador
{
    public int Chamadas { get; private set; }

    public Task<ContaBuscaStatus> VerificarAsync(CancellationToken ct)
    {
        Chamadas++;
        return Task.FromResult(status);
    }
}

public class ContaBuscaHealthApiTests
{
    [Fact]
    public async Task Health_ready_com_credencial_rejeitada_responde_200_degraded()
    {
        // O check TCP do LDAPS (LdapHealthCheck) também roda em /health/ready: aponta para um
        // listener local para que só a verificação de credencial decida o status.
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var porta = ((IPEndPoint)listener.LocalEndpoint).Port;

        var dir = Path.Combine(Path.GetTempPath(), "he-health-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var cs = "Data Source=" + Path.Combine(dir, "health.db") + ";Foreign Keys=True";
        var verificador = new FakeVerificador(ContaBuscaStatus.CredencialRejeitada);

        try
        {
            using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
            {
                b.UseEnvironment("Production");
                // ConfigureAppConfiguration vence o appsettings.json (UseSetting não vence chave presente).
                b.ConfigureAppConfiguration((_, cfg) => cfg.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Auth:Ldap:Server"] = "127.0.0.1:" + porta,
                }));
                b.ConfigureServices(svc =>
                {
                    svc.AddScoped(_ =>
                    {
                        var ob = new DbContextOptionsBuilder<AppDbContext>();
                        ob.UseSqlite(cs);
                        return ob.Options;
                    });
                    svc.AddSingleton<IContaBuscaVerificador>(verificador);
                });
            });
            using var cliente = factory.CreateClient();

            var resposta = await cliente.GetAsync("/health/ready");
            var corpo = await resposta.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
            Assert.Contains("\"Degraded\"", corpo);
            Assert.Equal(1, verificador.Chamadas);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(dir, recursive: true);
        }
    }
}
