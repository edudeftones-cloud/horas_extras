using ClosedXML.Excel;

namespace He.App.Tests;

public sealed class XlsxBuilder
{
    private readonly XLWorkbook _wb = new();
    public XlsxBuilder ComMapa(params (string secao, string sup, string ger, string dir)[] linhas)
    {
        var ws = _wb.AddWorksheet("GESTORES POR SEÇÃO");
        string[] h = { "DESCRICAO SEÇÃO", "SUPERVISOR", "GERENCIA", "DIRETORIA", "Nº DE EXTRAS", "TIPO DE CORRESPONDÊNCIA" };
        for (int c = 0; c < h.Length; c++) ws.Cell(1, c + 1).Value = h[c];
        int r = 2;
        foreach (var (s, su, g, d) in linhas) { ws.Cell(r, 1).Value = s; ws.Cell(r, 2).Value = su; ws.Cell(r, 3).Value = g; ws.Cell(r, 4).Value = d; r++; }
        return this;
    }
    public XlsxBuilder ComExtras(params (string chapa, string nome, string funcao, string secao, string sup, string ger, string dir, string data, string extra)[] linhas)
    {
        var ws = _wb.AddWorksheet("EXTRAS");
        string[] h = { "CHAPA", "NOME", "FUNCAO", "DESCRICAO SEÇÃO", "SUPERVISOR", "GERENCIA", "DIRETORIA", "DATA", "EXTRAEXECUTADO" };
        for (int c = 0; c < h.Length; c++) ws.Cell(1, c + 1).Value = h[c];
        int r = 2;
        foreach (var l in linhas) { ws.Cell(r,1).Value=l.chapa; ws.Cell(r,2).Value=l.nome; ws.Cell(r,3).Value=l.funcao; ws.Cell(r,4).Value=l.secao; ws.Cell(r,5).Value=l.sup; ws.Cell(r,6).Value=l.ger; ws.Cell(r,7).Value=l.dir; ws.Cell(r,8).Value=l.data; ws.Cell(r,9).Value=l.extra; r++; }
        return this;
    }
    public MemoryStream Gerar() { var ms = new MemoryStream(); _wb.SaveAs(ms); ms.Position = 0; return ms; }
}
