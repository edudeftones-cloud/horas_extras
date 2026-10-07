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
    public XlsxBuilder ComFolha(string[] cabecalho, params object?[][] linhas)
    {
        var ws = _wb.AddWorksheet("Sheet");
        for (int c = 0; c < cabecalho.Length; c++) ws.Cell(1, c + 1).Value = cabecalho[c];
        int r = 2;
        foreach (var l in linhas)
        {
            for (int c = 0; c < l.Length; c++)
            {
                var v = l[c];
                if (v is null) continue;
                if (v is string s) ws.Cell(r, c + 1).Value = s;
                else if (v is double d) ws.Cell(r, c + 1).Value = d;
                else if (v is int i) ws.Cell(r, c + 1).Value = i;
                else if (v is decimal m) ws.Cell(r, c + 1).Value = (double)m;
            }
            r++;
        }
        return this;
    }

    public XlsxBuilder ComBaseGestor(string[] cabecalho, params object?[][] linhas)
    {
        var ws = _wb.AddWorksheet("BASE_GESTORES");
        for (int c = 0; c < cabecalho.Length; c++) ws.Cell(1, c + 1).Value = cabecalho[c];
        int r = 2;
        foreach (var l in linhas)
        {
            for (int c = 0; c < l.Length; c++)
            {
                var v = l[c];
                if (v is null) continue;
                if (v is string s) ws.Cell(r, c + 1).Value = s;
                else if (v is double d) ws.Cell(r, c + 1).Value = d;
                else if (v is int i) ws.Cell(r, c + 1).Value = i;
                else if (v is decimal m) ws.Cell(r, c + 1).Value = (double)m;
            }
            r++;
        }
        return this;
    }

    public XlsxBuilder ComDivergencias(string[] cabecalho, params object?[][] linhas)
    {
        var ws = _wb.AddWorksheet("GERAL");
        for (int c = 0; c < cabecalho.Length; c++) ws.Cell(1, c + 1).Value = cabecalho[c];
        int r = 2;
        foreach (var l in linhas)
        {
            for (int c = 0; c < l.Length; c++)
            {
                var v = l[c];
                if (v is null) continue;
                if (v is string s) ws.Cell(r, c + 1).Value = s;
                else if (v is double d) ws.Cell(r, c + 1).Value = d;
                else if (v is int i) ws.Cell(r, c + 1).Value = i;
                else if (v is decimal m) ws.Cell(r, c + 1).Value = (double)m;
            }
            r++;
        }
        return this;
    }

    public MemoryStream Gerar() { var ms = new MemoryStream(); _wb.SaveAs(ms); ms.Position = 0; return ms; }
}
