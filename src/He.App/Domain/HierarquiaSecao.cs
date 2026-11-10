namespace He.App.Domain;

/// Hierarquia de seções pelo código do RH (7 segmentos, ex.: 16.0.1.02.02.01.00).
/// O prefixo de uma seção é o código sem os segmentos finais "00"; uma seção está sob
/// outra quando o código é igual ou começa com "prefixo." (casamento por segmento inteiro).
public static class HierarquiaSecao
{
    public static string Prefixo(string codigo)
    {
        var partes = (codigo ?? "").Trim().Split('.').ToList();
        while (partes.Count > 1 && partes[^1] == "00")
            partes.RemoveAt(partes.Count - 1);
        return string.Join('.', partes);
    }

    public static bool EstaSob(string codigoChefia, string codigoOutra)
    {
        var chefia = (codigoChefia ?? "").Trim();
        var outra = (codigoOutra ?? "").Trim();
        if (chefia.Length == 0 || outra.Length == 0) return false;
        if (outra == chefia) return true;
        return outra.StartsWith(Prefixo(chefia) + ".", StringComparison.Ordinal);
    }

    public static IEnumerable<SecaoBase> Descendentes(IEnumerable<SecaoBase> baseSecoes, string codigoChefia)
    {
        var codigo = (codigoChefia ?? "").Trim();
        var lista = baseSecoes.ToList();
        // Código fora do catálogo não concede nada (fail-closed), mesmo que o prefixo case algo.
        if (!lista.Any(s => s.Codigo == codigo)) return Enumerable.Empty<SecaoBase>();
        return lista.Where(s => EstaSob(codigo, s.Codigo));
    }
}
