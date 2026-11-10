using He.App.Data;
using He.App.Domain;
using Microsoft.EntityFrameworkCore;

namespace He.App.Services;

public sealed class PessoaCatalogo
{
    public string NormNome { get; init; } = "";
    public string Nome { get; init; } = "";
    public List<string> Niveis { get; init; } = new();
    public string? Area { get; init; }
    public HashSet<string> Secoes { get; init; } = new(StringComparer.Ordinal);
    public int NumeroSecoes => Secoes.Count;
}

public sealed class CompetenciaResumoDto
{
    public int Id { get; set; }
    public string Nome { get; set; } = "";
    public DateOnly PeriodoInicio { get; set; }
    public DateOnly PeriodoFim { get; set; }
}

public sealed class JanelaDisponibilidadeDto
{
    public DateTime ImportadaEm { get; set; }
    public bool Ativa { get; set; }
}

public sealed class RelatorioLinhaDto
{
    public string Pessoa { get; set; } = "";
    public string NormNome { get; set; } = "";
    public List<string> Niveis { get; set; } = new();
    public int NumeroSecoes { get; set; }
    public int ExtrasMinutosNaArea { get; set; }
    public string? Vinculo { get; set; }
    public int Sessoes { get; set; }
    public int Eventos { get; set; }
    public int Tentativas { get; set; }
    public double MinutosTotal { get; set; }
    public DateTime? PrimeiroAcesso { get; set; }
    public DateTime? UltimoAcesso { get; set; }
    public string Status { get; set; } = "";
}

public sealed class RelatorioDto
{
    public CompetenciaResumoDto Competencia { get; set; } = new();
    public JanelaDisponibilidadeDto JanelaDisponibilidade { get; set; } = new();
    public List<RelatorioLinhaDto> Linhas { get; set; } = new();
}

/// Catálogo e relatório por gestor (spec §9). Linhas = pessoas-líder derivadas das
/// `Secao` da competência; status da matriz com critério de "acessou" do Sessao.
public sealed class RelatorioService(HeStore store, AcessoStore acessos, AcessoService acesso)
{
    /// Pessoas-líder (DISTINCT de NormSupervisor/NormGerencia/NormDiretoria não vazios)
    /// com níveis, seções lideradas e rótulo de área — compartilhado com /api/admin/pessoas.
    public static List<PessoaCatalogo> CatalogoDe(IEnumerable<Secao> secoes)
    {
        var lista = secoes.ToList();
        var pessoas = lista
            .SelectMany(s => new[] { s.NormSupervisor, s.NormGerencia, s.NormDiretoria })
            .Where(n => n.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToList();

        var res = new List<PessoaCatalogo>(pessoas.Count);
        foreach (var pessoa in pessoas)
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            var sup = false; var ger = false; var dir = false;
            foreach (var s in lista)
            {
                if (s.NormDiretoria == pessoa) { dir = true; set.Add(s.NormDescricao); }
                if (s.NormGerencia == pessoa) { ger = true; set.Add(s.NormDescricao); }
                if (s.NormSupervisor == pessoa) { sup = true; set.Add(s.NormDescricao); }
            }

            // Display/área priorizam o nível mais alto (Diretoria → Gerência → Supervisão),
            // mesmo critério do rótulo de escopo do painel.
            string? nome = null; string? area = null;
            if (dir)
            {
                var s = lista.First(x => x.NormDiretoria == pessoa);
                nome = s.Diretoria; area = "Diretoria — " + s.Diretoria;
            }
            else if (ger)
            {
                var s = lista.First(x => x.NormGerencia == pessoa);
                nome = s.Gerencia; area = "Gerência — " + s.Gerencia;
            }
            else if (sup)
            {
                var s = lista.First(x => x.NormSupervisor == pessoa);
                nome = s.Supervisor; area = "Supervisão — " + s.Supervisor;
            }

            var niveis = new List<string>(3);
            if (dir) niveis.Add("Diretor(a)");
            if (ger) niveis.Add("Gerente");
            if (sup) niveis.Add("Supervisor(a)");

            res.Add(new PessoaCatalogo
            {
                NormNome = pessoa,
                Nome = nome ?? pessoa,
                Niveis = niveis,
                Area = area,
                Secoes = set
            });
        }
        return res;
    }

    public async Task<RelatorioDto?> MontarAsync(int competenciaId)
    {
        var comp = await store.PorIdAsync(competenciaId);
        if (comp is null) return null;

        var secoes = await store.SecoesDa(competenciaId).ToListAsync();
        var lancamentos = await store.LancamentosDa(competenciaId).ToListAsync();
        var eventosComp = await store.EventosDa(competenciaId).ToListAsync();
        var vinculos = await store.ListarVinculosAsync();
        var tentativas = await store.EventosLoginDesdeAsync(comp.ImportadaEm);

        var catalogo = CatalogoComAcessos(secoes, await acessos.FontesAsync(), acesso.Hoje());
        var vinculoPorNorm = vinculos
            .Where(v => v.NormNome.Length > 0)
            .GroupBy(v => v.NormNome, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var tentPorSam = tentativas
            .GroupBy(e => e.SamAccountName, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);

        var minutosPorSecao = lancamentos
            .GroupBy(l => l.SecaoId)
            .ToDictionary(g => g.Key, g => g.Sum(l => l.Minutos));

        var linhas = new List<RelatorioLinhaDto>(catalogo.Count);
        foreach (var pessoa in catalogo)
        {
            vinculoPorNorm.TryGetValue(pessoa.NormNome, out var v);

            // Eventos são resolvidos pelo sam do vínculo; sem vínculo não há como atribuí-los.
            var eventosUsuario = v is null
                ? new List<EventoAcesso>()
                : eventosComp
                    .Where(e => string.Equals(e.SamAccountName, v.SamAccountName, StringComparison.OrdinalIgnoreCase))
                    .ToList();

            var sessoes = Sessao.Montar(eventosUsuario.Select(e => new EventoLinha
            {
                Utc = e.Utc,
                Sam = e.SamAccountName,
                Tipo = e.Tipo
            }));

            var acessou = Sessao.Acessou(sessoes);

            // Extras nas seções lideradas (NormDescricao do catálogo ⇒ SecaoId da competência).
            var extras = 0;
            foreach (var s in secoes)
                if (pessoa.Secoes.Contains(s.NormDescricao) && minutosPorSecao.TryGetValue(s.Id, out var min))
                    extras += min;

            // tentativa NÃO colapsa em acesso: coluna separada; status só pela sessão.
            var tent = v is null ? 0 : tentPorSam.GetValueOrDefault(v.SamAccountName, 0);

            linhas.Add(new RelatorioLinhaDto
            {
                Pessoa = pessoa.Nome,
                NormNome = pessoa.NormNome,
                Niveis = pessoa.Niveis,
                NumeroSecoes = pessoa.NumeroSecoes,
                ExtrasMinutosNaArea = extras,
                Vinculo = v?.SamAccountName,
                Sessoes = sessoes.Count,
                Eventos = sessoes.Sum(s => s.Eventos),
                Tentativas = tent,
                MinutosTotal = Math.Round(sessoes.Sum(s => s.Minutos), 1),
                PrimeiroAcesso = sessoes.Count > 0 ? sessoes.Min(s => s.Inicio) : null,
                UltimoAcesso = sessoes.Count > 0 ? sessoes.Max(s => s.Fim) : null,
                Status = v is null ? "Sem vínculo AD" : acessou ? "Acessou" : "Não acessou"
            });
        }

        // Spec §9: quem não acessou (e tentou) sai primeiro; resto em ordem alfabética.
        return new RelatorioDto
        {
            Competencia = new CompetenciaResumoDto
            {
                Id = comp.Id,
                Nome = comp.Nome,
                PeriodoInicio = comp.PeriodoInicio,
                PeriodoFim = comp.PeriodoFim
            },
            JanelaDisponibilidade = new JanelaDisponibilidadeDto { ImportadaEm = comp.ImportadaEm, Ativa = comp.Ativa },
            Linhas = linhas
                .OrderBy(l => OrdemDe(l))
                .ThenByDescending(l => l.Tentativas)
                .ThenBy(l => l.NormNome, StringComparer.Ordinal)
                .ToList()
        };
    }

    /// Catálogo do mapa mensal + titulares da base do RH + acessos temporários vigentes. As
    /// seções de cada pessoa = seções da competência dentro do escopo efetivo (mesma regra do
    /// painel), então extras e nº de seções batem com o que a pessoa enxerga.
    internal static List<PessoaCatalogo> CatalogoComAcessos(List<Secao> secoes, FontesEscopo fontes, DateOnly hoje)
    {
        var dados = secoes.Select(AcessoService.SecaoDadosDe).ToList();
        var porNorm = CatalogoDe(secoes).ToDictionary(p => p.NormNome, StringComparer.Ordinal);
        var titulares = fontes.Titulares.Where(t => !t.Excluido).ToList();
        var temporarios = fontes.Acessos.Where(a => a.Vigente(hoje)).ToList();
        var extras = titulares.Select(t => (t.NormNome, t.Nome))
            .Concat(temporarios.Select(a => (a.NormNome, a.Nome)))
            .Select(x => x.NormNome).Distinct(StringComparer.Ordinal);

        foreach (var norm in porNorm.Keys.Union(extras, StringComparer.Ordinal).ToList())
        {
            var escopo = EscopoService.Calcular(dados, norm, fontes, hoje);
            var set = secoes.Where(s => escopo.Contem(s.NormDescricao)).Select(s => s.NormDescricao)
                .ToHashSet(StringComparer.Ordinal);
            porNorm.TryGetValue(norm, out var doMapa);
            var niveis = new List<string>(doMapa?.Niveis ?? new List<string>());
            if (titulares.Any(t => t.NormNome == norm)) niveis.Add("Titular (RH)");
            if (temporarios.Any(a => a.NormNome == norm)) niveis.Add("Temporário");
            porNorm[norm] = new PessoaCatalogo
            {
                NormNome = norm,
                Nome = doMapa?.Nome
                       ?? titulares.FirstOrDefault(t => t.NormNome == norm)?.Nome
                       ?? temporarios.First(a => a.NormNome == norm).Nome,
                Niveis = niveis,
                Area = doMapa?.Area ?? escopo.Rotulo,
                Secoes = set
            };
        }
        return porNorm.Values.OrderBy(p => p.NormNome, StringComparer.Ordinal).ToList();
    }

    private static int OrdemDe(RelatorioLinhaDto l) => l.Status switch
    {
        "Não acessou" => 0,
        "Acessou" => 1,
        _ => 2 // "Sem vínculo AD"
    };
}
