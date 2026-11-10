using He.App.Data;
using He.App.Domain;
using Microsoft.EntityFrameworkCore;

namespace He.App.Services;

/// Resultado da resolução de um titular de dados pessoais.
///
/// `Ambiguo` é o caso que importa: o vínculo AD guarda o NOME normalizado, não a matrícula,
/// então resolver por `sam` significa casar nome. Dois colaboradores homônimos caem no mesmo
/// `NormNome` e o sistema não tem como distinguir "mesma pessoa com duas matrículas"
/// (recontratação, dois contratos) de "duas pessoas com o mesmo nome".
///
/// Tratar esse caso como se fosse uma pessoa só seria: no export, entregar o histórico de B
/// a quem pediu o de A; na anonimização, alterar irreversivelmente o registro de B. Por isso
/// a ambiguidade é devolvida ao chamador, para que ele exija desambiguação por matrícula.
public sealed record ResolucaoTitular(
    List<string> Chapas,
    List<Vinculo> Vinculos,
    bool Ambiguo)
{
    public bool Existe => Vinculos.Count > 0 || Chapas.Count > 0;
}

/// Resolve quem é o titular a partir de `sam` (conta AD) ou `chapa` (matrícula).
/// Centralizado porque export e anonimização precisam da MESMA resolução — se divergirem,
/// o operador anonimiza um conjunto de registros diferente do que acabou de exportar.
public sealed class TitularService(AppDbContext db)
{
    public async Task<ResolucaoTitular> ResolverAsync(string? sam, string? chapa, CancellationToken ct = default)
    {
        if (!string.IsNullOrWhiteSpace(chapa))
            return await ResolverPorChapaAsync(chapa.Trim(), ct);

        if (string.IsNullOrWhiteSpace(sam))
            return new ResolucaoTitular(new List<string>(), new List<Vinculo>(), Ambiguo: false);

        return await ResolverPorSamAsync(sam.Trim(), ct);
    }

    // Matrícula é identificador direto: nunca ambígua. Todas as grafias gravadas da mesma
    // chave (ex.: "021975" e "21975") são a mesma pessoa e entram no resultado.
    private async Task<ResolucaoTitular> ResolverPorChapaAsync(string c, CancellationToken ct)
    {
        var grafias = await GrafiasDaChaveAsync(new HashSet<string>(StringComparer.Ordinal) { Texto.ChaveChapa(c) }, ct);

        // Nomes das três tabelas (não só dos lançamentos): pessoa que só aparece na folha ou só
        // nas divergências também precisa ter o vínculo AD achado pela matrícula.
        var normDaChapa = grafias.Count == 0
            ? new List<string>()
            : (await ParesChapaNomeAsync(ct))
                .Where(x => grafias.Contains(x.Chapa, StringComparer.Ordinal))
                .Select(x => Texto.Norm(x.Nome)).Where(n => n.Length > 0)
                .Distinct(StringComparer.Ordinal).ToList();

        // O vínculo AD também precisa ser achado pela via matrícula. Sem isto, anonimizar
        // por chapa deixava DisplayNameAD/ObjectSid/SAM intactos — a pessoa seguia
        // totalmente identificada — e o export por chapa saía sem as seções de vínculo,
        // evento de acesso e auditoria, violando o direito de acesso.
        var vinculosDaChapa = normDaChapa.Count == 0
            ? new List<Vinculo>()
            : await db.Vinculos.Where(v => normDaChapa.Contains(v.NormNome))
                .OrderBy(v => v.Id).ToListAsync(ct);

        return new ResolucaoTitular(grafias, vinculosDaChapa, Ambiguo: false);
    }

    private async Task<ResolucaoTitular> ResolverPorSamAsync(string s, CancellationToken ct)
    {
        var vinculos = await db.Vinculos.Where(v => v.SamAccountName == s).OrderBy(v => v.Id).ToListAsync(ct);
        if (vinculos.Count == 0)
            return new ResolucaoTitular(new List<string>(), vinculos, Ambiguo: false);

        var norm = vinculos[0].NormNome;

        // Texto.Norm não é traduzível para SQL, então a normalização acontece em memória.
        // Projeta só (Chapa, Nome) distintos — não as entidades — para não carregar a tabela.
        var pares = await ParesChapaNomeAsync(ct);

        var chapasDoNome = pares
            .Where(x => Texto.Norm(x.Nome) == norm)
            .Select(x => x.Chapa)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        // Ambiguidade conta pessoas (chaves distintas), não grafias: "021975" e "21975"
        // são uma pessoa só.
        var chaves = chapasDoNome.Select(Texto.ChaveChapa).Where(k => k.Length > 0)
            .ToHashSet(StringComparer.Ordinal);
        var grafias = await GrafiasDaChaveAsync(chaves, ct);

        return new ResolucaoTitular(grafias, vinculos, Ambiguo: chaves.Count > 1);
    }

    /// Pares (Chapa, Nome) distintos das três tabelas de lançamento. Titular só com folha ou
    /// só com divergência também precisa ser achado pelo nome do vínculo AD.
    private async Task<List<(string Chapa, string Nome)>> ParesChapaNomeAsync(CancellationToken ct)
    {
        var extras = await db.Lancamentos
            .Where(l => l.Nome != "" && l.Chapa != "")
            .Select(l => new { l.Chapa, l.Nome }).Distinct().ToListAsync(ct);
        var folha = await db.FolhaLancamentos
            .Where(l => l.Nome != "" && l.Chapa != "")
            .Select(l => new { l.Chapa, l.Nome }).Distinct().ToListAsync(ct);
        var divs = await db.DivergenciaLancamentos
            .Where(l => l.Nome != "" && l.Chapa != "")
            .Select(l => new { l.Chapa, l.Nome }).Distinct().ToListAsync(ct);

        return extras.Concat(folha).Concat(divs)
            .Select(x => (x.Chapa, x.Nome))
            .Distinct()
            .ToList();
    }

    /// Todas as grafias gravadas (Lancamentos, FolhaLancamentos, DivergenciaLancamentos) cuja
    /// ChaveChapa está em `chaves`. Consulta distinta nas três tabelas; comparação em memória
    /// porque ChaveChapa não é traduzível para SQL.
    private async Task<List<string>> GrafiasDaChaveAsync(ISet<string> chaves, CancellationToken ct)
    {
        if (chaves.Count == 0) return new List<string>();

        var gravadas = await db.Lancamentos.Select(l => l.Chapa)
            .Union(db.FolhaLancamentos.Select(l => l.Chapa))
            .Union(db.DivergenciaLancamentos.Select(l => l.Chapa))
            .ToListAsync(ct);

        return gravadas
            .Where(g => chaves.Contains(Texto.ChaveChapa(g)))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(x => x, StringComparer.Ordinal)
            .ToList();
    }
}
