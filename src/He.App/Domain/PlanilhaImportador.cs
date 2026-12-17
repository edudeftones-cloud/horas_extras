using System.Globalization;
using ClosedXML.Excel;
using Microsoft.Extensions.Logging;

namespace He.App.Domain;

public static class PlanilhaImportador
{
    private const string AbaMapa = "GESTORES POR SEÇÃO";
    private const string AbaExtras = "EXTRAS";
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

        var wsMapa = wb.TryGetWorksheet(AbaMapa, out var m) ? m : null;
        var wsExtras = wb.TryGetWorksheet(AbaExtras, out var e) ? e :
            wb.Worksheets.FirstOrDefault(TemCabecalhoExtrasSimples);
        if (wsExtras == null || (wsMapa == null && !TemCabecalhoExtrasSimples(wsExtras)))
        {
            if (PareceFolha(wb, logger))
            {
                res.Erros.Add("Esta planilha parece ser um extrato de folha (REL HORAS EXTRAS - GESTOR " +
                    "MM-AAAA.xlsx) — use a importação \"Folha de horas extras (Evolução Mensal)\", não " +
                    "\"Importar competência\".");
            }
            else
            {
                if (wsMapa == null) res.Erros.Add("Aba 'GESTORES POR SEÇÃO' ausente.");
                if (wsExtras == null) res.Erros.Add("Aba 'EXTRAS' ausente.");
            }
            res.Abortar = true;
            return res;
        }

        var secoes = res.Dados.Secoes;
        var porNorm = new Dictionary<string, SecaoDados>();
        var porSigla = new Dictionary<string, List<SecaoDados>>();
        if (wsMapa != null) LerMapa(wsMapa, secoes, porNorm, porSigla, logger);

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

    // Exportação simples do sistema de ponto, com a cadeia de gestão na própria linha.
    internal static bool TemCabecalhoExtrasSimples(IXLWorksheet ws)
    {
        string[] esperados = { "CHAPA", "NOME", "FUNCAO", "SECAO", "SUPERVISOR", "GERENCIA", "DIRETORIA", "DATA", "DURACAO" };
        var primeira = ws.FirstRowUsed();
        return primeira != null && primeira.RowNumber() == 1 &&
            esperados.Select((nome, i) => Texto.Norm(primeira.Cell(i + 1).GetFormattedString()) == nome).All(x => x);
    }

    private static void LerMapa(IXLWorksheet ws, List<SecaoDados> secoes,
        Dictionary<string, SecaoDados> porNorm, Dictionary<string, List<SecaoDados>> porSigla, ILogger? logger = null)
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
            if (sigla != "") AdicionarSigla(porSigla, sigla, s);
        }
    }

    // Guarda todas as seções de cada sigla: se a sigla aparece em mais de uma, o casamento
    // por sigla fica ambíguo e não pode escolher uma por ordem de leitura.
    private static void AdicionarSigla(Dictionary<string, List<SecaoDados>> porSigla, string sigla, SecaoDados s)
    {
        if (!porSigla.TryGetValue(sigla, out var candidatas))
        {
            porSigla[sigla] = new List<SecaoDados> { s };
            return;
        }
        if (candidatas.All(c => c.NormDescricao != s.NormDescricao)) candidatas.Add(s);
    }

    private static SecaoDados ResolverSecao(int row, string descricao, string sup, string ger, string dir,
        List<SecaoDados> secoes, Dictionary<string, SecaoDados> porNorm, Dictionary<string, List<SecaoDados>> porSigla,
        ImportResult res)
    {
        var norm = Texto.Norm(descricao);
        if (norm != "" && porNorm.TryGetValue(norm, out var pelaNorm)) return pelaNorm;

        var sigla = SiglaDe(descricao);
        var pelaSigla = CasarPorSigla(row, descricao, sigla, porSigla, res);
        if (pelaSigla is not null) return pelaSigla;

        var nova = new SecaoDados { Descricao = descricao, Supervisor = sup, Gerencia = ger, Diretoria = dir };
        secoes.Add(nova);
        if (norm != "" && !porNorm.ContainsKey(norm)) porNorm[norm] = nova;
        if (sigla != "") porSigla.TryAdd(sigla, new List<SecaoDados> { nova });
        res.Avisos.Add($"Linha {row}: seção '{descricao}' não consta no mapa; usada a cadeia da própria linha.");
        return nova;
    }

    private static SecaoDados? CasarPorSigla(int row, string descricao, string sigla,
        Dictionary<string, List<SecaoDados>> porSigla, ImportResult res)
    {
        if (sigla == "" || !porSigla.TryGetValue(sigla, out var candidatas)) return null;

        if (candidatas.Count == 1)
        {
            res.Avisos.Add($"Linha {row}: seção '{descricao}' casada por sigla '{sigla}'.");
            return candidatas[0];
        }

        res.Avisos.Add($"Linha {row}: sigla '{sigla}' ambígua ({candidatas.Count} seções) — não casada.");
        return null;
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

        // "2,5" lido como número daria 2h50 (decimal, não duração). Ambíguo: pede hh:mm.
        if (s.Contains(',') || s.Contains('.'))
        {
            res.Erros.Add($"Linha {row}: formato de duração ambíguo; use hh:mm ('{s}').");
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

    /// Linha idêntica repetida (mesma chapa, nome, função, seção, dia e minutos) é erro de cópia:
    /// mantém só a primeira e avisa. Sem isso as horas entravam em dobro no painel.
    private static void RemoverLinhasRepetidas(ImportResult res)
    {
        var vistos = new HashSet<(string, string, string, string, DateOnly, int)>();
        var unicos = new List<LancamentoDados>();
        foreach (var l in res.Dados.Lancamentos)
        {
            var chave = (Texto.ChaveChapa(l.Chapa), Texto.Norm(l.Nome), Texto.Norm(l.Funcao), Texto.Norm(l.Secao), l.Data, l.Minutos);
            if (vistos.Add(chave)) { unicos.Add(l); continue; }
            res.Avisos.Add($"Linha repetida ignorada: chapa '{l.Chapa}' em {l.Data:dd/MM/yyyy} ({l.Minutos} min) já constava na planilha.");
        }
        res.Dados.Lancamentos = unicos;
    }

    private static void ChecarInvariantes(ImportResult res)
    {
        RemoverLinhasRepetidas(res);

        var conflitos = new List<string>();
        foreach (var g in res.Dados.Lancamentos.Where(l => l.Chapa.Trim() != "").GroupBy(l => Texto.ChaveChapa(l.Chapa)))
        {
            var chapaOriginal = g.First().Chapa;
            var secoes = g.Select(l => Texto.Norm(l.Secao)).Where(n => n != "").Distinct().ToList();
            if (secoes.Count > 1)
                res.Erros.Add($"Invariante: chapa '{chapaOriginal}' em seções distintas ({string.Join(" | ", secoes)}).");

            var nomes = g.Select(l => Texto.Norm(l.Nome)).Where(n => n != "").Distinct().ToList();
            if (nomes.Count > 1)
                res.Erros.Add($"Invariante: chapa '{chapaOriginal}' com nomes divergentes ({string.Join(" | ", nomes)}).");

            foreach (var dup in g.GroupBy(l => l.Data).Where(x => x.Count() > 1))
            {
                res.Erros.Add($"Invariante: chapa '{chapaOriginal}' com mais de um lançamento diferente em {dup.Key:dd/MM/yyyy} ({dup.Count()}x).");
                conflitos.Add($"{chapaOriginal} em {dup.Key:dd/MM/yyyy}");
            }
        }

        // Mesma chapa, mesmo dia, valores diferentes: não há como saber qual linha vale.
        // Bloqueia em vez de somar (horas em dobro) ou escolher uma por conta própria.
        if (conflitos.Count > 0)
        {
            res.Abortar = true;
            res.MotivoBloqueio = "Importação bloqueada: a mesma chapa tem lançamentos diferentes no mesmo dia (" +
                string.Join("; ", conflitos.Take(5)) + (conflitos.Count > 5 ? $"; e mais {conflitos.Count - 5}" : "") +
                "). Corrija a planilha e importe de novo.";
        }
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
