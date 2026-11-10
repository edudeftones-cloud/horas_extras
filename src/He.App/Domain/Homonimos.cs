namespace He.App.Domain;

/// Homônimos na BASE do RH: mesmo nome com 2+ chapas distintas (ex.: a mesma pessoa com função
/// interina). Só alerta: nunca bloqueia nem altera Excluido ou escopo.
public static class Homonimos
{
    public static IReadOnlyDictionary<string, IReadOnlyList<Titular>> Agrupar(IEnumerable<Titular> titulares)
        => titulares
            .GroupBy(t => t.NormNome, StringComparer.Ordinal)
            .Where(g => g.Select(t => Texto.ChaveChapa(t.Chapa))
                .Where(c => c.Length > 0)
                .Distinct(StringComparer.Ordinal)
                .Count() >= 2)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<Titular>)g.ToList(), StringComparer.Ordinal);
}
