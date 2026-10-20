using System.Collections.Generic;
using He.App;
using Microsoft.Extensions.Configuration;

namespace He.App.Tests;

public class ConfigSeguroTests
{
    private static IConfiguration Cfg(params (string chave, string? valor)[] pares)
    {
        var dict = new Dictionary<string, string?>();
        foreach (var (k, v) in pares) dict[k] = v;
        return new ConfigurationBuilder().AddInMemoryCollection(dict).Build();
    }

    [Fact]
    public void Chave_ausente_devolve_o_default_sem_aviso()
    {
        var v = ConfigSeguro.Inteiro(Cfg(), 30, 1, out var aviso, "X:Y");
        Assert.Equal(30, v);
        Assert.Null(aviso);
    }

    [Fact]
    public void Valor_valido_e_respeitado()
    {
        var v = ConfigSeguro.Inteiro(Cfg(("X:Y", "7")), 30, 1, out var aviso, "X:Y");
        Assert.Equal(7, v);
        Assert.Null(aviso);
    }

    // O motivo de existir: GetValue<int> LANÇA aqui, e no topo de um BackgroundService
    // isso derruba a aplicação (StopHost). Erro de digitação não pode tirar o app do ar.
    [Theory]
    [InlineData("24h")]
    [InlineData("abc")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("3.5")]
    [InlineData("1e3")]
    public void Valor_nao_numerico_cai_no_default_sem_lancar(string bruto)
    {
        var v = ConfigSeguro.Inteiro(Cfg(("X:Y", bruto)), 30, 1, out _, "X:Y");
        Assert.Equal(30, v);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-5")]
    public void Valor_abaixo_do_minimo_cai_no_default_com_aviso(string bruto)
    {
        var v = ConfigSeguro.Inteiro(Cfg(("X:Y", bruto)), 30, 1, out var aviso, "X:Y");
        Assert.Equal(30, v);
        Assert.NotNull(aviso);
        Assert.Contains(">= 1", aviso);
    }

    // Renomear configuração sem fallback faria quem já tem a chave antiga no ambiente cair
    // no default em silêncio — exatamente o modo de falha que o typo Backup:RetercaoDias cria.
    [Fact]
    public void Chave_legada_e_usada_quando_a_nova_esta_ausente()
    {
        var v = ConfigSeguro.Inteiro(Cfg(("Backup:RetercaoDias", "45")), 30, 1, out _,
            "Backup:RetencaoDias", "Backup:RetercaoDias");
        Assert.Equal(45, v);
    }

    [Fact]
    public void Chave_nova_vence_a_legada_quando_as_duas_existem()
    {
        var v = ConfigSeguro.Inteiro(
            Cfg(("Backup:RetencaoDias", "15"), ("Backup:RetercaoDias", "45")), 30, 1, out _,
            "Backup:RetencaoDias", "Backup:RetercaoDias");
        Assert.Equal(15, v);
    }

    // Chave nova presente porém vazia não deve "esconder" a legada preenchida: string vazia
    // é equivalente a ausente, senão migrar a configuração pela metade perderia o valor.
    [Fact]
    public void Chave_nova_vazia_cede_vez_para_a_legada()
    {
        var v = ConfigSeguro.Inteiro(
            Cfg(("Backup:RetencaoDias", ""), ("Backup:RetercaoDias", "45")), 30, 1, out _,
            "Backup:RetencaoDias", "Backup:RetercaoDias");
        Assert.Equal(45, v);
    }
}
