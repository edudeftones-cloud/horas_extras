using He.App.Domain;

namespace He.App.Tests.Domain;

public class DivergenciaImportadorTests
{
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
            new object?[] { "024488", "ADANIRA FONSECA BRAGA", "SEAGC - SEÇÃO A", "ENFERMEIRO",
                "20/08/2026 à 19/09/2026", "19:00|23:00|01:00|07:00", "NOTURNO",
                "02:00", "ALEX SUPERVISOR", "ALLINE GERENTE", "Quarta-Feira", "17/09/2026",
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
        Assert.Equal("024488", l.Chapa);
        Assert.Equal("ADANIRA FONSECA BRAGA", l.Nome);
        Assert.Equal("SEAGC - SEÇÃO A", l.Secao);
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
