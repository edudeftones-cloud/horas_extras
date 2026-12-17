using He.App.Domain;

namespace He.App.Tests.Domain;

public class PlanilhaDetectorTests
{
    [Fact]
    public void DetectaEImportaExportacaoSimplesDeExtras()
    {
        string[] cab = { "Chapa", "Nome", "Função", "Seção", "Supervisor", "Gerência", "Diretoria", "Data", "Duração" };
        using var ms = new XlsxBuilder().ComFolha(cab,
            new object?[] { "001", "PESSOA", "FUNCAO", "SEC A", "SUP", "GER", "DIR", "02/12/2026", "09:41" }).Gerar();

        Assert.Equal(TipoPlanilha.Extras, PlanilhaDetector.Detectar(ms));
        Assert.Contains(TipoPlanilha.Extras, PlanilhaDetector.DetectarTodos(ms));
        ms.Position = 0;
        var resultado = PlanilhaImportador.Importar(ms, "Dezembro/2026", new DateOnly(2026, 11, 20), new DateOnly(2026, 12, 16));
        Assert.False(resultado.Abortar);
        Assert.Equal(581, Assert.Single(resultado.Dados.Lancamentos).Minutos);
        Assert.Equal("SUP", Assert.Single(resultado.Dados.Secoes).Supervisor);
    }
    [Fact]
    public void DetectaExtras()
    {
        using var ms = new XlsxBuilder()
            .ComMapa(("SEC A", "SUP", "GER", "DIR"))
            .ComExtras(("001", "NOME", "FUN", "SEC A", "SUP", "GER", "DIR", "01/09/2026", "2.30"))
            .Gerar();

        Assert.Equal(TipoPlanilha.Extras, PlanilhaDetector.Detectar(ms));
    }

    [Fact]
    public void DetectaFolha()
    {
        string[] cab = { "CHAPA", "NOME", "Desc. Evento", "Ref. Evento", "Valor Evento Total" };
        using var ms = new XlsxBuilder().ComFolha(cab,
            new object?[] { "001", "NOME", "HORA EXTRA 60%", 10, 200.0 }
        ).Gerar();

        Assert.Equal(TipoPlanilha.Folha, PlanilhaDetector.Detectar(ms));
    }

    [Fact]
    public void DetectaDivergencias()
    {
        string[] cab = { "CHAPA", "NOME", "SECAO", "DATA", "EXTRA EXECUTADAS (ACIMA DE 2HRS)", "INTRAJORNADA", "INTERJORNADA" };
        using var ms = new XlsxBuilder().ComDivergencias(cab,
            new object?[] { "001", "NOME", "SEC", "01/09/2026", "03:00", null, null }
        ).Gerar();

        Assert.Equal(TipoPlanilha.Divergencias, PlanilhaDetector.Detectar(ms));
    }

    [Fact]
    public void RetornaDesconhecidoParaArquivoGenerico()
    {
        using var ms = new XlsxBuilder().ComFolha(new[] { "COL1", "COL2" },
            new object?[] { "a", "b" }
        ).Gerar();

        Assert.Equal(TipoPlanilha.Desconhecido, PlanilhaDetector.Detectar(ms));
    }

    [Fact]
    public void DetectarTodos_retorna_todos_os_tipos_presentes()
    {
        var folhaCab = new[] { "CHAPA", "NOME", "DESC. EVENTO", "VALOR EVENTO TOTAL", "MESCOMP", "ANOCOMP" };
        var divCab = new[] { "CHAPA", "NOME", "DATA", "EXTRA EXECUTADAS ACIMA 2H", "INTRAJORNADA", "INTERJORNADA" };

        using var ms = new XlsxBuilder()
            .ComMapa(("SEC A", "SUP", "GER", "DIR"))
            .ComExtras(("001", "NOME", "FUN", "SEC A", "SUP", "GER", "DIR", "01/09/2026", "2:30"))
            .ComFolha(folhaCab, new object?[] { "001", "NOME", "HORA EXTRA 60%", 500.0, 9, 2026 })
            .ComDivergencias(divCab, new object?[] { "001", "NOME", "01/09/2026", "02:30", "", "" })
            .Gerar();

        var tipos = PlanilhaDetector.DetectarTodos(ms);

        Assert.Contains(TipoPlanilha.Extras, tipos);
        Assert.Contains(TipoPlanilha.Folha, tipos);
        Assert.Contains(TipoPlanilha.Divergencias, tipos);
        Assert.DoesNotContain(TipoPlanilha.Desconhecido, tipos);
    }

    [Fact]
    public void DetectarTodos_com_apenas_folha_retorna_so_folha()
    {
        var folhaCab = new[] { "CHAPA", "NOME", "DESC. EVENTO", "VALOR EVENTO TOTAL", "MESCOMP", "ANOCOMP" };
        using var ms = new XlsxBuilder()
            .ComFolha(folhaCab, new object?[] { "001", "NOME", "HORA EXTRA 60%", 500.0, 9, 2026 })
            .Gerar();

        var tipos = PlanilhaDetector.DetectarTodos(ms);

        Assert.Contains(TipoPlanilha.Folha, tipos);
        Assert.DoesNotContain(TipoPlanilha.Extras, tipos);
        Assert.DoesNotContain(TipoPlanilha.Divergencias, tipos);
    }
}
