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
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;

namespace He.App.Tests.Health;

public class ContaBuscaHealthCheckTests
{
    private const string MensagemCredencial =
        "LDAP: credencial da conta de busca rejeitada (Auth:Ldap:SearchPassword). Login de todos os usuários vai falhar.";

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

    private static ContaBuscaHealthCheck Criar(
        IContaBuscaVerificador verificador, FakeLogger<ContaBuscaHealthCheck> log, IConfiguration cfg)
        => new(verificador, new MemoryCache(new MemoryCacheOptions()), cfg, log);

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
            try { Directory.Delete(dir, recursive: true); } catch (IOException) { }
        }
    }
}
