using System.Text.RegularExpressions;

namespace He.App.Domain;

/// Escopo efetivo de uma pessoa: união do mapa mensal (Supervisor/Gerência/Diretoria),
/// do titular de função de confiança (seção + subordinadas) e dos acessos manuais vigentes.
public sealed class EscopoPessoa
{
    private readonly HashSet<string> _chaves;

    public EscopoPessoa(IEnumerable<string> normSecoes, string? rotulo)
    {
        _chaves = normSecoes.Select(EscopoService.Chave).Where(c => c.Length > 0).ToHashSet(StringComparer.Ordinal);
        Rotulo = rotulo;
    }

    public string? Rotulo { get; }
    public bool TemAcesso => _chaves.Count > 0;

    /// Compara pela chave da seção (normalizada, espaços/quebras de linha colapsados), para que
    /// a descrição da BASE do RH case com a da competência, da folha e das divergências.
    public bool Contem(string? secao) => _chaves.Contains(EscopoService.Chave(secao));
}

public static class EscopoService
{
    private static readonly Regex Espacos = new(@"\s+", RegexOptions.Compiled);

    public static string Chave(string? secao) => Texto.Norm(Espacos.Replace(secao ?? "", " "));

    public static HashSet<string> SecoesDe(IEnumerable<SecaoDados> secoes, string pessoaNorm)
    {
        var set = new HashSet<string>();
        if (string.IsNullOrWhiteSpace(pessoaNorm)) return set; // nome vazio nunca concede escopo
        foreach (var s in secoes)
            if (s.NormSupervisor == pessoaNorm || s.NormGerencia == pessoaNorm || s.NormDiretoria == pessoaNorm)
                set.Add(s.NormDescricao);
        return set;
    }

    public static EscopoPessoa Calcular(IEnumerable<SecaoDados> secoesCompetencia, string pessoaNorm,
        FontesEscopo fontes, DateOnly hoje)
    {
        if (string.IsNullOrWhiteSpace(pessoaNorm)) return new EscopoPessoa(Array.Empty<string>(), null); // fail-closed
        var lista = secoesCompetencia.ToList();
        var normSecoes = new List<string>(SecoesDe(lista, pessoaNorm));

        var titulares = fontes.Titulares.Where(t => !t.Excluido && t.NormNome == pessoaNorm).ToList();
        foreach (var t in titulares)
            normSecoes.AddRange(HierarquiaSecao.Descendentes(fontes.SecoesBase, t.CodigoSecao).Select(s => s.NormDescricao));

        var acessos = fontes.Acessos.Where(a => a.NormNome == pessoaNorm && a.Vigente(hoje)).ToList();
        foreach (var a in acessos)
            normSecoes.AddRange(SecoesDoAcesso(a, fontes.SecoesBase));

        var rotulo = RotuloMapa(lista, pessoaNorm)
                     ?? titulares.Select(t => t.Funcao + " — " + t.DescricaoSecao.Trim()).FirstOrDefault()
                     ?? RotuloAcesso(acessos);
        return new EscopoPessoa(normSecoes, rotulo);
    }

    /// Seções que um acesso manual concede: as informadas e, com "incluir subordinadas", as que
    /// estão abaixo delas na base do RH. Fonte única para o escopo real e para a aba Gestores.
    public static IEnumerable<string> SecoesDoAcesso(AcessoManual acesso, IEnumerable<SecaoBase> secoesBase)
    {
        var baseLista = secoesBase as IReadOnlyCollection<SecaoBase> ?? secoesBase.ToList();
        foreach (var secao in acesso.ListaSecoes())
        {
            yield return secao;
            if (!acesso.IncluiSubordinadas) continue;
            var chave = Chave(secao);
            var naBase = baseLista.FirstOrDefault(b => Chave(b.NormDescricao) == chave);
            if (naBase is null) continue;
            foreach (var s in HierarquiaSecao.Descendentes(baseLista, naBase.Codigo))
                yield return s.NormDescricao;
        }
    }

    // Prioriza o nível mais alto (Diretoria → Gerência → Supervisão), como já fazia o painel.
    public static string? RotuloMapa(IReadOnlyList<SecaoDados> secoes, string pessoaNorm)
    {
        foreach (var s in secoes)
            if (s.NormDiretoria == pessoaNorm) return "Diretoria — " + s.Diretoria;
        foreach (var s in secoes)
            if (s.NormGerencia == pessoaNorm) return "Gerência — " + s.Gerencia;
        foreach (var s in secoes)
            if (s.NormSupervisor == pessoaNorm) return "Supervisão — " + s.Supervisor;
        return null;
    }

    private static string? RotuloAcesso(List<AcessoManual> acessos)
    {
        if (acessos.Count == 0) return null;
        var fim = acessos.Any(a => a.ValidoAte is null) ? null : acessos.Max(a => a.ValidoAte);
        return fim is null ? "Acesso temporário" : "Acesso temporário até " + fim.Value.ToString("dd/MM/yyyy");
    }
}
