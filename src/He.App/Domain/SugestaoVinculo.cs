using He.App.Identity;

namespace He.App.Domain;

public sealed record Sugestao(string Status, AdCandidato? Sugerido, IReadOnlyList<AdCandidato> Candidatos);

/// Sugere a conta AD de uma pessoa pelo nome, comparando sem acento/caixa. Só o casamento
/// exato e único é pré-selecionado; o resto exige escolha do admin (nunca vincula sozinho).
public static class SugestaoVinculo
{
    public const int MaxCandidatos = 8;
    private static readonly HashSet<string> Particulas = new(StringComparer.Ordinal) { "DE", "DA", "DO", "DOS", "DAS", "E" };

    public static Sugestao Classificar(string nome, IEnumerable<AdCandidato> usuarios)
    {
        var alvo = Texto.Norm(nome);
        var tokens = Tokens(alvo);
        if (tokens.Count == 0) return new Sugestao("nenhum", null, Array.Empty<AdCandidato>());

        var primeiro = tokens[0];
        var ultimo = tokens[^1];
        var exatos = new List<AdCandidato>();
        var parciais = new List<AdCandidato>();
        foreach (var u in usuarios)
        {
            var n = Texto.Norm(u.DisplayName);
            if (n.Length == 0) continue;
            if (n == alvo) { exatos.Add(u); continue; }
            var t = Tokens(n);
            if (t.Count > 0 && t[0] == primeiro && t.Contains(ultimo)) parciais.Add(u);
        }

        var candidatos = exatos.Concat(parciais).Take(MaxCandidatos).ToList();
        if (exatos.Count == 1) return new Sugestao("exato", exatos[0], candidatos);
        if (candidatos.Count == 0) return new Sugestao("nenhum", null, candidatos);
        if (candidatos.Count == 1) return new Sugestao("parcial", null, candidatos);
        return new Sugestao("multiplo", null, candidatos);
    }

    private static List<string> Tokens(string norm)
        => norm.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(t => !Particulas.Contains(t)).ToList();
}
