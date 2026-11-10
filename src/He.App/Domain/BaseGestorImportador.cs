using ClosedXML.Excel;

namespace He.App.Domain;

/// Lê a BASE_GESTOR do RH: abas "BASE SEÇÃO" (catálogo/hierarquia) e "TITULARES_CONFIANÇA".
/// As demais abas são ignoradas. Colunas localizadas pelo cabeçalho normalizado.
public static class BaseGestorImportador
{
    private const string AbaSecoes = "BASE SECAO";
    private const string AbaTitulares = "TITULARES_CONFIANCA";

    private static readonly string[] SituacoesDesligado = { "DEMIT", "DEMISS", "DESLIG", "RESCI", "EXONER" };
    private static readonly string[] SituacoesConhecidas = { "ATIVO", "FERIAS", "LICENCA" };

    public static BaseGestorImportResult Importar(Stream xlsx)
    {
        var res = new BaseGestorImportResult();
        XLWorkbook wb;
        try { wb = new XLWorkbook(xlsx); }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            res.Erros.Add("Arquivo não é uma planilha .xlsx legível.");
            res.Abortar = true;
            return res;
        }

        using (wb)
        {
            var wsSec = Aba(wb, AbaSecoes);
            var wsTit = Aba(wb, AbaTitulares);
            if (wsSec is null) res.Erros.Add("Aba 'BASE SEÇÃO' não encontrada.");
            if (wsTit is null) res.Erros.Add("Aba 'TITULARES_CONFIANÇA' não encontrada.");
            if (wsSec is null || wsTit is null) { res.Abortar = true; return res; }

            LerSecoes(wsSec, res);
            if (!res.Abortar) LerTitulares(wsTit, res);
            if (!res.Abortar) AvisarHomonimos(res);
        }
        return res;
    }

    private static void AvisarHomonimos(BaseGestorImportResult res)
    {
        foreach (var (nome, titulares) in Homonimos.Agrupar(res.Dados.Titulares).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            var finais = string.Join(", ", titulares.Select(t => UltimosDigitos(t.Chapa)));
            res.Avisos.Add($"{nome}: {titulares.Count} matrículas (finais {finais}) com o mesmo nome — confirme se é a mesma pessoa (ex.: acúmulo interino).");
        }
    }

    private static string UltimosDigitos(string chapa)
    {
        var c = (chapa ?? "").Trim();
        return c.Length <= 2 ? c : c[^2..];
    }

    private static void LerSecoes(IXLWorksheet ws, BaseGestorImportResult res)
    {
        var col = Colunas(ws, res, "BASE SEÇÃO", ("SECAO", true), ("DESCRICAO SECAO", true), ("NIVEL", false));
        if (col is null) return;

        var vistos = new HashSet<string>(StringComparer.Ordinal);
        foreach (var linha in ws.RowsUsed().Skip(1))
        {
            var codigo = Texto_(linha, col["SECAO"]);
            var descricao = Texto_(linha, col["DESCRICAO SECAO"]);
            if (codigo.Length == 0 && descricao.Length == 0) continue;
            if (codigo.Length == 0 || descricao.Length == 0)
            {
                res.Avisos.Add($"BASE SEÇÃO linha {linha.RowNumber()}: código ou descrição vazio — ignorada.");
                continue;
            }
            if (!vistos.Add(codigo))
            {
                res.Avisos.Add($"BASE SEÇÃO linha {linha.RowNumber()}: código {codigo} repetido — ignorada.");
                continue;
            }
            res.Dados.Secoes.Add(new SecaoBase
            {
                Codigo = codigo,
                Descricao = descricao,
                NormDescricao = EscopoService.Chave(descricao),
                Nivel = col.TryGetValue("NIVEL", out var cn) ? Texto_(linha, cn) : ""
            });
        }
        if (res.Dados.Secoes.Count == 0)
        {
            res.Erros.Add("Aba 'BASE SEÇÃO' sem nenhuma seção.");
            res.Abortar = true;
        }
    }

    private static void LerTitulares(IXLWorksheet ws, BaseGestorImportResult res)
    {
        var col = Colunas(ws, res, "TITULARES_CONFIANÇA", ("CHAPA", false), ("NOME", true), ("SECAO", true),
            ("DESCRICAO SECAO", false), ("FUNCAO DE CONFIANCA", true), ("SITUACAO", false));
        if (col is null) return;

        var codigos = res.Dados.Secoes.Select(s => s.Codigo).ToHashSet(StringComparer.Ordinal);
        foreach (var linha in ws.RowsUsed().Skip(1))
        {
            var nome = Texto_(linha, col["NOME"]);
            if (nome.Length == 0) continue;
            var codigo = Texto_(linha, col["SECAO"]);
            if (!codigos.Contains(codigo))
            {
                res.Erros.Add($"TITULARES linha {linha.RowNumber()} ({nome}): seção '{codigo}' não existe na BASE SEÇÃO.");
                res.Abortar = true;
                continue;
            }

            var situacao = col.TryGetValue("SITUACAO", out var cs) ? Texto_(linha, cs) : "";
            var normSit = Texto.Norm(situacao);
            var desligado = SituacoesDesligado.Any(s => normSit.Contains(s, StringComparison.Ordinal));
            var categoria = CategoriaSituacao(situacao, desligado);
            if (desligado)
                res.Avisos.Add($"{nome}: situação {categoria} — importado sem acesso.");
            else if (normSit.Length > 0 && !SituacoesConhecidas.Any(s => normSit.StartsWith(s, StringComparison.Ordinal)))
                res.Avisos.Add($"{nome}: situação não reconhecida na BASE — gravada como {categoria}, acesso mantido; confira.");

            res.Dados.Titulares.Add(new Titular
            {
                Chapa = col.TryGetValue("CHAPA", out var cc) ? Texto_(linha, cc) : "",
                Nome = nome,
                NormNome = Texto.Norm(nome),
                CodigoSecao = codigo,
                DescricaoSecao = col.TryGetValue("DESCRICAO SECAO", out var cd) ? Texto_(linha, cd)
                    : res.Dados.Secoes.First(s => s.Codigo == codigo).Descricao,
                Funcao = Texto_(linha, col["FUNCAO DE CONFIANCA"]),
                Situacao = categoria,
                Excluido = desligado
            });
        }
        if (!res.Abortar && res.Dados.Titulares.Count == 0)
        {
            res.Erros.Add("Aba 'TITULARES_CONFIANÇA' sem nenhum titular.");
            res.Abortar = true;
        }
    }

    /// Só a categoria é gravada: o texto da BASE pode revelar dado sensível (ex.: "Licença Mater." = gestação, LGPD).
    /// A decisão de acesso (`desligado`) é tomada antes, sobre o texto cru.
    internal static string CategoriaSituacao(string bruto, bool desligado)
    {
        if (desligado) return "Desligado";
        var norm = Texto.Norm(bruto);
        if (norm.Length == 0) return "";
        return norm.StartsWith("ATIVO", StringComparison.Ordinal) ? "Ativo" : "Afastado";
    }

    private static IXLWorksheet? Aba(XLWorkbook wb, string normEsperado)
        => wb.Worksheets.FirstOrDefault(w => Texto.Norm(w.Name) == normEsperado);

    private static Dictionary<string, int>? Colunas(IXLWorksheet ws, BaseGestorImportResult res, string aba,
        params (string nome, bool obrigatoria)[] esperadas)
    {
        // Cabeçalho repetido: vale a primeira ocorrência (mais à esquerda).
        var cab = ws.Row(1).CellsUsed()
            .GroupBy(c => EscopoService.Chave(c.GetString()))
            .ToDictionary(g => g.Key, g => g.First().Address.ColumnNumber);
        var mapa = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var (nome, obrigatoria) in esperadas)
        {
            if (cab.TryGetValue(nome, out var n)) mapa[nome] = n;
            else if (obrigatoria) res.Erros.Add($"Aba '{aba}': coluna '{nome}' não encontrada no cabeçalho.");
        }
        if (esperadas.Any(e => e.obrigatoria && !mapa.ContainsKey(e.nome)))
        {
            res.Abortar = true;
            return null;
        }
        return mapa;
    }

    private static string Texto_(IXLRow linha, int coluna)
        => (linha.Cell(coluna).GetFormattedString() ?? "").Replace('\n', ' ').Replace('\r', ' ').Trim();
}
