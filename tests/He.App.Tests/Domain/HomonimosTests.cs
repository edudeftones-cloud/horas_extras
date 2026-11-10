using System.IO;
using ClosedXML.Excel;
using He.App.Domain;
using Xunit;

public class HomonimosTests
{
    private static Titular T(string nome, string chapa) => new() { Nome = nome, NormNome = nome, Chapa = chapa };

    [Fact]
    public void Agrupar_dois_titulares_mesmo_nome_chapas_diferentes_vira_um_grupo()
    {
        var grupos = Homonimos.Agrupar(new[] { T("ANDERSON X", "000182"), T("ANDERSON X", "000178") });

        var grupo = Assert.Single(grupos);
        Assert.Equal("ANDERSON X", grupo.Key);
        Assert.Equal(2, grupo.Value.Count);
    }

    [Fact]
    public void Agrupar_mesma_chapa_com_e_sem_zero_nao_e_homonimo()
        => Assert.Empty(Homonimos.Agrupar(new[] { T("ANDERSON X", "021975"), T("ANDERSON X", "21975") }));

    [Fact]
    public void Importar_base_com_homonimo_avisa_e_nao_aborta()
    {
        var r = BaseGestorImportador.Importar(new MemoryStream(BaseComTitulares(
            ("000182", "ANDERSON X"), ("000178", "ANDERSON X"), ("000001", "OUTRA PESSOA"))));

        Assert.False(r.Abortar);
        Assert.Contains(r.Avisos, a => a.Contains("ANDERSON X") && a.Contains("2 matrículas"));
        Assert.DoesNotContain(r.Avisos, a => a.Contains("OUTRA PESSOA"));
        Assert.All(r.Dados.Titulares, t => Assert.False(t.Excluido));
    }

    [Fact]
    public void Aviso_de_homonimo_mostra_so_os_dois_ultimos_digitos_da_chapa()
    {
        var r = BaseGestorImportador.Importar(new MemoryStream(BaseComTitulares(
            ("000182", "ANDERSON X"), ("000178", "ANDERSON X"))));

        var aviso = Assert.Single(r.Avisos, a => a.Contains("ANDERSON X"));
        Assert.Contains("(finais 82, 78)", aviso);
        Assert.DoesNotContain("000182", aviso);
        Assert.DoesNotContain("000178", aviso);
    }

    private static byte[] BaseComTitulares(params (string chapa, string nome)[] titulares)
    {
        var wb = new XLWorkbook();
        var b = wb.AddWorksheet("BASE SEÇÃO");
        b.Cell(1, 1).Value = "Seção"; b.Cell(1, 2).Value = "Descrição Seção"; b.Cell(1, 3).Value = "NÍVEL";
        b.Cell(2, 1).Value = "16.0.3.03.00.01.03"; b.Cell(2, 2).Value = "SEHIG - SERVICO DE HIGIENIZACAO - CHS"; b.Cell(2, 3).Value = "SERVIÇO";
        var t = wb.AddWorksheet("TITULARES_CONFIANÇA");
        string[] h = { "Chapa", "Nome", "Seção", "Descrição Seção", "Função de Confiança", "Situação" };
        for (var i = 0; i < h.Length; i++) t.Cell(1, i + 1).Value = h[i];
        for (var r = 0; r < titulares.Length; r++)
        {
            t.Cell(r + 2, 1).Value = titulares[r].chapa;
            t.Cell(r + 2, 2).Value = titulares[r].nome;
            t.Cell(r + 2, 3).Value = "16.0.3.03.00.01.03";
            t.Cell(r + 2, 4).Value = "SEHIG - SERVICO DE HIGIENIZACAO - CHS";
            t.Cell(r + 2, 5).Value = "ENCARREGADO (A) DE HIGIENIZACAO";
            t.Cell(r + 2, 6).Value = "Ativo";
        }
        var ms = new MemoryStream(); wb.SaveAs(ms); return ms.ToArray();
    }
}
