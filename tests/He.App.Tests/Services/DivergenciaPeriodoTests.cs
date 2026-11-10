using He.App.Domain;
using He.App.Services;

namespace He.App.Tests.Services;

public class DivergenciaPeriodoTests
{
    private static readonly DateOnly InicioCompetencia = new(2026, 8, 20);
    private static readonly DateOnly FimCompetencia = new(2026, 9, 19);

    // Período fechado nos dois lados: encostar no dia de borda conta como sobreposição.
    [Fact]
    public void Divergencia_que_termina_no_dia_em_que_a_competencia_comeca_e_aceita()
    {
        var dados = DadosDePeriodo(new DateOnly(2026, 7, 1), InicioCompetencia);

        Assert.Null(DivergenciaImportacaoService.ErroDePeriodo(dados, InicioCompetencia, FimCompetencia));
    }

    [Fact]
    public void Divergencia_que_comeca_no_dia_em_que_a_competencia_termina_e_aceita()
    {
        var dados = DadosDePeriodo(FimCompetencia, new DateOnly(2026, 10, 31));

        Assert.Null(DivergenciaImportacaoService.ErroDePeriodo(dados, InicioCompetencia, FimCompetencia));
    }

    [Fact]
    public void Divergencia_que_termina_um_dia_antes_da_competencia_e_recusada()
    {
        var dados = DadosDePeriodo(new DateOnly(2026, 7, 1), InicioCompetencia.AddDays(-1));

        Assert.NotNull(DivergenciaImportacaoService.ErroDePeriodo(dados, InicioCompetencia, FimCompetencia));
    }

    [Fact]
    public void Divergencia_que_comeca_um_dia_depois_da_competencia_e_recusada()
    {
        var dados = DadosDePeriodo(FimCompetencia.AddDays(1), new DateOnly(2026, 10, 31));

        Assert.NotNull(DivergenciaImportacaoService.ErroDePeriodo(dados, InicioCompetencia, FimCompetencia));
    }

    private static DivergenciaDados DadosDePeriodo(DateOnly inicio, DateOnly fim)
        => new() { PeriodoInicio = inicio, PeriodoFim = fim };
}
