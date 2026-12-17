using ClosedXML.Excel;

namespace He.App.Domain;

public enum TipoPlanilha { Extras, Folha, Divergencias, Desconhecido }

public static class PlanilhaDetector
{
    public static TipoPlanilha Detectar(Stream xlsx)
    {
        xlsx.Position = 0;
        using var wb = new XLWorkbook(xlsx);

        if ((wb.TryGetWorksheet("GESTORES POR SEÇÃO", out _) && wb.TryGetWorksheet("EXTRAS", out _)) ||
            wb.Worksheets.Any(PlanilhaImportador.TemCabecalhoExtrasSimples))
            return TipoPlanilha.Extras;

        bool temDescEvento = false, temValorEvento = false;
        bool temExtra = false, temIntra = false, temInter = false;

        foreach (var ws in wb.Worksheets)
        {
            foreach (var r in ws.RowsUsed().Take(5))
            {
                foreach (var c in r.CellsUsed())
                {
                    var n = Texto.Norm(c.GetFormattedString());
                    if (n.StartsWith("DESC") && n.Contains("EVENTO")) temDescEvento = true;
                    if (n.Contains("VALOR") && n.Contains("EVENTO")) temValorEvento = true;
                    if (DivergenciaImportador.EhColunaExtra(n)) temExtra = true;
                    if (n == "INTRAJORNADA") temIntra = true;
                    if (DivergenciaImportador.EhColunaInterjornada(n)) temInter = true;
                }
            }
        }

        if (temExtra && temIntra && temInter) return TipoPlanilha.Divergencias;
        if (temDescEvento && temValorEvento) return TipoPlanilha.Folha;
        if (temExtra && (temIntra || temInter)) return TipoPlanilha.Divergencias;

        return TipoPlanilha.Desconhecido;
    }

    public static HashSet<TipoPlanilha> DetectarTodos(Stream xlsx)
    {
        var tipos = new HashSet<TipoPlanilha>();
        xlsx.Position = 0;
        using var wb = new XLWorkbook(xlsx);

        if ((wb.TryGetWorksheet("GESTORES POR SEÇÃO", out _) && wb.TryGetWorksheet("EXTRAS", out _)) ||
            wb.Worksheets.Any(PlanilhaImportador.TemCabecalhoExtrasSimples))
            tipos.Add(TipoPlanilha.Extras);

        bool temDescEvento = false, temValorEvento = false;
        bool temExtra = false, temIntra = false, temInter = false;

        foreach (var ws in wb.Worksheets)
        {
            foreach (var r in ws.RowsUsed().Take(5))
            {
                foreach (var c in r.CellsUsed())
                {
                    var n = Texto.Norm(c.GetFormattedString());
                    if (n.StartsWith("DESC") && n.Contains("EVENTO")) temDescEvento = true;
                    if (n.Contains("VALOR") && n.Contains("EVENTO")) temValorEvento = true;
                    if (DivergenciaImportador.EhColunaExtra(n)) temExtra = true;
                    if (n == "INTRAJORNADA") temIntra = true;
                    if (DivergenciaImportador.EhColunaInterjornada(n)) temInter = true;
                }
            }
        }

        if (temExtra && (temIntra || temInter)) tipos.Add(TipoPlanilha.Divergencias);
        if (temDescEvento && temValorEvento) tipos.Add(TipoPlanilha.Folha);

        return tipos;
    }
}
