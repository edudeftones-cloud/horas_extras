using System.Globalization;
using ClosedXML.Excel;
using Microsoft.Extensions.Logging;

namespace He.App.Domain;

public static class PlanilhaImportador
{
    private static readonly string[] FormatosData =
    {
        "dd/MM/yyyy", "d/M/yyyy", "dd/MM/yyyy HH:mm", "dd/MM/yyyy HH:mm:ss",
    };

    public static ImportResult Importar(System.IO.Stream xlsx, string nomeCompetencia,
        DateOnly inicio, DateOnly fim, ILogger? logger = null)
    {
        var res = new ImportResult
        {
            Dados = new CompetenciaDados { Nome = nomeCompetencia, PeriodoInicio = inicio, PeriodoFim = fim },
        };
        using var wb = new XLWorkbook(xlsx);

        var wsExtras = EncontrarAbaExtras(wb, logger);
        var wsMapa = EncontrarAbaMapa(wb, logger);
        if (wsMapa == null || wsExtras == null)
        {
            if (PareceFolha(wb, logger))
            {
                res.Erros.Add("Esta planilha parece ser um extrato de folha (REL HORAS EXTRAS - GESTOR " +
                    "MM-AAAA.xlsx) — use a importação \"Folha de horas extras (Evolução Mensal)\", não " +
                    "\"Importar competência\".");
            }
            else
            {
                if (wsMapa == null) res.Erros.Add("Aba de mapa de gestores não encontrada.");
                if (wsExtras == null) res.Erros.Add("Aba de horas extras não encontrada.");
            }
            res.Abortar = true;
            return res;
        }

        var secoes = res.Dados.Secoes;
        var porNorm = new Dictionary<string, SecaoDados>();
        var porSigla = new Dictionary<string, SecaoDados>();
        LerMapa(wsMapa, secoes, porNorm, porSigla, logger);

        foreach (var linha in wsExtras.RowsUsed().Skip(1))
        {
            var chapa = TextoDe(linha.Cell(1), logger);
            var nome = TextoDe(linha.Cell(2), logger);
            var funcao = TextoDe(linha.Cell(3), logger);
            var secao = TextoDe(linha.Cell(4), logger);
            var sup = TextoDe(linha.Cell(5), logger);
            var ger = TextoDe(linha.Cell(6), logger);
            var dir = TextoDe(linha.Cell(7), logger);
            if (chapa == "" && nome == "" && secao == "") continue;

            if (!LerData(linha.Cell(8), inicio, fim, res, out var data)) continue;
            if (!LerMinutos(linha.Cell(9), res, out var minutos)) continue;

            var secDados = ResolverSecao(linha.RowNumber(), secao, sup, ger, dir, secoes, porNorm, porSigla, res);
            if (CadeiaDaLinhaDifere(secDados, sup, ger, dir))
                res.Avisos.Add($"Linha {linha.RowNumber()}: cadeia diverge do mapa para '{secao}'.");

            res.Dados.Lancamentos.Add(new LancamentoDados
            {
                Chapa = chapa,
                Nome = nome,
                Funcao = funcao,
                Secao = secDados.Descricao,
                Data = data,
                Minutos = minutos,
            });
        }

        // O período digitado no formulário só serve pra validar/avisar (linha fora do
        // período é mantida, não descartada — ver aviso acima). O período GRAVADO da
        // competência é sempre o intervalo real dos lançamentos aceitos: assim a régua e
        // tudo que depende de PeriodoInicio/PeriodoFim nunca depende de digitação manual
        // acertar — corresponde sempre aos dias que realmente existem na planilha.
        if (res.Dados.Lancamentos.Count > 0)
        {
            res.Dados.PeriodoInicio = res.Dados.Lancamentos.Min(l => l.Data);
            res.Dados.PeriodoFim = res.Dados.Lancamentos.Max(l => l.Data);
        }

        ChecarInvariantes(res);
        return res;
    }

    private static void LerMapa(IXLWorksheet ws, List<SecaoDados> secoes,
        Dictionary<string, SecaoDados> porNorm, Dictionary<string, SecaoDados> porSigla, ILogger? logger = null)
    {
        foreach (var linha in ws.RowsUsed().Skip(1))
        {
            var descricao = TextoDe(linha.Cell(1), logger);
            var norm = Texto.Norm(descricao);
            if (norm == "" || norm == "TOTAL") continue;

            var s = new SecaoDados
            {
                Descricao = descricao,
                Supervisor = TextoDe(linha.Cell(2), logger),
                Gerencia = TextoDe(linha.Cell(3), logger),
                Diretoria = TextoDe(linha.Cell(4), logger),
            };
            secoes.Add(s);
            if (!porNorm.ContainsKey(s.NormDescricao)) porNorm[s.NormDescricao] = s;
            var sigla = SiglaDe(s.Descricao);
            if (sigla != "" && !porSigla.ContainsKey(sigla)) porSigla[sigla] = s;
        }
    }

    private static SecaoDados ResolverSecao(int row, string descricao, string sup, string ger, string dir,
        List<SecaoDados> secoes, Dictionary<string, SecaoDados> porNorm, Dictionary<string, SecaoDados> porSigla,
        ImportResult res)
    {
        var norm = Texto.Norm(descricao);
        if (norm != "" && porNorm.TryGetValue(norm, out var pelaNorm)) return pelaNorm;

        var sigla = SiglaDe(descricao);
        if (sigla != "" && porSigla.TryGetValue(sigla, out var pelaSigla))
        {
            res.Avisos.Add($"Linha {row}: seção '{descricao}' casada por sigla '{sigla}'.");
            return pelaSigla;
        }

        var nova = new SecaoDados { Descricao = descricao, Supervisor = sup, Gerencia = ger, Diretoria = dir };
        secoes.Add(nova);
        if (norm != "" && !porNorm.ContainsKey(norm)) porNorm[norm] = nova;
        if (sigla != "" && !porSigla.ContainsKey(sigla)) porSigla[sigla] = nova;
        res.Avisos.Add($"Linha {row}: seção '{descricao}' não consta no mapa; usada a cadeia da própria linha.");
        return nova;
    }

    private static bool LerData(IXLCell c, DateOnly inicio, DateOnly fim, ImportResult res, out DateOnly data)
    {
        data = default;
        var row = c.Address.RowNumber;
        DateOnly? lida = null;

        switch (c.DataType)
        {
            case XLDataType.DateTime:
                lida = DateOnly.FromDateTime(c.GetDateTime());
                break;
            case XLDataType.Number:
                var v = c.GetDouble();
                if (v >= 1 && v < 80_000) lida = DateOnly.FromDateTime(DateTime.FromOADate(v));
                break;
            case XLDataType.Text:
                var s = c.GetString().Trim();
                if (DateTime.TryParseExact(s, FormatosData, CultureInfo.GetCultureInfo("pt-BR"),
                        DateTimeStyles.None, out var dt))
                    lida = DateOnly.FromDateTime(dt);
                else
                {
                    res.Erros.Add($"Linha {row}: data inválida '{s}'.");
                    return false;
                }
                break;
            default:
                res.Erros.Add($"Linha {row}: data inválida.");
                return false;
        }

        if (lida == null)
        {
            res.Erros.Add($"Linha {row}: data inválida.");
            return false;
        }

        data = lida.Value;
        if (data < inicio || data > fim)
            res.Avisos.Add($"Linha {row}: data {data:dd/MM/yyyy} fora do período ({inicio:dd/MM/yyyy} a {fim:dd/MM/yyyy}); lançamento mantido.");
        return true;
    }

    private static bool LerMinutos(IXLCell c, ImportResult res, out int minutos)
    {
        minutos = 0;
        var row = c.Address.RowNumber;

        switch (c.DataType)
        {
            case XLDataType.TimeSpan:
                var ts = c.GetTimeSpan();
                if (ts <= TimeSpan.Zero)
                {
                    res.Erros.Add($"Linha {row}: duração deve ser maior que zero.");
                    return false;
                }
                minutos = (int)ts.TotalMinutes;
                return true;
            case XLDataType.DateTime:
                var dt = c.GetDateTime();
                minutos = dt.Hour * 60 + dt.Minute;
                if (minutos <= 0)
                {
                    res.Erros.Add($"Linha {row}: duração deve ser maior que zero.");
                    return false;
                }
                return true;
            case XLDataType.Number:
                return MinutosDeNumero(c.GetDouble(), row, res, out minutos);
            case XLDataType.Text:
                return MinutosDeTexto(c.GetString(), row, res, out minutos);
            default:
                res.Erros.Add($"Linha {row}: duração inválida.");
                return false;
        }
    }

    private static bool MinutosDeTexto(string s, int row, ImportResult res, out int minutos)
    {
        minutos = 0;
        s = s.Trim();
        if (s.Contains(':'))
        {
            var partes = s.Split(':');
            if (partes.Length == 2
                && int.TryParse(partes[0], out var h)
                && int.TryParse(partes[1], out var m)
                && h is >= 0 and <= 23 && m is >= 0 and <= 59)
            {
                minutos = h * 60 + m;
                if (minutos > 0) return true;
                res.Erros.Add($"Linha {row}: duração deve ser maior que zero.");
                return false;
            }
            res.Erros.Add($"Linha {row}: duração inválida '{s}'.");
            return false;
        }

        var cultura = CultureInfo.GetCultureInfo("pt-BR");
        if (double.TryParse(s, NumberStyles.Float, cultura, out var v)
            || double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v))
            return MinutosDeNumero(v, row, res, out minutos);

        res.Erros.Add($"Linha {row}: duração inválida '{s}'.");
        return false;
    }

    private static bool MinutosDeNumero(double v, int row, ImportResult res, out int minutos)
    {
        minutos = 0;
        if (double.IsNaN(v) || v < 0)
        {
            res.Erros.Add($"Linha {row}: duração inválida.");
            return false;
        }

        var h = (int)Math.Floor(v);
        var frac = v - h;
        var m = (int)Math.Round(frac * 100);
        if (h > 23 || m > 59)
        {
            res.Erros.Add($"Linha {row}: duração inválida '{v:0.###}'.");
            return false;
        }

        minutos = h * 60 + m;
        if (minutos <= 0)
        {
            res.Erros.Add($"Linha {row}: duração deve ser maior que zero.");
            return false;
        }
        return true;
    }

    private static void ChecarInvariantes(ImportResult res)
    {
        foreach (var g in res.Dados.Lancamentos.GroupBy(l => l.Chapa))
        {
            var secoes = g.Select(l => Texto.Norm(l.Secao)).Where(n => n != "").Distinct().ToList();
            if (secoes.Count > 1)
                res.Erros.Add($"Invariante: chapa '{g.Key}' em seções distintas ({string.Join(" | ", secoes)}).");

            var nomes = g.Select(l => Texto.Norm(l.Nome)).Where(n => n != "").Distinct().ToList();
            if (nomes.Count > 1)
                res.Erros.Add($"Invariante: chapa '{g.Key}' com nomes divergentes ({string.Join(" | ", nomes)}).");

            foreach (var dup in g.GroupBy(l => l.Data).Where(x => x.Count() > 1))
                res.Erros.Add($"Invariante: chapa '{g.Key}' com mais de um lançamento em {dup.Key:dd/MM/yyyy} ({dup.Count()}x).");
        }
    }

    private static IXLWorksheet? EncontrarAbaExtras(XLWorkbook wb, ILogger? logger = null)
    {
        var norm = Texto.Norm("EXTRAS");

        foreach (var ws in wb.Worksheets)
        {
            var wsNorm = Texto.Norm(ws.Name);
            if (wsNorm == norm)
            {
                logger?.LogInformation("Aba de extras encontrada: {Name}", ws.Name);
                return ws;
            }
        }

        foreach (var ws in wb.Worksheets)
        {
            var wsNorm = Texto.Norm(ws.Name);
            if (wsNorm.Contains("EXTRA"))
            {
                logger?.LogInformation("Aba de extras encontrada por padrão: {Name}", ws.Name);
                return ws;
            }
        }

        var primeiraAba = wb.Worksheets.FirstOrDefault(w => w.RowsUsed().Any());
        if (primeiraAba != null)
        {
            logger?.LogWarning("Aba de extras não encontrada explicitamente, usando primeira aba: {Name}", primeiraAba.Name);
            return primeiraAba;
        }

        return null;
    }

    private static IXLWorksheet? EncontrarAbaMapa(XLWorkbook wb, ILogger? logger = null)
    {
        var normGestores = Texto.Norm("GESTORES POR SEÇÃO");
        var normMap = Texto.Norm("GESTORES");

        foreach (var ws in wb.Worksheets)
        {
            var wsNorm = Texto.Norm(ws.Name);
            if (wsNorm == normGestores)
            {
                logger?.LogInformation("Aba de mapa encontrada: {Name}", ws.Name);
                return ws;
            }
        }

        foreach (var ws in wb.Worksheets)
        {
            var wsNorm = Texto.Norm(ws.Name);
            if (wsNorm.Contains("GESTOR") || wsNorm.Contains("MAPA"))
            {
                logger?.LogInformation("Aba de mapa encontrada por padrão: {Name}", ws.Name);
                return ws;
            }
        }

        var abas = wb.Worksheets.Where(w => w.RowsUsed().Any()).ToList();
        if (abas.Count >= 2)
        {
            var segundaAba = abas[1];
            logger?.LogWarning("Aba de mapa não encontrada explicitamente, usando segunda aba: {Name}", segundaAba.Name);
            return segundaAba;
        }

        return null;
    }

    private static bool CadeiaDaLinhaDifere(SecaoDados s, string sup, string ger, string dir)
    {
        var difere = false;
        var alguma = false;
        var nSup = Texto.Norm(sup);
        var nGer = Texto.Norm(ger);
        var nDir = Texto.Norm(dir);
        if (nSup != "") { alguma = true; if (nSup != s.NormSupervisor) difere = true; }
        if (nGer != "") { alguma = true; if (nGer != s.NormGerencia) difere = true; }
        if (nDir != "") { alguma = true; if (nDir != s.NormDiretoria) difere = true; }
        return alguma && difere;
    }

    // Detecta o formato do extrato de folha (REL HORAS EXTRAS - GESTOR MM-AAAA.xlsx) pra dar
    // uma dica melhor quando alguém sobe a planilha errada em "Importar competência".
    private static bool PareceFolha(XLWorkbook wb, ILogger? logger = null)
    {
        foreach (var ws in wb.Worksheets)
        {
            foreach (var r in ws.RowsUsed().Take(5))
            {
                var cabecalhos = r.CellsUsed().Select(c => Texto.Norm(TextoDe(c, logger))).ToList();
                var temDescEvento = cabecalhos.Any(n => n.StartsWith("DESC") && n.Contains("EVENTO"));
                var temValorEvento = cabecalhos.Any(n => n.Contains("VALOR") && n.Contains("EVENTO"));
                if (temDescEvento && temValorEvento)
                    return true;
            }
        }
        return false;
    }

    private static string SiglaDe(string descricao)
    {
        var n = Texto.Norm(descricao);
        var i = n.IndexOf(" - ", StringComparison.Ordinal);
        return i < 0 ? n : n[..i].Trim();
    }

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
