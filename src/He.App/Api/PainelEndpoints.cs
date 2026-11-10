using System.Globalization;
using He.App.Data;
using He.App.Domain;
using He.App.Identity;
using He.App.Services;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace He.App.Api;

public sealed record AuditDto(string Tipo, string? Pagina, string? Recorte);

public static class PainelEndpoints
{
    private static readonly HashSet<string> TiposValidos =
        new(StringComparer.OrdinalIgnoreCase) { "heartbeat", "tab", "filter", "view" };
    private static readonly TimeSpan ThrottleAudit = TimeSpan.FromSeconds(5);

    public static void Map(WebApplication app)
    {
        app.MapGet("/api/me", async (ICurrentUser cu, HeStore store, AcessoService acesso, IAuthorizationService authz,
                IConfiguration cfg, HttpContext ctx) =>
            {
                ctx.Response.Headers.CacheControl = "no-store";

                // Papel pelo revalidador (policy Auditor), não pelo claim: elimina divergência
                // com o handler de autorização (auditor de bootstrap também vê admin).
                var ehAuditor = (await authz.AuthorizeAsync(ctx.User, "Auditor")).Succeeded;
                var vinculo = ehAuditor ? null : await store.PorSidAsync(cu.Sid);
                var ativa = await store.AtivaAsync();

                // Vínculo sem nenhuma fonte de escopo (ex.: acesso temporário expirado ou
                // revogado) equivale a sem vínculo: nada a ver.
                string? area = null;
                var papel = ehAuditor ? "auditor" : "semVinculo";
                if (!ehAuditor && vinculo is not null)
                {
                    var escopo = await acesso.EscopoAsync(vinculo.NormNome, ativa?.Id);
                    area = escopo.Rotulo;
                    if (escopo.TemAcesso) papel = "gestor";
                }

                return Results.Ok(new
                {
                    sam = cu.Sam,
                    displayName = cu.DisplayName,
                    papel,
                    area,
                    competencia = ativa is null
                        ? null
                        : new { ativa.Nome, ativa.PeriodoInicio, ativa.PeriodoFim },
                    contatoRh = cfg["App:ContatoRh"] ?? ""
                });
            });

        app.MapGet("/api/painel/competencias", async (HttpContext ctx, HeStore store) =>
            {
                ctx.Response.Headers.CacheControl = "no-store";
                var lista = await store.ListarAsync();
                return Results.Ok(lista.Select(c => new
                {
                    c.Id,
                    c.Nome,
                    c.PeriodoInicio,
                    c.PeriodoFim,
                    c.Ativa
                }));
            });

        app.MapGet("/api/dados", async (int? competenciaId, ICurrentUser cu, HeStore store, AcessoService acesso,
                IAuthorizationService authz, HttpContext ctx) =>
            {
                ctx.Response.Headers.CacheControl = "no-store";

                // Competência selecionada no painel (default: a ativa).
                var ativa = await store.ResolverAsync(competenciaId);
                if (ativa is null)
                    return Results.Json(new { motivo = "semCompetencia" }, statusCode: 404);

                var ehAuditor = (await authz.AuthorizeAsync(ctx.User, "Auditor")).Succeeded;
                var vinculo = ehAuditor ? null : await store.PorSidAsync(cu.Sid);
                if (!ehAuditor && vinculo is null)
                    return Results.Json(new { motivo = "semVinculo" }, statusCode: 403);

                var todas = await store.SecoesDa(ativa.Id).ToListAsync();
                var dados = todas.Select(AcessoService.SecaoDadosDe).ToList();

                string? rotulo = null;
                var visiveis = new List<SecaoDados>();
                if (ehAuditor)
                {
                    visiveis = dados;
                }
                else
                {
                    var escopo = await acesso.EscopoAsync(vinculo!.NormNome, ativa.Id);
                    if (!escopo.TemAcesso)
                        return Results.Json(new { motivo = "semVinculo" }, statusCode: 403);
                    visiveis = dados.Where(s => escopo.Contem(s.NormDescricao)).ToList();
                    rotulo = escopo.Rotulo;
                }

                var visIds = todas
                    .Where(s => visiveis.Any(v => v.NormDescricao == s.NormDescricao))
                    .Select(s => s.Id)
                    .ToHashSet();

                List<Lancamento> lancs;
                if (visIds.Count == 0)
                {
                    lancs = new List<Lancamento>();
                }
                else
                {
                    lancs = await store.LancamentosDa(ativa.Id)
                        .Where(l => visIds.Contains(l.SecaoId))
                        .ToListAsync();
                }

                // Prova de servidor: "open" só é gravado ao entregar os dados a um gestor.
                if (!ehAuditor && visIds.Count > 0)
                {
                    await store.GravarEventoAsync(new EventoAcesso
                    {
                        Utc = DateTime.UtcNow,
                        SamAccountName = cu.Sam,
                        DisplayName = cu.DisplayName,
                        Tipo = "open",
                        CompetenciaId = ativa.Id
                    });
                }

                var visSecs = todas
                    .Where(s => visiveis.Any(v => v.NormDescricao == s.NormDescricao))
                    .ToList();
                return MontarPayload(ativa, visSecs, lancs, rotulo, ehAuditor);
            });

        app.MapGet("/api/evolucao", async (HttpContext ctx) =>
        {
            return Results.Json(new { erro = "Esta rota foi movida para /api/admin/evolucao" }, statusCode: 404);
        });

        app.MapGet("/api/divergencias", async (int? competenciaId, ICurrentUser cu, HeStore store,
                AcessoService acesso, IAuthorizationService authz, HttpContext ctx) =>
            {
                ctx.Response.Headers.CacheControl = "no-store";

                var ativa = await store.ResolverAsync(competenciaId);
                if (ativa is null)
                    return Results.Json(new { motivo = "semCompetencia" }, statusCode: 404);

                var divComp = await store.DivergenciaDaCompetenciaAsync(ativa.Id);
                if (divComp is null)
                    return Results.Json(new { motivo = "semDivergencias" }, statusCode: 404);

                var ehAuditor = (await authz.AuthorizeAsync(ctx.User, "Auditor")).Succeeded;
                var vinculo = ehAuditor ? null : await store.PorSidAsync(cu.Sid);
                if (!ehAuditor && vinculo is null)
                    return Results.Json(new { motivo = "semVinculo" }, statusCode: 403);

                var todas = await store.SecoesDa(ativa.Id).ToListAsync();
                var dados = todas.Select(AcessoService.SecaoDadosDe).ToList();

                HashSet<string> normVisiveis;
                string? rotulo = null;
                EscopoPessoa? escopo = null;
                if (ehAuditor)
                {
                    normVisiveis = dados.Select(s => s.NormDescricao).ToHashSet(StringComparer.Ordinal);
                }
                else
                {
                    escopo = await acesso.EscopoAsync(vinculo!.NormNome, ativa.Id);
                    if (!escopo.TemAcesso)
                        return Results.Json(new { motivo = "semVinculo" }, statusCode: 403);
                    normVisiveis = dados.Where(s => escopo.Contem(s.NormDescricao))
                        .Select(s => s.NormDescricao).ToHashSet(StringComparer.Ordinal);
                    rotulo = escopo.Rotulo;
                }

                var lancs = await store.DivergenciaLancamentosDe(divComp.Id).ToListAsync();
                if (escopo is not null)
                    lancs = lancs.Where(l => escopo.Contem(l.NormSecao)).ToList();

                return MontarDivergenciaPayload(divComp, lancs, rotulo, ehAuditor, normVisiveis);
            });

        app.MapPost("/api/audit", async (AuditDto d, ICurrentUser cu, HeStore store, IMemoryCache cache,
                HttpContext ctx, IAntiforgery af) =>
            {
                if (await AdminEndpoints.ValidarAntiforgery(af, ctx) is { } err) return err;

                if (d is null || string.IsNullOrWhiteSpace(d.Tipo) || !TiposValidos.Contains(d.Tipo))
                    return Results.Json(new { erro = "Tipo inválido." }, statusCode: 400);

                // Throttle 5 s/usuário (heartbeat é 60 s; eventos manuais são raros).
                var agora = DateTime.UtcNow;
                var chave = "audit:" + cu.Sam;
                if (cache.TryGetValue(chave, out DateTime ultimo) && agora - ultimo < ThrottleAudit)
                    return Results.StatusCode(429);

                var ativa = await store.AtivaAsync();
                await store.GravarEventoAsync(new EventoAcesso
                {
                    Utc = agora,
                    SamAccountName = cu.Sam,
                    DisplayName = cu.DisplayName,
                    Tipo = d.Tipo,
                    CompetenciaId = ativa?.Id,
                    Pagina = d.Pagina ?? "",
                    Recorte = d.Recorte ?? ""
                });
                cache.Set(chave, agora, ThrottleAudit + TimeSpan.FromMinutes(1));
                return Results.NoContent();
            });
    }

    private static object MontarPayload(Competencia comp, List<Secao> secoesVisiveis, List<Lancamento> lancs,
        string? rotulo, bool ehAuditor)
    {
        var secPorId = secoesVisiveis.ToDictionary(s => s.Id);

        // Pessoa = ChaveChapa ("21975" e "021975" são a mesma pessoa); o valor exibido é o gravado.
        var pessoas = lancs
            .GroupBy(l => Texto.ChaveChapa(l.Chapa))
            .Select(g => new { Chave = g.Key, Lanc = g.OrderBy(l => l.Data).First() })
            .OrderBy(x => x.Chave, StringComparer.Ordinal)
            .ToList();

        var idxChapa = new Dictionary<string, int>();
        var collabs = new List<string[]>(pessoas.Count);
        for (var i = 0; i < pessoas.Count; i++)
        {
            var p = pessoas[i].Lanc;
            secPorId.TryGetValue(p.SecaoId, out var sec);
            idxChapa[pessoas[i].Chave] = i;
            collabs.Add(new[]
            {
                p.Chapa,
                p.Nome,
                sec?.Supervisor ?? "",
                sec?.Gerencia ?? "",
                sec?.Diretoria ?? ""
            });
        }

        var rows = new List<object[]>();
        foreach (var g in lancs
                     .GroupBy(l => (Chave: Texto.ChaveChapa(l.Chapa), l.Data))
                     .OrderBy(x => x.Key.Chave, StringComparer.Ordinal)
                     .ThenBy(x => x.Key.Data))
        {
            var data = g.Key.Data;
            var dia = CultureInfo.GetCultureInfo("pt-BR").DateTimeFormat.GetDayName(data.DayOfWeek);
            dia = char.ToUpperInvariant(dia[0]) + dia[1..];
            rows.Add(new object[]
            {
                idxChapa[g.Key.Chave],
                data.ToString("dd/MM", CultureInfo.InvariantCulture),
                dia,
                g.Sum(l => l.Minutos)
            });
        }

        return new
        {
            competencia = new { comp.Nome, comp.PeriodoInicio, comp.PeriodoFim },
            scope = new
            {
                rotulo,
                secoes = secoesVisiveis.Select(s => s.NormDescricao).OrderBy(x => x).ToList(),
                ehAuditor
            },
            collabs,
            rows
        };
    }

    private static object MontarDivergenciaPayload(DivergenciaCompetencia comp, List<DivergenciaLancamento> lancs,
        string? rotulo, bool ehAuditor, HashSet<string> secoes)
    {
        var secList = lancs.Select(l => l.Secao).Where(s => s.Length > 0).Distinct(StringComparer.Ordinal).Order().ToList();
        var gerList = lancs.Select(l => l.Gerencia).Where(s => s.Length > 0).Distinct(StringComparer.Ordinal).Order().ToList();
        var supList = lancs.Select(l => l.Supervisao).Where(s => s.Length > 0).Distinct(StringComparer.Ordinal).Order().ToList();
        var funList = lancs.Select(l => l.Funcao).Where(s => s.Length > 0).Distinct(StringComparer.Ordinal).Order().ToList();

        var secIdx = secList.Select((s, i) => (s, i)).ToDictionary(x => x.s, x => x.i, StringComparer.Ordinal);
        var gerIdx = gerList.Select((s, i) => (s, i)).ToDictionary(x => x.s, x => x.i, StringComparer.Ordinal);
        var supIdx = supList.Select((s, i) => (s, i)).ToDictionary(x => x.s, x => x.i, StringComparer.Ordinal);
        var funIdx = funList.Select((s, i) => (s, i)).ToDictionary(x => x.s, x => x.i, StringComparer.Ordinal);

        var people = new Dictionary<string, object[]>();
        foreach (var g in lancs.GroupBy(l => l.Chapa, StringComparer.Ordinal))
        {
            var primeiro = g.First();
            people[g.Key] = new object[]
            {
                primeiro.Nome,
                secIdx.GetValueOrDefault(primeiro.Secao, -1),
                funIdx.GetValueOrDefault(primeiro.Funcao, -1),
                supIdx.GetValueOrDefault(primeiro.Supervisao, -1),
                gerIdx.GetValueOrDefault(primeiro.Gerencia, -1),
                primeiro.Turno,
                primeiro.Horario,
            };
        }

        var rows = new List<object[]>();
        foreach (var l in lancs.OrderBy(l => l.Chapa, StringComparer.Ordinal).ThenBy(l => l.Data))
        {
            if (l.ExtraAcima2h is { Length: > 0 })
                rows.Add(new object[] { (int)DivergenciaTipo.ExtraAcima2h, l.Chapa, l.Data.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), l.ExtraAcima2h });
            if (l.Intrajornada is { Length: > 0 })
                rows.Add(new object[] { (int)DivergenciaTipo.Intrajornada, l.Chapa, l.Data.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), l.Intrajornada });
            if (l.Dias7SemFolga is { Length: > 0 })
                rows.Add(new object[] { (int)DivergenciaTipo.Dias7SemFolga, l.Chapa, l.Data.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), l.Dias7SemFolga });
            if (l.Interjornada is { Length: > 0 })
                rows.Add(new object[] { (int)DivergenciaTipo.Interjornada, l.Chapa, l.Data.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), l.Interjornada });
            if (l.BatidasIncluidas is > 0)
                rows.Add(new object[] { (int)DivergenciaTipo.BatidasIncluidas, l.Chapa, l.Data.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), l.BatidasIncluidas.Value.ToString() });
        }

        return new
        {
            competencia = new { comp.Nome, comp.PeriodoInicio, comp.PeriodoFim },
            scope = new { rotulo, secoes = secoes.Order().ToList(), ehAuditor },
            secs = secList,
            gers = gerList,
            sups = supList,
            funs = funList,
            people,
            rows,
        };
    }
}
