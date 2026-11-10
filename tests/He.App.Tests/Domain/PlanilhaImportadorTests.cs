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

    private const string Sealm = "SEALM - SERVICO DE ALMOXARIFADO E MEDICAMENTOS";
    private static readonly (string, string, string, string) MapaSealm =
        (Sealm, "ANDERSON DA SILVA FERNANDES", "JULIANE MACHADO KILIAN SANTOS", "LOURDES SOANE GUIMARAES ALVES");

    private static (string, string, string, string, string, string, string, string, string) Linha(
        string chapa, string data, string horas) =>
        (chapa, "ADAMOE SILVA DE JESUS", "MAQUEIRO", Sealm, "ANDERSON DA SILVA FERNANDES",
         "JULIANE MACHADO KILIAN SANTOS", "LOURDES SOANE GUIMARAES ALVES", data, horas);

    // Sigla que casa com duas seções do mapa ("UTI - ADULTO" e "UTI - NEONATAL") é ambígua:
    // não pode escolher uma por ordem de leitura. A linha vai pra seção nova, com aviso.
    [Fact]
    public void Sigla_que_casa_com_duas_secoes_nao_casa()
    {
        var xlsx = new XlsxBuilder()
            .ComMapa(("UTI - ADULTO", "SUP A", "GER A", "DIR A"),
                     ("UTI - NEONATAL", "SUP B", "GER B", "DIR B"))
            .ComExtras(("000001", "JOAO", "F", "UTI", "SUP C", "GER C", "DIR C", "20/08/2026", "1:00"))
            .Gerar();

        var r = PlanilhaImportador.Importar(xlsx, "Setembro/2026",
            new DateOnly(2026, 8, 20), new DateOnly(2026, 9, 19));

        Assert.Single(r.Dados.Lancamentos);
        Assert.Equal("UTI", r.Dados.Lancamentos[0].Secao);
        Assert.Contains(r.Avisos, a => a.Contains("ambígua"));
    }

    // Linha copiada duas vezes pelo RH: antes as horas entravam em dobro no painel.
    [Fact]
    public void Linha_identica_repetida_entra_uma_vez_com_aviso()
    {
        using var xlsx = new XlsxBuilder().ComMapa(MapaSealm)
            .ComExtras(Linha("021975", "26/08/2026", "01:30"), Linha("021975", "26/08/2026", "01:30"))
            .Gerar();

        var r = PlanilhaImportador.Importar(xlsx, "Setembro/2026", new DateOnly(2026, 8, 20), new DateOnly(2026, 9, 19));

        Assert.False(r.Abortar);
        Assert.Single(r.Dados.Lancamentos);
        Assert.Equal(90, r.Dados.Lancamentos.Sum(l => l.Minutos));
        Assert.Contains(r.Avisos, a => a.Contains("021975") && a.Contains("repetida"));
        Assert.DoesNotContain(r.Erros, e => e.Contains("mais de um lançamento"));
    }

    // Mesma chapa no mesmo dia com valores diferentes: não há como saber qual vale.
    // Bloqueia em vez de somar (dobrar) ou escolher uma das linhas por conta própria.
    [Fact]
    public void Mesma_chapa_no_mesmo_dia_com_valores_diferentes_bloqueia_a_importacao()
    {
        using var xlsx = new XlsxBuilder().ComMapa(MapaSealm)
            .ComExtras(Linha("021975", "26/08/2026", "01:30"), Linha("021975", "26/08/2026", "02:00"))
            .Gerar();

        var r = PlanilhaImportador.Importar(xlsx, "Setembro/2026", new DateOnly(2026, 8, 20), new DateOnly(2026, 9, 19));

        Assert.True(r.Abortar);
        Assert.NotNull(r.MotivoBloqueio);
        Assert.Contains("021975", r.MotivoBloqueio);
        Assert.Contains(r.Erros, e => e.Contains("021975") && e.Contains("26/08/2026"));
    }

    // Chapa como texto ("021975") e como número (21975) é a mesma pessoa: não pode escapar da dedupe.
    [Fact]
    public void Chapa_com_e_sem_zero_a_esquerda_e_tratada_como_a_mesma()
    {
        using var xlsx = new XlsxBuilder().ComMapa(MapaSealm)
            .ComExtras(Linha("021975", "26/08/2026", "01:30"), Linha("21975", "26/08/2026", "02:00"))
            .Gerar();

        var r = PlanilhaImportador.Importar(xlsx, "Setembro/2026", new DateOnly(2026, 8, 20), new DateOnly(2026, 9, 19));

        Assert.True(r.Abortar);
        Assert.NotNull(r.MotivoBloqueio);
    }

    [Fact]
    public void Mesma_chapa_em_dias_diferentes_continua_valida()
    {
        using var xlsx = new XlsxBuilder().ComMapa(MapaSealm)
            .ComExtras(Linha("021975", "26/08/2026", "01:30"), Linha("021975", "27/08/2026", "01:30"))
            .Gerar();

        var r = PlanilhaImportador.Importar(xlsx, "Setembro/2026", new DateOnly(2026, 8, 20), new DateOnly(2026, 9, 19));

        Assert.False(r.Abortar);
        Assert.Equal(2, r.Dados.Lancamentos.Count);
        Assert.Empty(r.Erros);
    }

    [Fact]
    public void Importar_aba_ausente_aborta()
    {
        using var wb = new XlsxBuilder().ComMapa(("X", "A", "B", "C")).Gerar();
        var r = PlanilhaImportador.Importar(wb, "C", new DateOnly(2026, 8, 1), new DateOnly(2026, 8, 31));
        Assert.True(r.Abortar);
        Assert.Contains(r.Erros, e => e.Contains("EXTRAS"));
    }

    // "2,5" lido como pt-BR daria 2h50 (silenciosamente errado). Decimal em texto não é duração.
    [Theory]
    [InlineData("2,5")]
    [InlineData("1.5")]
    public void Extras_duracao_decimal_em_texto_e_erro(string horas)
    {
        using var xlsx = new XlsxBuilder().ComMapa(MapaSealm)
            .ComExtras(Linha("021975", "26/08/2026", horas))
            .Gerar();

        var r = PlanilhaImportador.Importar(xlsx, "Setembro/2026", new DateOnly(2026, 8, 20), new DateOnly(2026, 9, 19));

        Assert.Empty(r.Dados.Lancamentos);
        Assert.Contains(r.Erros, e => e.Contains("use hh:mm") && e.Contains(horas));
    }
}
