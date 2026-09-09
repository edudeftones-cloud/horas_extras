using System.Collections.Generic;
using System.Linq;
using He.App.Domain;
using Xunit;

public class EscopoServiceTests
{
    private static List<SecaoDados> Fix()
    {
        return new List<SecaoDados>
        {
            new() { Descricao="S1", Supervisor="A",   Gerencia="LOURDES SOANE GUIMARAES ALVES", Diretoria="LOURDES SOANE GUIMARAES ALVES" },
            new() { Descricao="S2", Supervisor="B",   Gerencia="LOURDES SOANE GUIMARAES ALVES", Diretoria="LOURDES SOANE GUIMARAES ALVES" },
            new() { Descricao="S3", Supervisor="B",   Gerencia="OUTRA GERENCIA",               Diretoria="JULIO CESAR DA COSTA MARQUES" },
            new() { Descricao="S4", Supervisor="JHENNYFFER BORITZA", Gerencia="JHENNYFFER BORITZA", Diretoria="JHENNYFFER BORITZA" },
        };
    }

    [Fact]
    public void Supervisor_ve_so_suas_secoes()
    {
        var set = EscopoService.SecoesDe(Fix(), Texto.Norm("B"));
        Assert.Equal(new[] { "S2", "S3" }.ToHashSet(), set);
    }
    [Fact]
    public void Gerente_acumulado_ve_uniao()
    {
        var set = EscopoService.SecoesDe(Fix(), Texto.Norm("LOURDES SOANE GUIMARAES ALVES"));
        Assert.Equal(new[] { "S1", "S2" }.ToHashSet(), set);
    }
    [Fact]
    public void Nome_em_3_niveis_mesma_secao_nao_duplica()
    {
        var set = EscopoService.SecoesDe(Fix(), Texto.Norm("JHENNYFFER BORITZA"));
        Assert.Single(set);
    }
    [Fact]
    public void Pessoa_sem_secao_retorna_vazio()
    {
        Assert.Empty(EscopoService.SecoesDe(Fix(), Texto.Norm("NINGUEM")));
    }
}
