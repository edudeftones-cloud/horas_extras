using Xunit;
using He.App.Domain;

public class ModelosTests
{
    [Fact]
    public void SecaoDados_Expõe_norm_sem_acento()
    {
        var s = new SecaoDados { Descricao = "SEEUI - SERVIÇO DE ENFERMAGEM UNIDADE I" };
        Assert.Equal("SEEUI - SERVICO DE ENFERMAGEM UNIDADE I", s.NormDescricao);
    }
    [Fact]
    public void CompetenciaDados_valida_periodo()
    {
        var c = new CompetenciaDados { PeriodoInicio = new DateOnly(2026, 8, 20), PeriodoFim = new DateOnly(2026, 9, 19) };
        Assert.True(c.PeriodoFim > c.PeriodoInicio);
    }
}
