using System.Globalization;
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

    [Fact]
    public void Folha_valor_texto_ilegivel_vira_erro_de_linha()
    {
        using var ms = new XlsxBuilder().ComFolha(CabecalhoPadrao,
            new object?[] { 1, "FILIAL", "019100", "ILSE", "ATIVO", "TEC", "SEC F", "SUP F", "GER F", "DIR F", "1", null, 2026, "09/2026", "P", 1, "HORA EXTRA 60%", 2, 9, "abc" },
            new object?[] { 1, "FILIAL", "019101", "LUCIA", "ATIVO", "TEC", "SEC F", "SUP F", "GER F", "DIR F", "2", null, 2026, "09/2026", "P", 1, "HORA EXTRA 60%", 2, 9, 80.00 }
        ).Gerar();

        var res = FolhaImportador.Importar(ms);

        Assert.Single(res.Dados.Lancamentos);
        Assert.Equal("019101", res.Dados.Lancamentos[0].Chapa);
        Assert.Contains(res.Erros, e => e.StartsWith("Linha 2:") && e.Contains("abc"));
    }

    [Fact]
    public void Folha_aceita_formatos_reais()
    {
        using var ms = new XlsxBuilder().ComFolha(CabecalhoPadrao,
            new object?[] { 1, "FILIAL", "019102", "MARA", "ATIVO", "TEC", "SEC G", "SUP G", "GER G", "DIR G", "1", null, 2026, "10/2026", "P", 1, "HORA EXTRA 60%", 1, 10, "-" },
            new object?[] { 1, "FILIAL", "019103", "NOEMI", "ATIVO", "TEC", "SEC G", "SUP G", "GER G", "DIR G", "2", null, 2026, "10/2026", "P", 1, "HORA EXTRA 60%", 1, 10, "R$ 1.234,56" },
            new object?[] { 1, "FILIAL", "019104", "RITA", "ATIVO", "TEC", "SEC G", "SUP G", "GER G", "DIR G", "3", null, 2026, "10/2026", "P", 1, "HORA EXTRA 60%", 1, 10, 12.5 },
            new object?[] { 1, "FILIAL", "019105", "OLGA", "ATIVO", "TEC", "SEC G", "SUP G", "GER G", "DIR G", "4", null, 2026, "10/2026", "P", 1, "HORA EXTRA 60%", 1, 10, null }
        ).Gerar();

        var res = FolhaImportador.Importar(ms);

        Assert.Empty(res.Erros);
        Assert.Equal(new[] { 0m, 1234.56m, 12.5m, 0m }, res.Dados.Lancamentos.Select(l => l.Valor).ToArray());
    }

    [Theory]
    [InlineData("1234", "1234")]
    [InlineData("1234,5", "1234.5")]
    [InlineData("1.234,56", "1234.56")]
    [InlineData("R$1.234,56", "1234.56")]
    [InlineData("R$ 1.234,56 ", "1234.56")]
    [InlineData("--", "0")]
    public void Folha_valor_texto_em_formato_aceito_e_lido(string texto, string esperado)
    {
        using var ms = new XlsxBuilder().ComFolha(CabecalhoPadrao,
            new object?[] { 1, "FILIAL", "019106", "IRIS", "ATIVO", "TEC", "SEC H", "SUP H", "GER H", "DIR H", "1", null, 2026, "11/2026", "P", 1, "HORA EXTRA 60%", 1, 11, texto }
        ).Gerar();

        var res = FolhaImportador.Importar(ms);

        Assert.Empty(res.Erros);
        Assert.Equal(decimal.Parse(esperado, CultureInfo.InvariantCulture), res.Dados.Lancamentos[0].Valor);
    }

    [Fact]
    public void Folha_duracao_em_horas_vira_horas_decimais()
    {
        using var ms = FolhaComCelula(17, TimeSpan.FromMinutes(150));

        var res = FolhaImportador.Importar(ms);

        Assert.Empty(res.Erros);
        Assert.Equal(2.5m, res.Dados.Lancamentos[0].Horas);
    }

    [Fact]
    public void Folha_duracao_em_texto_hh_mm_nas_horas_vira_horas_decimais()
    {
        using var ms = FolhaComCelula(17, "02:30");

        var res = FolhaImportador.Importar(ms);

        Assert.Empty(res.Erros);
        Assert.Equal(2.5m, res.Dados.Lancamentos[0].Horas);
    }

    [Theory]
    [InlineData("02:75")]
    [InlineData("2:30:00")]
    public void Folha_texto_hh_mm_invalido_nas_horas_vira_erro_de_linha(string texto)
    {
        using var ms = FolhaComCelula(17, texto);

        var res = FolhaImportador.Importar(ms);

        Assert.Empty(res.Dados.Lancamentos);
        Assert.Contains(res.Erros, e => e.StartsWith("Linha 2:") && e.Contains("ilegível"));
    }

    [Fact]
    public void Folha_texto_hh_mm_no_valor_vira_erro_de_linha()
    {
        using var ms = FolhaComCelula(19, "02:30");

        var res = FolhaImportador.Importar(ms);

        Assert.Empty(res.Dados.Lancamentos);
        Assert.Contains(res.Erros, e => e.StartsWith("Linha 2:") && e.Contains("ilegível"));
    }

    [Fact]
    public void Folha_data_no_valor_vira_erro_de_linha()
    {
        using var ms = FolhaComCelula(19, new DateTime(2026, 3, 10));

        var res = FolhaImportador.Importar(ms);

        Assert.Empty(res.Dados.Lancamentos);
        Assert.Contains(res.Erros, e => e.StartsWith("Linha 2:") && e.Contains("ilegível"));
    }

    [Fact]
    public void Folha_duracao_no_valor_vira_erro_de_linha()
    {
        using var ms = FolhaComCelula(19, TimeSpan.FromMinutes(150));

        var res = FolhaImportador.Importar(ms);

        Assert.Empty(res.Dados.Lancamentos);
        Assert.Contains(res.Erros, e => e.StartsWith("Linha 2:") && e.Contains("ilegível"));
    }

    // Linha válida com uma única célula tipada (data/duração) na coluna indicada.
    private static MemoryStream FolhaComCelula(int indiceColuna, object valor)
    {
        var linha = new object?[] { 1, "FILIAL", "019110", "MARTA", "ATIVO", "TEC", "SEC I", "SUP I", "GER I", "DIR I", "1", null, 2026, "12/2026", "P", 1, "HORA EXTRA 60%", 2.0, 12, 80.00 };
        linha[indiceColuna] = valor;

        using var wb = new ClosedXML.Excel.XLWorkbook();
        var ws = wb.AddWorksheet("Sheet");
        for (var c = 0; c < CabecalhoPadrao.Length; c++) ws.Cell(1, c + 1).Value = CabecalhoPadrao[c];
        for (var c = 0; c < linha.Length; c++)
        {
            switch (linha[c])
            {
                case string s: ws.Cell(2, c + 1).Value = s; break;
                case TimeSpan ts: ws.Cell(2, c + 1).Value = ts; break;
                case DateTime dt: ws.Cell(2, c + 1).Value = dt; break;
                case double d: ws.Cell(2, c + 1).Value = d; break;
                case int i: ws.Cell(2, c + 1).Value = i; break;
            }
        }
        var ms = new MemoryStream();
        wb.SaveAs(ms);
        ms.Position = 0;
        return ms;
    }
}
