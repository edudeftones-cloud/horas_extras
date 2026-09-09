namespace He.App.Domain;

public static class EscopoService
{
    public static HashSet<string> SecoesDe(IEnumerable<SecaoDados> secoes, string pessoaNorm)
    {
        var set = new HashSet<string>();
        foreach (var s in secoes)
            if (s.NormSupervisor == pessoaNorm || s.NormGerencia == pessoaNorm || s.NormDiretoria == pessoaNorm)
                set.Add(s.NormDescricao);
        return set;
    }
}
