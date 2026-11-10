using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using He.App.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace He.App.Tests;

/// Regressão do commit e978738: a purga de retenção ainda lia a configuração com
/// GetValue no topo do BackgroundService. Um erro de digitação em Lgpd__RetencaoDias
/// derrubava o host inteiro (StopHost) e um valor 0 desligava a purga em silêncio.
public class RetencaoAgendadaConfigTests
{
    private static IConfiguration Cfg(params (string chave, string? valor)[] pares)
    {
        var dict = new Dictionary<string, string?>();
        foreach (var (k, v) in pares) dict[k] = v;
        return new ConfigurationBuilder().AddInMemoryCollection(dict).Build();
    }

    [Theory]
    [InlineData("365d", "3")]
    [InlineData("365", "3h")]
    public async Task Configuracao_nao_numerica_nao_derruba_o_servico(string dias, string hora)
    {
        var cfg = Cfg(("Lgpd:RetencaoDias", dias), ("Lgpd:HoraPurgeUtc", hora));
        var scopes = new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();
        var svc = new RetencaoAgendada(scopes, cfg, NullLogger<RetencaoAgendada>.Instance);
        using var cts = new CancellationTokenSource();

        await svc.StartAsync(cts.Token);

        Assert.False(svc.ExecuteTask!.IsFaulted);
        await svc.StopAsync(CancellationToken.None);
    }

    [Theory]
    [InlineData("365d")]
    [InlineData("0")]
    [InlineData("-5")]
    public void Dias_invalido_usa_o_padrao_365_com_aviso_em_vez_de_desligar_a_purga(string dias)
    {
        var (d, _, avisos) = RetencaoAgendada.LerConfiguracao(Cfg(("Lgpd:RetencaoDias", dias)));

        Assert.Equal(365, d);
        Assert.Contains(avisos, a => a.Contains("Lgpd:RetencaoDias"));
    }

    [Theory]
    [InlineData("24")]
    [InlineData("-1")]
    [InlineData("3h")]
    public void Hora_fora_de_0_a_23_usa_3_com_aviso(string hora)
    {
        var (_, h, avisos) = RetencaoAgendada.LerConfiguracao(Cfg(("Lgpd:HoraPurgeUtc", hora)));

        Assert.Equal(3, h);
        Assert.Contains(avisos, a => a.Contains("Lgpd:HoraPurgeUtc"));
    }

    [Fact]
    public void Dias_acima_de_3650_usa_365_com_aviso()
    {
        var (d, _, avisos) = RetencaoAgendada.LerConfiguracao(Cfg(("Lgpd:RetencaoDias", "99999")));

        Assert.Equal(365, d);
        Assert.Contains(avisos, a => a.Contains("Lgpd:RetencaoDias"));
    }

    [Fact]
    public void Dias_no_teto_de_3650_e_aceito_sem_aviso()
    {
        var (d, _, avisos) = RetencaoAgendada.LerConfiguracao(Cfg(("Lgpd:RetencaoDias", "3650")));

        Assert.Equal(3650, d);
        Assert.Empty(avisos);
    }

    [Fact]
    public void Valores_validos_sao_respeitados_sem_aviso()
    {
        var (d, h, avisos) = RetencaoAgendada.LerConfiguracao(
            Cfg(("Lgpd:RetencaoDias", "180"), ("Lgpd:HoraPurgeUtc", "0")));

        Assert.Equal(180, d);
        Assert.Equal(0, h);
        Assert.Empty(avisos);
    }
}
