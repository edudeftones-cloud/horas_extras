using System.Globalization;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using Microsoft.Extensions.Logging;

namespace He.App.Domain;

public static class DivergenciaImportador
{
    internal static bool EhColunaExtra(string nome) =>
        nome.Contains("EXTRA EXECUTADAS") || nome.Contains("EXTRAS ACIMA DE 2H");

    internal static bool EhColunaInterjornada(string nome) =>
        nome is "INTERJORNADA" or "INTERJONADA";

    private static bool EhColunaBatidas(string nome) =>
        nome.Contains("BATIDAS INCLUIDAS") || nome.Contains("BATIDAS INSERIDAS");

    private sealed class MapaColunas
    {
        public int LinhaCabecalho;
        public int Chapa = -1, Nome = -1, Secao = -1, Funcao = -1, Periodo = -1;
        public int Horario = -1, Turno = -1, Intervalo = -1;
        public int Supervisao = -1, Gerencia = -1;
        public int DiaSemana = -1, Data = -1;
        public int Batida1 = -1, Batida2 = -1, Batida3 = -1, Batida4 = -1;
        public int HTrab = -1;
        public int Extra2h = -1, Intra = -1, Inter = -1, Dias7 = -1, Batidas = -1;
    }

    private static readonly string[] FormatosData =
    {
        "dd/MM/yyyy", "d/M/yyyy", "dd/MM/yyyy HH:mm", "dd/MM/yyyy HH:mm:ss",
    };

    private static readonly string[] MesesPtBr =
    {
        "Janeiro", "Fevereiro", "Março", "Abril", "Maio", "Junho",
        "Julho", "Agosto", "Setembro", "Outubro", "Novembro", "Dezembro",
    };

    public static DivergenciaImportResult Importar(Stream xlsx, ILogger? logger = null)
    {
        var res = new DivergenciaImportResult();
        using var wb = new XLWorkbook(xlsx);

        var (ws, mapa) = LocalizarAba(wb, logger);
        if (ws == null || mapa == null)
        {
            res.Erros.Add("Aba com cabeçalhos de divergência não encontrada (GERAL com CHAPA + EXTRA EXECUTADAS + INTRAJORNADA).");
            res.Abortar = true;
            return res;
        }

        string? periodoRaw = null;
        foreach (var linha in ws.RowsUsed().Skip(mapa.LinhaCabecalho))
        {
            if (mapa.Periodo > 0 && periodoRaw == null)
            {
                var p = TextoDe(linha.Cell(mapa.Periodo), logger);
                if (p.Length > 0) periodoRaw = p;
            }

            var chapa = TextoDe(linha.Cell(mapa.Chapa), logger);
            var nome = mapa.Nome > 0 ? TextoDe(linha.Cell(mapa.Nome), logger) : "";
            var secao = mapa.Secao > 0 ? TextoDe(linha.Cell(mapa.Secao), logger) : "";
            if (chapa == "" && nome == "" && secao == "") continue;
            if (Texto.Norm(chapa) == "TOTAL" || Texto.Norm(nome) == "TOTAL") continue;

            if (!LerData(linha.Cell(mapa.Data), logger, out var data))
            {
                res.Erros.Add($"Linha {linha.RowNumber()}: data inválida.");
                continue;
            }

            var extra2h = mapa.Extra2h > 0 ? NullSeVazio(TextoDe(linha.Cell(mapa.Extra2h), logger)) : null;
            var intra = mapa.Intra > 0 ? NullSeVazio(TextoDe(linha.Cell(mapa.Intra), logger)) : null;
            var inter = mapa.Inter > 0 ? NullSeVazio(TextoDe(linha.Cell(mapa.Inter), logger)) : null;
            var dias7 = mapa.Dias7 > 0 ? NullSeVazio(TextoDe(linha.Cell(mapa.Dias7), logger)) : null;
            int? batidas = mapa.Batidas > 0 ? IntOuNull(linha.Cell(mapa.Batidas), logger) : null;

            res.Dados.Lancamentos.Add(new DivergenciaLancamentoDados
            {
                Chapa = chapa,
                Nome = nome,
                Secao = secao,
                Funcao = mapa.Funcao > 0 ? TextoDe(linha.Cell(mapa.Funcao), logger) : "",
                Horario = mapa.Horario > 0 ? TextoDe(linha.Cell(mapa.Horario), logger) : "",
                Turno = mapa.Turno > 0 ? TextoDe(linha.Cell(mapa.Turno), logger) : "",
                Intervalo = mapa.Intervalo > 0 ? TextoDe(linha.Cell(mapa.Intervalo), logger) : "",
                Supervisao = mapa.Supervisao > 0 ? TextoDe(linha.Cell(mapa.Supervisao), logger) : "",
                Gerencia = mapa.Gerencia > 0 ? TextoDe(linha.Cell(mapa.Gerencia), logger) : "",
                DiaSemana = mapa.DiaSemana > 0 ? TextoDe(linha.Cell(mapa.DiaSemana), logger) : "",
                Data = data,
                Batida1 = mapa.Batida1 > 0 ? NullSeVazio(TextoDe(linha.Cell(mapa.Batida1), logger)) : null,
                Batida2 = mapa.Batida2 > 0 ? NullSeVazio(TextoDe(linha.Cell(mapa.Batida2), logger)) : null,
                Batida3 = mapa.Batida3 > 0 ? NullSeVazio(TextoDe(linha.Cell(mapa.Batida3), logger)) : null,
                Batida4 = mapa.Batida4 > 0 ? NullSeVazio(TextoDe(linha.Cell(mapa.Batida4), logger)) : null,
                HTrab = mapa.HTrab > 0 ? NullSeVazio(TextoDe(linha.Cell(mapa.HTrab), logger)) : null,
                ExtraAcima2h = extra2h,
                Intrajornada = intra,
                Interjornada = inter,
                Dias7SemFolga = dias7,
                BatidasIncluidas = batidas,
            });
        }

        if (!ParsePeriodo(periodoRaw, out var inicio, out var fim, out var nomeMes))
        {
            res.Erros.Add($"Período não determinado (coluna PERIODO ausente ou formato inesperado: '{periodoRaw ?? ""}').");
            res.Abortar = true;
            return res;
        }
        res.Dados.Nome = nomeMes;
        res.Dados.PeriodoInicio = inicio;
        res.Dados.PeriodoFim = fim;

        if (res.Dados.Lancamentos.Count == 0)
            res.Erros.Add("Nenhum lançamento válido encontrado na planilha de divergências.");

        return res;
    }

    private static (IXLWorksheet? ws, MapaColunas? mapa) LocalizarAba(XLWorkbook wb, ILogger? logger = null)
    {
        foreach (var ws in wb.Worksheets)
        {
            var n = Texto.Norm(ws.Name);
            if (n != "GERAL" && !n.Contains("GERAL")) continue;
            var mapa = MapearCabecalho(ws, logger);
            if (mapa != null) return (ws, mapa);
        }
        foreach (var ws in wb.Worksheets)
        {
            var mapa = MapearCabecalho(ws, logger);
            if (mapa != null) return (ws, mapa);
        }
        return (null, null);
    }

    private static MapaColunas? MapearCabecalho(IXLWorksheet ws, ILogger? logger = null)
    {
        foreach (var r in ws.RowsUsed().Take(5))
        {
            var m = new MapaColunas { LinhaCabecalho = r.RowNumber() };
            foreach (var c in r.CellsUsed())
            {
                var n = Texto.Norm(TextoDe(c, logger));
                if (n == "") continue;
                if (m.Chapa < 0 && n == "CHAPA") m.Chapa = c.Address.ColumnNumber;
                else if (m.Nome < 0 && n == "NOME") m.Nome = c.Address.ColumnNumber;
                else if (m.Secao < 0 && n.StartsWith("SECAO")) m.Secao = c.Address.ColumnNumber;
                else if (m.Funcao < 0 && n.StartsWith("FUNCAO")) m.Funcao = c.Address.ColumnNumber;
                else if (m.Periodo < 0 && n == "PERIODO") m.Periodo = c.Address.ColumnNumber;
                else if (m.Horario < 0 && n.StartsWith("HORARIO")) m.Horario = c.Address.ColumnNumber;
                else if (m.Turno < 0 && n == "TURNO") m.Turno = c.Address.ColumnNumber;
                else if (m.Intervalo < 0 && n == "INTERVALO") m.Intervalo = c.Address.ColumnNumber;
                else if (m.Supervisao < 0 && n.Contains("SUPERVISAO")) m.Supervisao = c.Address.ColumnNumber;
                else if (m.Gerencia < 0 && n.Contains("GERENCIA")) m.Gerencia = c.Address.ColumnNumber;
                else if (m.DiaSemana < 0 && n.Contains("DIA_SEMANA")) m.DiaSemana = c.Address.ColumnNumber;
                else if (m.Data < 0 && n == "DATA") m.Data = c.Address.ColumnNumber;
                else if (m.Batida1 < 0 && n == "BATIDA1") m.Batida1 = c.Address.ColumnNumber;
                else if (m.Batida2 < 0 && n == "BATIDA2") m.Batida2 = c.Address.ColumnNumber;
                else if (m.Batida3 < 0 && n == "BATIDA3") m.Batida3 = c.Address.ColumnNumber;
                else if (m.Batida4 < 0 && n == "BATIDA4") m.Batida4 = c.Address.ColumnNumber;
                else if (m.HTrab < 0 && n == "HTRAB") m.HTrab = c.Address.ColumnNumber;
                else if (m.Extra2h < 0 && EhColunaExtra(n)) m.Extra2h = c.Address.ColumnNumber;
                else if (m.Intra < 0 && n == "INTRAJORNADA") m.Intra = c.Address.ColumnNumber;
                else if (m.Inter < 0 && EhColunaInterjornada(n)) m.Inter = c.Address.ColumnNumber;
                else if (m.Dias7 < 0 && n.Contains("7 DIAS")) m.Dias7 = c.Address.ColumnNumber;
                else if (m.Batidas < 0 && EhColunaBatidas(n)) m.Batidas = c.Address.ColumnNumber;
            }
            if (m.Chapa > 0 && m.Data > 0 && (m.Extra2h > 0 || m.Intra > 0))
                return m;
        }
        return null;
    }

    internal static bool ParsePeriodo(string? raw, out DateOnly inicio, out DateOnly fim, out string nomeMes)
    {
        inicio = default; fim = default; nomeMes = "";
        if (string.IsNullOrWhiteSpace(raw)) return false;
        var match = Regex.Match(raw, @"(\d{1,2})/(\d{1,2})/(\d{4})\s*[àa]\s*(\d{1,2})/(\d{1,2})/(\d{4})");
        if (!match.Success) return false;
        try
        {
            inicio = new DateOnly(int.Parse(match.Groups[3].Value), int.Parse(match.Groups[2].Value), int.Parse(match.Groups[1].Value));
            fim = new DateOnly(int.Parse(match.Groups[6].Value), int.Parse(match.Groups[5].Value), int.Parse(match.Groups[4].Value));
            var mesFim = fim.Month;
            nomeMes = (mesFim >= 1 && mesFim <= 12 ? MesesPtBr[mesFim - 1] : mesFim.ToString()) + "/" + fim.Year;
            return true;
        }
        catch { return false; }
    }

    private static bool LerData(IXLCell c, ILogger? logger, out DateOnly data)
    {
        data = default;
        if (c.IsEmpty()) return false;
        try
        {
            switch (c.DataType)
            {
                case XLDataType.DateTime:
                    data = DateOnly.FromDateTime(c.GetDateTime());
                    return true;
                case XLDataType.Number:
                    var v = c.GetDouble();
                    if (v >= 1 && v < 80_000) { data = DateOnly.FromDateTime(DateTime.FromOADate(v)); return true; }
                    return false;
                case XLDataType.Text:
                    var s = c.GetString().Trim();
                    if (DateTime.TryParseExact(s, FormatosData, CultureInfo.GetCultureInfo("pt-BR"),
                            DateTimeStyles.None, out var dt))
                    { data = DateOnly.FromDateTime(dt); return true; }
                    return false;
                default: return false;
            }
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex, "Data não-legível em {Row}", c.Address.RowNumber);
            return false;
        }
    }

    private static int? IntOuNull(IXLCell c, ILogger? logger = null)
    {
        if (c.IsEmpty()) return null;
        try
        {
            if (c.DataType == XLDataType.Number) { var v = (int)Math.Round(c.GetDouble()); return v == 0 ? null : v; }
            if (c.DataType == XLDataType.Text && int.TryParse(c.GetString().Trim(), out var i)) return i == 0 ? null : i;
            return null;
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex, "Inteiro não-legível em {Row}", c.Address.RowNumber);
            return null;
        }
    }

    private static string? NullSeVazio(string s) => s.Length == 0 ? null : s;

    private static string TextoDe(IXLCell c, ILogger? logger = null)
    {
        if (c.IsEmpty()) return "";
        try
        {
            return c.DataType switch
            {
                XLDataType.Text => c.GetString().Trim(),
                XLDataType.Number => c.GetDouble().ToString("0.###", CultureInfo.InvariantCulture),
                XLDataType.DateTime => c.GetDateTime().ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
                XLDataType.TimeSpan => c.GetTimeSpan().ToString(@"h\:mm", CultureInfo.InvariantCulture),
                _ => c.GetString().Trim(),
            };
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex, "Célula não-legível em {Row}x{Col}", c.Address.RowNumber, c.Address.ColumnNumber);
            return "";
        }
    }
}
