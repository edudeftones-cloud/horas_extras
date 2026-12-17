using He.App.Domain;

namespace He.App.Tests.Domain;

public class DivergenciaImportadorTests
{
    [Fact]
    public void DetectaEImportaCabecalhosDoRelatorioGeralDeOutubro()
    {
        string[] cab = { "CHAPA", "NOME", "SECAO", "FUNCAO", "PERIODO", "DIA_SEMANA", "DATA", "HORARIO", "TURNO", "INTERVALO", "SUPERVISÃO", "GERÊNCIA", "BATIDA1", "BATIDA2", "BATIDA3", "BATIDA4", "BASE", "HTRAB", "EXTRAS ACIMA DE 2HRS", "INTERJONADA", "INTRAJORNADA", "7 DIAS TRAB SEM FOLGA", "BATIDAS INSERIDAS" };
        using var ms = new XlsxBuilder().ComDivergencias(cab,
            new object?[] { "000001", "PESSOA EXEMPLO", "SETOR EXEMPLO", "FUNCAO", "20/09/2026 à 19/10/2026", "Segunda", "19/10/2026", "07:00", "DIURNO", "01:00", "SUP", "GER", null, null, null, null, null, "08:00", "02:30", "09:00", "00:30", "SIM", 3 }).Gerar();

        Assert.Equal(TipoPlanilha.Divergencias, PlanilhaDetector.Detectar(ms));
        Assert.Contains(TipoPlanilha.Divergencias, PlanilhaDetector.DetectarTodos(ms));
        ms.Position = 0;
        var resultado = DivergenciaImportador.Importar(ms);
        Assert.False(resultado.Abortar);
        Assert.Empty(resultado.Erros);
        Assert.Equal(new DateOnly(2026, 9, 20), resultado.Dados.PeriodoInicio);
        Assert.Equal(new DateOnly(2026, 10, 19), resultado.Dados.PeriodoFim);
        var linha = Assert.Single(resultado.Dados.Lancamentos);
        Assert.Equal("02:30", linha.ExtraAcima2h);
        Assert.Equal("09:00", linha.Interjornada);
        Assert.Equal("00:30", linha.Intrajornada);
        Assert.Equal("SIM", linha.Dias7SemFolga);
        Assert.Equal(3, linha.BatidasIncluidas);
    }
    [Fact]
    public void ImportaSemColunaOpcionalDeNome()
    {
        string[] cab = { "CHAPA", "PERIODO", "DATA", "EXTRA EXECUTADAS ACIMA 2H", "INTRAJORNADA" };
        using var ms = new XlsxBuilder().ComDivergencias(cab,
            new object?[] { "001", "20/10/2026 à 19/11/2026", "08/11/2026", "02:30", null }).Gerar();
        var resultado = DivergenciaImportador.Importar(ms);
        Assert.False(resultado.Abortar);
        Assert.Equal("", Assert.Single(resultado.Dados.Lancamentos).Nome);
    }
    [Fact]
    public void ImportaFormatoDaExportacaoDeNovembro()
    {
        string[] cab = { "Chapa", "Nome", "Seção", "Função", "Horário", "Período", "Data", "Dia_Semana", "Batida1", "Batida2", "Batida3", "Batida4", "HTrab", "Extra Executadas Acima 2h", "Intrajornada", "Interjornada", "7 Dias Sem Folga", "Batidas Incluídas" };
        using var ms = new XlsxBuilder().ComDivergencias(cab,
            new object?[] { "001", "PESSOA", "SEC A", "FUNCAO", "07:00 - 19:00", "20/10/2026 à 19/11/2026", "08/11/2026", "Domingo", "06:55", "12:01", "13:00", "18:58", "11:04", null, "00:59", null, null, 2 }).Gerar();

        Assert.Contains(TipoPlanilha.Divergencias, PlanilhaDetector.DetectarTodos(ms));
        ms.Position = 0;
        var resultado = DivergenciaImportador.Importar(ms);
        Assert.False(resultado.Abortar);
        Assert.Empty(resultado.Erros);
        Assert.Equal(new DateOnly(2026, 10, 20), resultado.Dados.PeriodoInicio);
        Assert.Equal(new DateOnly(2026, 11, 19), resultado.Dados.PeriodoFim);
        var linha = Assert.Single(resultado.Dados.Lancamentos);
        Assert.Equal("00:59", linha.Intrajornada);
        Assert.Equal(2, linha.BatidasIncluidas);
    }
    private static string[] CabecalhoPadrao => new[]
    {
        "CHAPA", "NOME", "SECAO", "FUNCAO", "PERIODO", "HORÁRIO", "TURNO",
        "INTERVALO", "SUPERVISÃO", "GERÊNCIA", "DIA_SEMANA", "DATA",
        "BATIDA1", "BATIDA2", "BATIDA3", "BATIDA4", "HTRAB",
        "EXTRA EXECUTADAS (ACIMA DE 2HRS)", "INTRAJORNADA", "INTERJORNADA",
        "IGUAL OU SUPERIOR A 7 DIAS CONSECUTIVOS TRAB - SEM FOLGA", "BATIDAS INCLUIDAS",
    };

    [Fact]
    public void ImportaLancamentosComTodosOsTiposDeDivergencia()
    {
        using var ms = new XlsxBuilder().ComDivergencias(CabecalhoPadrao,
            new object?[] { "000001", "PESSOA EXEMPLO", "SETOR A", "FUNCAO EXEMPLO",
                "20/08/2026 à 19/09/2026", "19:00|23:00|01:00|07:00", "NOTURNO",
                "02:00", "SUPERVISOR EXEMPLO", "GERENTE EXEMPLO", "Quarta-Feira", "17/09/2026",
                "19:05", "23:02", null, null, "08:00",
                "09:39", "00:15", null, null, 2 }
        ).Gerar();

        var res = DivergenciaImportador.Importar(ms);

        Assert.False(res.Abortar);
        Assert.Empty(res.Erros);
        Assert.Equal("Setembro/2026", res.Dados.Nome);
        Assert.Equal(new DateOnly(2026, 8, 20), res.Dados.PeriodoInicio);
        Assert.Equal(new DateOnly(2026, 9, 19), res.Dados.PeriodoFim);
        Assert.Single(res.Dados.Lancamentos);

        var l = res.Dados.Lancamentos[0];
        Assert.Equal("000001", l.Chapa);
        Assert.Equal("PESSOA EXEMPLO", l.Nome);
        Assert.Equal("SETOR A", l.Secao);
        Assert.Equal("NOTURNO", l.Turno);
        Assert.Equal("09:39", l.ExtraAcima2h);
        Assert.Equal("00:15", l.Intrajornada);
        Assert.Null(l.Interjornada);
        Assert.Null(l.Dias7SemFolga);
        Assert.Equal(2, l.BatidasIncluidas);
    }

    [Fact]
    public void AbortaQuandoAbaGeralAusente()
    {
        using var ms = new XlsxBuilder().ComMapa(("SEC", "SUP", "GER", "DIR")).Gerar();

        var res = DivergenciaImportador.Importar(ms);

        Assert.True(res.Abortar);
        Assert.Contains(res.Erros, e => e.Contains("GERAL") || e.Contains("cabeçalho") || e.Contains("divergência"));
    }

    [Fact]
    public void AbortaQuandoPeriodoInvalido()
    {
        using var ms = new XlsxBuilder().ComDivergencias(CabecalhoPadrao,
            new object?[] { "001", "NOME", "SEC", "FUN",
                "FORMATO INVALIDO", "08:00|12:00", "DIURNO",
                "01:00", "SUP", "GER", "Segunda-Feira", "01/09/2026",
                null, null, null, null, "08:00",
                null, null, null, null, null }
        ).Gerar();

        var res = DivergenciaImportador.Importar(ms);

        Assert.True(res.Abortar);
        Assert.Contains(res.Erros, e => e.Contains("período") || e.Contains("Periodo") || e.Contains("Período"));
    }
}
