using He.App.Domain;
using He.App.Tests;

public class PlanilhaImportadorTests
{
    private static MemoryStream FixtureValida()
    {
        return new XlsxBuilder()
            .ComMapa(("SEALM - SERVICO DE ALMOXARIFADO E MEDICAMENTOS", "ANDERSON DA SILVA FERNANDES", "JULIANE MACHADO KILIAN SANTOS", "LOURDES SOANE GUIMARAES ALVES"),
                     ("TOTAL", "", "", ""))
            .ComExtras(("021975", "ADAMOE SILVA DE JESUS", "MAQUEIRO", "SEALM - SERVICO DE ALMOXARIFADO E MEDICAMENTOS", "ANDERSON DA SILVA FERNANDES", "JULIANE MACHADO KILIAN SANTOS", "LOURDES SOANE GUIMARAES ALVES", "26/08/2026", "00:32"),
                       ("033310", "CARLOS A M SILVA", "TECNICO", "SEALM - SERVICO DE ALMOXARIFADO E MEDICAMENTOS", "ANDERSON DA SILVA FERNANDES", "JULIANE MACHADO KILIAN SANTOS", "LOURDES SOANE GUIMARAES ALVES", "20/08/2026", "02:05"))
            .Gerar();
    }

    [Fact]
    public void Importar_arquivo_valido_ignora_rodape_total()
    {
        var r = PlanilhaImportador.Importar(FixtureValida(), "Setembro/2026",
            new DateOnly(2026, 8, 20), new DateOnly(2026, 9, 19));
        Assert.False(r.Abortar);
        Assert.Empty(r.Erros);
        Assert.Single(r.Dados.Secoes);            // TOTAL descartado
        Assert.Equal(2, r.Dados.Lancamentos.Count);
        Assert.Equal("021975", r.Dados.Lancamentos[0].Chapa);   // zero à esquerda
        Assert.Equal(32, r.Dados.Lancamentos[0].Minutos);       // 00:32
    }

    [Fact]
    public void Importar_aba_ausente_aborta()
    {
        using var wb = new XlsxBuilder().ComMapa(("X", "A", "B", "C")).Gerar();
        var r = PlanilhaImportador.Importar(wb, "C", new DateOnly(2026, 8, 1), new DateOnly(2026, 8, 31));
        Assert.True(r.Abortar);
        Assert.Contains(r.Erros, e => e.Contains("EXTRAS"));
    }

    [Fact]
    public void Importar_aba_extras_com_nome_diferente_funciona()
    {
        var stream = new XlsxBuilder()
            .ComMapa(("SEALM - SERVICO", "ANDERSON", "JULIANE", "LOURDES"))
            .Gerar();

        using var wb = new ClosedXML.Excel.XLWorkbook(stream);
        var extraSheet = wb.Worksheets.Last();
        extraSheet.Name = "Sheet";

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        ms.Seek(0, System.IO.SeekOrigin.Begin);

        var r = PlanilhaImportador.Importar(ms, "Setembro/2026",
            new DateOnly(2026, 8, 1), new DateOnly(2026, 8, 31));
        Assert.False(r.Abortar);
        Assert.Empty(r.Erros);
    }

    [Fact]
    public void Importar_aba_mapa_com_nome_tipo_totvs_funciona()
    {
        var stream = new XlsxBuilder()
            .ComMapa(("SEALM - SERVICO", "ANDERSON", "JULIANE", "LOURDES"),
                     ("TOTAL", "", "", ""))
            .ComExtras(("021975", "ADAMOE SILVA", "MAQUEIRO", "SEALM - SERVICO",
                       "ANDERSON", "JULIANE", "LOURDES", "26/08/2026", "00:32"))
            .Gerar();

        using var wb = new ClosedXML.Excel.XLWorkbook(stream);
        var mapaSheet = wb.Worksheets.First();
        mapaSheet.Name = "BASE_GESTOR";

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        ms.Seek(0, System.IO.SeekOrigin.Begin);

        var r = PlanilhaImportador.Importar(ms, "Setembro/2026",
            new DateOnly(2026, 8, 1), new DateOnly(2026, 8, 31));
        Assert.False(r.Abortar);
        Assert.Empty(r.Erros);
    }
}
