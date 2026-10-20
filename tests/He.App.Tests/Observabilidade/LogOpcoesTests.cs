using System;
using System.Collections.Generic;
using System.IO;
using He.App.Observabilidade;
using Microsoft.Extensions.Configuration;

namespace He.App.Tests.Observabilidade;

public class LogOpcoesTests
{
    private static IConfiguration Cfg(params (string chave, string? valor)[] pares)
    {
        var dict = new Dictionary<string, string?>();
        foreach (var (k, v) in pares) dict[k] = v;
        return new ConfigurationBuilder().AddInMemoryCollection(dict).Build();
    }

    [Fact]
    public void RetencaoDias_ausente_usa_default_sem_aviso()
    {
        var dias = LogOpcoes.RetencaoDias(Cfg(), out var aviso);
        Assert.Equal(LogOpcoes.RetencaoPadraoDias, dias);
        Assert.Null(aviso);
    }

    [Fact]
    public void RetencaoDias_valido_e_respeitado()
    {
        var dias = LogOpcoes.RetencaoDias(Cfg(("Logs:RetencaoDias", "7")), out var aviso);
        Assert.Equal(7, dias);
        Assert.Null(aviso);
    }

    // O Serilog exige retainedFileCountLimit >= 1 e lança na construção do sink, que roda
    // dentro do delegate do UseSerilog — ou seja, derrubaria o app no build do host por
    // causa de uma config de log. Valor fora de faixa tem que virar default, não exceção.
    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("-999")]
    public void RetencaoDias_menor_que_um_cai_no_default_com_aviso(string bruto)
    {
        var dias = LogOpcoes.RetencaoDias(Cfg(("Logs:RetencaoDias", bruto)), out var aviso);
        Assert.Equal(LogOpcoes.RetencaoPadraoDias, dias);
        Assert.NotNull(aviso);
        Assert.Contains(">= 1", aviso);
    }

    // GetValue<int> lança em valor não-numérico; por isso a leitura é por string + TryParse.
    [Theory]
    [InlineData("abc")]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("3.5")]
    public void RetencaoDias_nao_numerico_cai_no_default_sem_lancar(string bruto)
    {
        var dias = LogOpcoes.RetencaoDias(Cfg(("Logs:RetencaoDias", bruto)), out _);
        Assert.Equal(LogOpcoes.RetencaoPadraoDias, dias);
    }

    [Fact]
    public void DiretorioUtilizavel_cria_e_aceita_escrita()
    {
        var dir = Path.Combine(Path.GetTempPath(), "he-log-" + Guid.NewGuid().ToString("N"));
        try
        {
            Assert.True(LogOpcoes.DiretorioUtilizavel(dir, out var erro), erro);
            Assert.Null(erro);
            Assert.True(Directory.Exists(dir));
            // A sentinela não pode ficar para trás sujando o diretório de log.
            Assert.Empty(Directory.GetFiles(dir));
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void DiretorioUtilizavel_falha_sem_lancar_quando_caminho_e_invalido()
    {
        // Caminho cujo "pai" é um arquivo: CreateDirectory falha em Windows e Linux.
        var arquivo = Path.Combine(Path.GetTempPath(), "he-log-" + Guid.NewGuid().ToString("N") + ".tmp");
        File.WriteAllText(arquivo, "x");
        try
        {
            var ok = LogOpcoes.DiretorioUtilizavel(Path.Combine(arquivo, "logs"), out var erro);
            Assert.False(ok);
            Assert.False(string.IsNullOrWhiteSpace(erro));
        }
        finally
        {
            File.Delete(arquivo);
        }
    }
}
