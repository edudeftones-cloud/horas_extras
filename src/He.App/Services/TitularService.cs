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
        {
            // Matrícula é identificador direto: nunca ambíguo.
            var c = chapa.Trim();
            var nomes = await db.Lancamentos.Where(l => l.Chapa == c).Select(l => l.Nome).Distinct().ToListAsync(ct);
            var existe = nomes.Count > 0
                || await db.FolhaLancamentos.AnyAsync(l => l.Chapa == c, ct)
                || await db.DivergenciaLancamentos.AnyAsync(l => l.Chapa == c, ct);

            // O vínculo AD também precisa ser achado pela via matrícula. Sem isto, anonimizar
            // por chapa deixava DisplayNameAD/ObjectSid/SAM intactos — a pessoa seguia
            // totalmente identificada — e o export por chapa saía sem as seções de vínculo,
            // evento de acesso e auditoria, violando o direito de acesso.
            var normDaChapa = nomes.Select(Texto.Norm).Where(n => n.Length > 0)
                .Distinct(StringComparer.Ordinal).ToList();
            var vinculosDaChapa = normDaChapa.Count == 0
                ? new List<Vinculo>()
                : await db.Vinculos.Where(v => normDaChapa.Contains(v.NormNome))
                    .OrderBy(v => v.Id).ToListAsync(ct);

            return new ResolucaoTitular(existe ? new List<string> { c } : new List<string>(),
                vinculosDaChapa, Ambiguo: false);
        }

        if (string.IsNullOrWhiteSpace(sam))
            return new ResolucaoTitular(new List<string>(), new List<Vinculo>(), Ambiguo: false);

        var s = sam.Trim();
        var vinculos = await db.Vinculos.Where(v => v.SamAccountName == s).OrderBy(v => v.Id).ToListAsync(ct);
        if (vinculos.Count == 0)
            return new ResolucaoTitular(new List<string>(), vinculos, Ambiguo: false);

        var norm = vinculos[0].NormNome;

        // Texto.Norm não é traduzível para SQL, então a normalização acontece em memória.
        // Projeta só (Chapa, Nome) distintos — não as entidades — para não carregar a tabela.
        var pares = await db.Lancamentos
            .Where(l => l.Nome != "" && l.Chapa != "")
            .Select(l => new { l.Chapa, l.Nome })
            .Distinct()
            .ToListAsync(ct);

        var chapas = pares
            .Where(x => Texto.Norm(x.Nome) == norm)
            .Select(x => x.Chapa)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(x => x, StringComparer.Ordinal)
            .ToList();

        return new ResolucaoTitular(chapas, vinculos, Ambiguo: chapas.Count > 1);
    }
}
