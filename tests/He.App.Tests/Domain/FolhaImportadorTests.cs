using He.App.Domain;

namespace He.App.Tests.Domain;

public class FolhaImportadorTests
{
    private static string[] CabecalhoPadrao => new[]
    {
        "Cód. Filial Atual", "Filial Atual", "CHAPA", "NOME", "Situação Atual", "Função Atual",
        "Seção Atual", "SUPERVISOR", "GERENCIA", "DIRETORIA", "CPF", "Data Demissão", "ANOCOMP",
        "Período", "Prov/Desc/Base", "Cód. Evento", "Desc. Evento", "Ref. Evento", "MESCOMP",
        "Valor Evento Total",
    };

    [Fact]
    public void DerivaCompetenciaDoArquivoENormalizaEventos()
    {
        using var ms = new XlsxBuilder().ComFolha(CabecalhoPadrao,
            new object?[] { 1, "FILIAL", "019083", "EDILENE", "ATIVO", "ENFERMEIRO", "SEC A", "SUP A", "GER A", "DIR A", "123", null, 2026, "03/2026", "P", 1, "HORA EXTRA 60%", 10.5, 3, 210.50 },
            new object?[] { 1, "FILIAL", "019083", "EDILENE", "ATIVO", "ENFERMEIRO", "SEC A", "SUP A", "GER A", "DIR A", "123", null, 2026, "03/2026", "P", 2, "DSR HORA EXTRA", 0, 3, 35.10 }
        ).Gerar();

        var res = FolhaImportador.Importar(ms);

        Assert.False(res.Abortar);
        Assert.Empty(res.Erros);
        Assert.Equal("03/2026", res.Dados.Nome);
        Assert.Equal(2026, res.Dados.Ano);
        Assert.Equal(3, res.Dados.Mes);
        Assert.Equal(2, res.Dados.Lancamentos.Count);
        Assert.Equal("HE60", res.Dados.Lancamentos[0].Evento);
        Assert.Equal(10.5m, res.Dados.Lancamentos[0].Horas);
        Assert.Equal(210.50m, res.Dados.Lancamentos[0].Valor);
        Assert.Equal("DSR", res.Dados.Lancamentos[1].Evento);
        Assert.Equal("SEC A", res.Dados.Lancamentos[0].Secao);
        Assert.Equal("SUP A", res.Dados.Lancamentos[0].Supervisor);
        Assert.Equal("DIR A", res.Dados.Lancamentos[0].Diretoria);
    }

    [Fact]
    public void AceitaCabecalhoComCadeiaNoFimEOrdemDiferente()
    {
        string[] cab = new[]
        {
            "Cód. Filial Atual", "Filial Atual", "CHAPA", "NOME", "Situação Atual", "Função Atual",
            "Seção Atual", "CPF", "Data Demissão", "ANOCOMP", "Período", "Prov/Desc/Base",
            "Cód. Evento", "Desc. Evento", "Ref. Evento", "MESCOMP", "Valor Evento Total",
            "SUPERVISOR", "GERENCIA", "DIRETORIA",
        };
        using var ms = new XlsxBuilder().ComFolha(cab,
            new object?[] { 1, "FILIAL", "019084", "JULIANA", "ATIVO", "ENF", "SEC B", "999", null, 2026, "04/2026", "P", 1, "HORA EXTRA 100%", 8, 4, 400.00, "SUP B", "GER B", "DIR B" }
        ).Gerar();

        var res = FolhaImportador.Importar(ms);

        Assert.False(res.Abortar);
        Assert.Equal("04/2026", res.Dados.Nome);
        Assert.Single(res.Dados.Lancamentos);
        Assert.Equal("HE100", res.Dados.Lancamentos[0].Evento);
        Assert.Equal("SUP B", res.Dados.Lancamentos[0].Supervisor);
        Assert.Equal("GER B", res.Dados.Lancamentos[0].Gerencia);
    }

    [Fact]
    public void OverrideDeCompetenciaTemPrecedencia()
    {
        using var ms = new XlsxBuilder().ComFolha(CabecalhoPadrao,
            new object?[] { 1, "FILIAL", "019085", "REGINA", "ATIVO", "ENF", "SEC C", "SUP C", "GER C", "DIR C", "1", null, 2026, "05/2026", "P", 1, "HORA EXTRA 60%", 5, 5, 100.00 }
        ).Gerar();

        var res = FolhaImportador.Importar(ms, "07/2026");

        Assert.Equal("07/2026", res.Dados.Nome);
        Assert.Equal(7, res.Dados.Mes);
    }

    [Fact]
    public void UsaBaseGestorQuandoCadeiaVazia()
    {
        using var ms = new XlsxBuilder()
            .ComFolha(CabecalhoPadrao,
                new object?[] { 1, "FILIAL", "019087", "ANA", "ATIVO", "TEC", "SEC D", null, null, null, "1", null, 2026, "06/2026", "P", 1, "HORA EXTRA 60%", 6, 6, 120.00 })
            .ComBaseGestor(new[] { "SEÇÃO", "SUPERVISOR", "GERENCIA", "DIRETORIA" },
                new object?[] { "SEC D", "SUP D", "GER D", "DIR D" })
            .Gerar();

        var res = FolhaImportador.Importar(ms);

        Assert.Single(res.Dados.Lancamentos);
        Assert.Equal("SUP D", res.Dados.Lancamentos[0].Supervisor);
        Assert.Equal("GER D", res.Dados.Lancamentos[0].Gerencia);
        Assert.Equal("DIR D", res.Dados.Lancamentos[0].Diretoria);
    }

    [Fact]
    public void EventoDesconhecidoViraOutroComAviso()
    {
        using var ms = new XlsxBuilder().ComFolha(CabecalhoPadrao,
            new object?[] { 1, "FILIAL", "019090", "FABIANE", "ATIVO", "TEC", "SEC E", "SUP E", "GER E", "DIR E", "1", null, 2026, "08/2026", "P", 1, "ADICIONAL NOTURNO", 2, 8, 50.00 }
        ).Gerar();

        var res = FolhaImportador.Importar(ms);

        Assert.Equal("OUTRO", res.Dados.Lancamentos[0].Evento);
        Assert.Contains(res.Avisos, a => a.Contains("não reconhecido"));
    }

    [Fact]
    public void SemCompetenciaEOverrrideAborta()
    {
        string[] cab = { "CHAPA", "NOME", "DESC. EVENTO", "REF. EVENTO", "VALOR EVENTO TOTAL" };
        using var ms = new XlsxBuilder().ComFolha(cab,
            new object?[] { "1", "X", "HORA EXTRA 60%", 1, 10.0 }
        ).Gerar();

        var res = FolhaImportador.Importar(ms);

        Assert.True(res.Abortar);
        Assert.Contains(res.Erros, e => e.Contains("Competência"));
    }

    [Fact]
    public void AbaAusenteAborta()
    {
        using var ms = new XlsxBuilder().ComMapa().Gerar();
        var res = FolhaImportador.Importar(ms);
        Assert.True(res.Abortar);
    }

    [Theory]
    [InlineData("03/2026", true, 2026, 3)]
    [InlineData("13/2026", false, 0, 0)]
    [InlineData("abc", false, 0, 0)]
    public void TryParseCompetencia(string entrada, bool ok, int ano, int mes)
    {
        var r = FolhaImportador.TryParseCompetencia(entrada, out var a, out var m);
        Assert.Equal(ok, r);
        if (ok) { Assert.Equal(ano, a); Assert.Equal(mes, m); }
    }
}
