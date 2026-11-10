using System.Globalization;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using Microsoft.Extensions.Logging;

namespace He.App.Domain;

// Importa o extrato de folha (REL HORAS EXTRAS - GESTOR MM-YYYY.xlsx).
// O cabeçalho varia em ordem e nome entre meses -> mapeamento por nome normalizado.
public static class FolhaImportador
{
    // Milhar opcional com "." (1.234 ou 1.234.567) ou só dígitos, vírgula decimal opcional.
    private static readonly Regex FormatoDuracaoTexto = new(@"^([0-9]{1,3}):([0-5][0-9])$", RegexOptions.Compiled);
    private static readonly Regex FormatoDecimalPtBr = new(@"^([0-9]{1,3}(\.[0-9]{3})+|[0-9]+)(,[0-9]+)?$",
        RegexOptions.CultureInvariant);

    private sealed class MapaColunas
    {
        public int LinhaCabecalho;
        public int Chapa = -1, Nome = -1, Funcao = -1, Secao = -1;
        public int Supervisor = -1, Gerencia = -1, Diretoria = -1;
        public int Evento = -1, Horas = -1, Valor = -1, MesComp = -1, AnoComp = -1;
    }

    public static FolhaImportResult Importar(Stream xlsx, string? competenciaOverride = null, ILogger? logger = null)
    {
        var res = new FolhaImportResult();
        using var wb = new XLWorkbook(xlsx);

        var (ws, mapa) = LocalizarAba(wb, logger);
        if (ws == null || mapa == null)
        {
            res.Erros.Add("Aba da folha não encontrada (cabeçalhos CHAPA + DESC. EVENTO + VALOR EVENTO TOTAL).");
            res.Abortar = true;
            return res;
        }

        var baseGestor = LerBaseGestor(wb, logger);

        var (ano, mes) = LerCompetencia(ws, mapa, logger);
        if (competenciaOverride is not null && TryParseCompetencia(competenciaOverride, out var oa, out var om))
        {
            ano = oa;
            mes = om;
        }
        if (mes is < 1 or > 12 || ano is < 2000 or > 2100)
        {
            res.Erros.Add("Competência não determinada (MESCOMP/ANOCOMP ausentes). Informe MM/AAAA.");
            res.Abortar = true;
            return res;
        }
        res.Dados.Ano = ano;
        res.Dados.Mes = mes;
        res.Dados.Nome = $"{mes:00}/{ano}";

        foreach (var linha in ws.RowsUsed().Skip(mapa.LinhaCabecalho))
        {
            var chapa = TextoDe(linha.Cell(mapa.Chapa), logger);
            var nome = TextoDe(linha.Cell(mapa.Nome), logger);
            var secao = mapa.Secao > 0 ? TextoDe(linha.Cell(mapa.Secao), logger) : "";
            var eventoBruto = TextoDe(linha.Cell(mapa.Evento), logger);
            if (Texto.Norm(chapa) == "TOTAL" || Texto.Norm(nome) == "TOTAL") continue;
            if (chapa == "" && nome == "" && secao == "") continue;
            if (eventoBruto == "") continue;

            var evento = NormalizarEvento(eventoBruto);
            if (evento == "OUTRO")
                res.Avisos.Add($"Linha {linha.RowNumber()}: evento não reconhecido '{eventoBruto}'.");

            var sup = mapa.Supervisor > 0 ? TextoDe(linha.Cell(mapa.Supervisor), logger) : "";
            var ger = mapa.Gerencia > 0 ? TextoDe(linha.Cell(mapa.Gerencia), logger) : "";
            var dir = mapa.Diretoria > 0 ? TextoDe(linha.Cell(mapa.Diretoria), logger) : "";
            if ((sup == "" || ger == "" || dir == "") && baseGestor.TryGetValue(Texto.Norm(secao), out var cadeia))
            {
                if (sup == "") sup = cadeia.Supervisor;
                if (ger == "") ger = cadeia.Gerencia;
                if (dir == "") dir = cadeia.Diretoria;
            }

            if (!LerDecimalDaLinha(linha, mapa.Horas, colunaDeHoras: true, res, logger, out var horas)) continue;
            if (!LerDecimalDaLinha(linha, mapa.Valor, colunaDeHoras: false, res, logger, out var valor)) continue;

            res.Dados.Lancamentos.Add(new FolhaLancamentoDados
            {
                Chapa = chapa,
                Nome = nome,
                Funcao = mapa.Funcao > 0 ? TextoDe(linha.Cell(mapa.Funcao), logger) : "",
                Secao = secao,
                Supervisor = sup,
                Gerencia = ger,
                Diretoria = dir,
                Evento = evento,
                Horas = horas,
                Valor = valor,
            });
        }

        if (res.Dados.Lancamentos.Count == 0)
            res.Erros.Add("Nenhum lançamento válido encontrado na folha.");

        return res;
    }

    private static (IXLWorksheet? ws, MapaColunas? mapa) LocalizarAba(XLWorkbook wb, ILogger? logger = null)
    {
        foreach (var ws in wb.Worksheets)
        {
            var (_, mapa) = MapearCabecalho(ws, logger);
            if (mapa != null) return (ws, mapa);
        }
        return (null, null);
    }

    private static (int linha, MapaColunas? mapa) MapearCabecalho(IXLWorksheet ws, ILogger? logger = null)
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
                else if (m.Funcao < 0 && n.StartsWith("FUNCAO")) m.Funcao = c.Address.ColumnNumber;
                else if (m.Secao < 0 && n.StartsWith("SECAO")) m.Secao = c.Address.ColumnNumber;
                else if (m.Supervisor < 0 && n.Contains("SUPERVISOR")) m.Supervisor = c.Address.ColumnNumber;
                else if (m.Gerencia < 0 && n.Contains("GERENCIA")) m.Gerencia = c.Address.ColumnNumber;
                else if (m.Diretoria < 0 && n.Contains("DIRETORIA")) m.Diretoria = c.Address.ColumnNumber;
                else if (m.Evento < 0 && n.StartsWith("DESC") && n.Contains("EVENTO")) m.Evento = c.Address.ColumnNumber;
                else if (m.Horas < 0 && n.Contains("REF") && n.Contains("EVENTO")) m.Horas = c.Address.ColumnNumber;
                else if (m.Valor < 0 && n.Contains("VALOR") && n.Contains("EVENTO")) m.Valor = c.Address.ColumnNumber;
                else if (m.MesComp < 0 && n == "MESCOMP") m.MesComp = c.Address.ColumnNumber;
                else if (m.AnoComp < 0 && n == "ANOCOMP") m.AnoComp = c.Address.ColumnNumber;
            }
            if (m.Chapa > 0 && m.Evento > 0 && m.Valor > 0) return (r.RowNumber(), m);
        }
        return (0, null);
    }

    private static (int ano, int mes) LerCompetencia(IXLWorksheet ws, MapaColunas m, ILogger? logger = null)
    {
        if (m.MesComp < 0 || m.AnoComp < 0) return (0, 0);
        foreach (var linha in ws.RowsUsed().Skip(m.LinhaCabecalho))
        {
            var mes = IntDe(linha.Cell(m.MesComp), logger);
            var ano = IntDe(linha.Cell(m.AnoComp), logger);
            if (mes is >= 1 and <= 12 && ano is >= 2000 and <= 2100) return (ano, mes);
        }
        return (0, 0);
    }

    private static Dictionary<string, (string Supervisor, string Gerencia, string Diretoria)> LerBaseGestor(XLWorkbook wb, ILogger? logger = null)
    {
        var mapa = new Dictionary<string, (string, string, string)>(StringComparer.Ordinal);
        foreach (var ws in wb.Worksheets)
        {
            if (!Texto.Norm(ws.Name).Contains("BASE_GESTOR")) continue;
            var linhas = ws.RowsUsed().ToList();
            if (linhas.Count < 2) continue;

            int cSec = -1, cSup = -1, cGer = -1, cDir = -1;
            foreach (var c in linhas[0].CellsUsed())
            {
                var n = Texto.Norm(TextoDe(c, logger));
                if (cSec < 0 && (n.StartsWith("SECAO") || n.Contains("CHAVE"))) cSec = c.Address.ColumnNumber;
                else if (cSup < 0 && n.Contains("SUPERVISOR")) cSup = c.Address.ColumnNumber;
                else if (cGer < 0 && n.Contains("GERENCIA")) cGer = c.Address.ColumnNumber;
                else if (cDir < 0 && n.Contains("DIRETORIA")) cDir = c.Address.ColumnNumber;
            }
            if (cSec < 0) continue;

            foreach (var r in linhas.Skip(1))
            {
                var sec = Texto.Norm(TextoDe(r.Cell(cSec), logger));
                if (sec == "" || sec == "TOTAL" || mapa.ContainsKey(sec)) continue;
                mapa[sec] = (
                    cSup > 0 ? TextoDe(r.Cell(cSup), logger) : "",
                    cGer > 0 ? TextoDe(r.Cell(cGer), logger) : "",
                    cDir > 0 ? TextoDe(r.Cell(cDir), logger) : "");
            }
        }
        return mapa;
    }

    private static string NormalizarEvento(string raw)
    {
        var n = Texto.Norm(raw);
        if (n == "") return "";
        if (n.Contains("DIF")) return "DIF";
        if (n.Contains("100")) return "HE100";
        if (n.Contains("DSR")) return "DSR";
        if (n.Contains("60")) return "HE60";
        return "OUTRO";
    }

    public static bool TryParseCompetencia(string s, out int ano, out int mes)
    {
        ano = 0;
        mes = 0;
        var partes = s.Trim().Split('/');
        if (partes.Length == 2
            && int.TryParse(partes[0], out mes)
            && int.TryParse(partes[1], out ano))
            return mes is >= 1 and <= 12 && ano is >= 2000 and <= 2100;
        return false;
    }

    private static int IntDe(IXLCell c, ILogger? logger = null)
    {
        if (c.IsEmpty()) return 0;
        try
        {
            if (c.DataType == XLDataType.Number) return (int)Math.Round(c.GetDouble());
            return int.TryParse(c.GetString().Trim(), out var v) ? v : 0;
        }
        catch (Exception ex)
        {
            // Fallback deliberado: célula ilegível vale 0. Debug (não Warning) porque uma
            // planilha de folha traz muitas células mal formatadas — em Warning o log de
            // produção viraria ruído a cada import.
            logger?.LogDebug(ex, "Inteiro não-legível em {Row}x{Col}", c.Address.RowNumber, c.Address.ColumnNumber);
            return 0;
        }
    }

    // Valor de horas/valor da folha. Célula ilegível não vira 0: vira erro de linha
    // (linha desprezada) para não lançar zero no painel sem ninguém perceber.
    private static bool LerDecimalDaLinha(IXLRow linha, int coluna, bool colunaDeHoras, FolhaImportResult res,
        ILogger? logger, out decimal valor)
    {
        valor = 0m;
        if (coluna <= 0) return true;
        var celula = linha.Cell(coluna);
        if (TentarDecimal(celula, out valor, logger, colunaDeHoras)) return true;
        res.Erros.Add($"Linha {linha.RowNumber()}: valor ilegível '{TextoDe(celula, logger)}' — linha desprezada.");
        return false;
    }

    /// Lê célula como decimal. Aceita: vazia (0), numérica, "-"/"--" (0), só dígitos,
    /// decimal pt-BR com milhar "." e vírgula decimal, prefixo "R$" e espaços/NBSP.
    /// Em coluna de horas, duração (hh:mm) vira horas decimais. Qualquer outro conteúdo devolve false.
    internal static bool TentarDecimal(IXLCell c, out decimal valor, ILogger? logger = null, bool aceitaDuracao = false)
    {
        valor = 0m;
        if (c.IsEmpty()) return true;
        try
        {
            return c.DataType switch
            {
                XLDataType.Number => TentarDecimalDeNumero(c.GetDouble(), out valor),
                XLDataType.Text => TentarDecimalDeTexto(c.GetString(), out valor, aceitaDuracao),
                XLDataType.TimeSpan when aceitaDuracao => TentarDuracaoEmHoras(c.GetTimeSpan(), out valor),
                _ => false,
            };
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex, "Decimal não-legível em {Row}x{Col}", c.Address.RowNumber, c.Address.ColumnNumber);
            return false;
        }
    }

    private static bool TentarDecimalDeNumero(double numero, out decimal valor)
    {
        valor = 0m;
        if (double.IsNaN(numero) || double.IsInfinity(numero)) return false;
        valor = (decimal)numero;
        return true;
    }

    private static bool TentarDuracaoEmHoras(TimeSpan duracao, out decimal valor)
    {
        valor = (decimal)duracao.TotalHours;
        return true;
    }

    private static bool TentarDecimalDeTexto(string bruto, out decimal valor, bool aceitaDuracao)
    {
        valor = 0m;
        if (bruto.Trim() == "") return true;
        if (aceitaDuracao && FormatoDuracaoTexto.Match(bruto.Trim()) is { Success: true } duracao)
            return TentarDuracaoDeTexto(duracao, out valor);

        var texto = SemEspacos(bruto);
        if (texto.StartsWith("R$", StringComparison.OrdinalIgnoreCase)) texto = texto[2..];
        if (texto is "-" or "--") return true;
        if (!FormatoDecimalPtBr.IsMatch(texto)) return false;

        var normalizado = texto.Replace(".", "").Replace(',', '.');
        return decimal.TryParse(normalizado, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out valor);
    }

    /// Duração escrita como texto "hh:mm" (minutos 00-59) vira horas decimais.
    private static bool TentarDuracaoDeTexto(Match duracao, out decimal valor)
    {
        var horas = decimal.Parse(duracao.Groups[1].Value, CultureInfo.InvariantCulture);
        var minutos = decimal.Parse(duracao.Groups[2].Value, CultureInfo.InvariantCulture);
        valor = horas + minutos / 60m;
        return true;
    }

    private static string SemEspacos(string s) => new(s.Where(ch => !char.IsWhiteSpace(ch)).ToArray());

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
                _ => c.GetString().Trim(),
            };
        }
        catch (Exception ex)
        {
            logger?.LogDebug(ex, "Célula não-legível em {Row}x{Col}", c.Address.RowNumber, c.Address.ColumnNumber);
            return "";
        }
    }
}
