using He.App.Data;
using He.App.Domain;
using Microsoft.EntityFrameworkCore;

namespace He.App.Services;

/// Agrega a folha (por competência) para a aba "Evolução Mensal": total para auditor,
/// restrito à própria hierarquia (diretoria/gerência/supervisão) para gestor.
public sealed class EvolucaoService(HeStore store)
{
    public async Task<object?> MontarAsync(IReadOnlyCollection<int>? competenciaIds,
        string? dir, string? ger, string? sup, string? escopoPessoaNorm = null,
        EscopoPessoa? escopo = null)
    {
        var todas = await store.ListarFolhaCompetenciasAsync();
        if (todas.Count == 0) return null;

        var selecionadas = competenciaIds is { Count: > 0 }
            ? todas.Where(c => competenciaIds.Contains(c.Id)).ToList()
            : todas;
        if (selecionadas.Count == 0) return null;

        var ids = selecionadas.Select(c => c.Id).ToList();
        var baseRows = await store.FolhaLancamentosDe(ids).ToListAsync();

        // Gestor (não-auditor): restringe à própria hierarquia antes de tudo — nunca confia
        // em dir/ger/sup vindos da query, senão um gestor poderia enxergar outra área só
        // trocando o parâmetro. Escopo = hierarquia por nome da própria linha da folha
        // (supervisor/gerência/diretoria) OU seção dentro do escopo de titular/acesso manual.
        if (escopoPessoaNorm is { Length: > 0 })
        {
            baseRows = baseRows.Where(l =>
                l.NormSupervisor == escopoPessoaNorm
                || l.NormGerencia == escopoPessoaNorm
                || l.NormDiretoria == escopoPessoaNorm
                || (escopo is not null && escopo.Contem(l.NormSecao))).ToList();
        }

        // Opções dos filtros vêm do recorte por competência+escopo (não do filtro atual),
        // para que as opções não desapareçam ao filtrar.
        var diretorias = Distintos(baseRows.Select(l => l.Diretoria));
        var gerencias = Distintos(baseRows.Select(l => l.Gerencia));
        var supervisoes = Distintos(baseRows.Select(l => l.Supervisor));

        var rows = baseRows;
        if (!string.IsNullOrWhiteSpace(dir)) { var n = Texto.Norm(dir); rows = rows.Where(l => l.NormDiretoria == n).ToList(); }
        if (!string.IsNullOrWhiteSpace(ger)) { var n = Texto.Norm(ger); rows = rows.Where(l => l.NormGerencia == n).ToList(); }
        if (!string.IsNullOrWhiteSpace(sup)) { var n = Texto.Norm(sup); rows = rows.Where(l => l.NormSupervisor == n).ToList(); }

        var compPorId = selecionadas.ToDictionary(c => c.Id, c => c.Nome);
        var ordem = selecionadas.OrderBy(c => c.Ano).ThenBy(c => c.Mes).Select(c => c.Id).ToList();

        var meses = ordem.Select(id =>
        {
            var g = rows.Where(l => l.FolhaCompetenciaId == id).ToList();
            return new
            {
                nome = compPorId[id],
                valor = g.Sum(l => l.Valor),
                custoDsr = g.Where(l => l.Evento == "DSR").Sum(l => l.Valor),
                horas = g.Sum(l => l.Horas),
                colaboradores = g.Select(l => Texto.ChaveChapa(l.Chapa)).Where(c => c != "").Distinct(StringComparer.Ordinal).Count(),
            };
        }).ToList();

        var colaboradores = rows.Select(l => Texto.ChaveChapa(l.Chapa)).Where(c => c != "").Distinct(StringComparer.Ordinal).Count();

        var kpis = new
        {
            valor = rows.Sum(l => l.Valor),
            custoDsr = rows.Where(l => l.Evento == "DSR").Sum(l => l.Valor),
            horas = rows.Sum(l => l.Horas),
            colaboradores,
        };

        var eventos = rows
            .GroupBy(l => l.Evento)
            .Select(g => new { evento = g.Key, horas = g.Sum(l => l.Horas), valor = g.Sum(l => l.Valor) })
            .OrderByDescending(x => x.valor)
            .ToList();

        var topSecoes = rows
            .GroupBy(l => l.NormSecao)
            .Select(g => new
            {
                secao = g.First().Secao,
                diretoria = g.First().Diretoria,
                horas = g.Sum(l => l.Horas),
                valor = g.Sum(l => l.Valor),
                colaboradores = g.Select(l => Texto.ChaveChapa(l.Chapa)).Where(c => c != "").Distinct(StringComparer.Ordinal).Count(),
            })
            .OrderByDescending(x => x.valor)
            .Take(20)
            .ToList();

        // Agrupa pela chave (021975 e 21975 são a mesma pessoa), mas exibe a grafia gravada
        // mais recente: o valor gravado não muda, só a comparação é normalizada.
        var porChapa = rows
            .GroupBy(l => Texto.ChaveChapa(l.Chapa))
            .Where(g => g.Key != "")
            .Select(g => new
            {
                chapa = g.OrderByDescending(l => l.FolhaCompetenciaId).First().Chapa,
                nome = g.OrderByDescending(l => l.FolhaCompetenciaId).First().Nome,
                funcao = g.OrderByDescending(l => l.FolhaCompetenciaId).First().Funcao,
                secao = g.OrderByDescending(l => l.FolhaCompetenciaId).First().Secao,
                diretoria = g.OrderByDescending(l => l.FolhaCompetenciaId).First().Diretoria,
                horas = g.Sum(l => l.Horas),
                valor = g.Sum(l => l.Valor),
            })
            .OrderByDescending(x => x.valor)
            .ToList();

        var porDiretoria = rows
            .GroupBy(l => l.NormDiretoria)
            .Where(g => g.Key != "")
            .Select(g => new
            {
                diretoria = g.First().Diretoria,
                meses = ordem.Select(id =>
                {
                    var m = g.Where(l => l.FolhaCompetenciaId == id).ToList();
                    return new { nome = compPorId[id], valor = m.Sum(l => l.Valor), horas = m.Sum(l => l.Horas) };
                }).ToList(),
                valor = g.Sum(l => l.Valor),
                horas = g.Sum(l => l.Horas),
            })
            .OrderByDescending(x => x.valor)
            .ToList();

        return new
        {
            competencias = todas.Select(c => new { c.Id, c.Nome }),
            selecionadas = ordem.Select(id => compPorId[id]).ToList(),
            filtros = new { diretorias, gerencias, supervisoes },
            kpis,
            meses,
            eventos,
            topSecoes,
            colaboradores = porChapa,
            topColaboradores = porChapa.Take(15).ToList(),
            porDiretoria,
        };
    }

    private static List<string> Distintos(IEnumerable<string> valores)
        => valores.Where(v => !string.IsNullOrWhiteSpace(v))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(v => v, StringComparer.Create(System.Globalization.CultureInfo.GetCultureInfo("pt-BR"), true))
            .ToList();
}
