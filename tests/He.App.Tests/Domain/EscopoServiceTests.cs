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

    [Fact]
    public void SecoesDe_nome_vazio_retorna_vazio_mesmo_com_secao_sem_lider()
    {
        // Arrange: seção sem supervisor/gerência/diretoria normaliza para "" e casaria com pessoaNorm ""
        var secoes = new List<SecaoDados>
        {
            new() { Descricao = "SEM LIDER", Supervisor = "", Gerencia = "", Diretoria = "" },
        };

        // Act
        var set = EscopoService.SecoesDe(secoes, "");

        // Assert
        Assert.Empty(set);
    }

    [Fact]
    public void Calcular_nome_vazio_retorna_escopo_vazio()
    {
        // Arrange: seção sem líder, titular e acesso temporário com NormNome vazio
        var secoes = new List<SecaoDados>
        {
            new() { Descricao = "SEM LIDER", Supervisor = "", Gerencia = "", Diretoria = "" },
        };
        var fontes = new FontesEscopo(
            new List<SecaoBase>
            {
                new() { Codigo = "16.1", Descricao = "SEM LIDER", NormDescricao = Texto.Norm("SEM LIDER"), Nivel = "1" },
            },
            new List<Titular>
            {
                new() { Nome = "", NormNome = "", CodigoSecao = "16.1", DescricaoSecao = "SEM LIDER", Funcao = "X" },
            },
            new List<AcessoManual>
            {
                new() { Nome = "", NormNome = "", Secoes = "SEM LIDER", IncluiSubordinadas = true },
            });

        // Act
        var escopo = EscopoService.Calcular(secoes, "", fontes, new DateOnly(2026, 11, 10));

        // Assert
        Assert.False(escopo.TemAcesso);
        Assert.Null(escopo.Rotulo);
        Assert.False(escopo.Contem("SEM LIDER"));
    }
}
