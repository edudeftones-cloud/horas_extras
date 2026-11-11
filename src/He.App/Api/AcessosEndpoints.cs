using System.Globalization;
using System.Text.RegularExpressions;
using He.App.Data;
using He.App.Domain;
using He.App.Identity;
using He.App.Services;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace He.App.Api;

public sealed record AcessoDto(string? Nome, string? Sid, string? Sam, string? DisplayName, string[]? Secoes,
    bool IncluiSubordinadas, string? Motivo, string? ValidoAte);
public sealed record SugestoesDto(string[]? Nomes);
public sealed record VinculoLoteDto(VincularDto[]? Itens);
internal sealed record SugestaoNomeDto(string Nome, string NormNome, bool Homonimo, string Status,
    object? Sugerido, List<object> Candidatos);

/// Base de gestores do RH (titulares + hierarquia), acessos manuais com validade e vínculo
/// AD em lote. Tudo restrito a auditor (grupo /api/admin). PRD 2026-11-10.
public static class AcessosEndpoints
{
    private const int MaxLote = 200;
    private const int MaxMotivo = 200;
    private const string CacheUsuariosAd = "ad:usuarios-ativos";
    private static readonly TimeSpan TtlUsuariosAd = TimeSpan.FromMinutes(10);
    private const int MaxTexto = 256;
    private static readonly Regex FormatoSid = new(@"^S-1-[0-9A-Za-z-]{1,180}$", RegexOptions.Compiled);
    // Uma listagem completa do AD por vez (cache vazio + cliques simultâneos não multiplicam).
    private static readonly SemaphoreSlim ListagemAd = new(1, 1);

    internal static bool SidValido(string? sid) => sid is not null && FormatoSid.IsMatch(sid.Trim());

    public static void Map(WebApplication app)
    {
        var admin = app.MapGroup("/api/admin").RequireAuthorization("Auditor");

        admin.MapPost("/base-gestores/import", ImportarBaseAsync);
        admin.MapGet("/base-gestores", ListarBaseAsync);
        admin.MapDelete("/titulares/{id:int}", async (int id, HttpContext ctx, IAntiforgery af, AcessoStore st, ICurrentUser cu) =>
        {
            if (await AdminEndpoints.ValidarAntiforgery(af, ctx) is { } err) return err;
            return await st.ExcluirTitularAsync(id, cu.Sam) ? Results.NoContent() : Results.NotFound();
        });

        admin.MapPost("/titulares/{id:int}/reativar", async (int id, HttpContext ctx, IAntiforgery af, AcessoStore st, ICurrentUser cu) =>
        {
            if (await AdminEndpoints.ValidarAntiforgery(af, ctx) is { } err) return err;
            return (await st.ReativarTitularAsync(id, cu.Sam)) switch
            {
                ResultadoReativacao.Reativado => Results.NoContent(),
                ResultadoReativacao.DesligadoPeloRh => Results.Json(new
                {
                    erro = "Titular desligado pelo RH: a reativação não se aplica. Só a base de gestores do RH pode reverter o desligamento."
                }, statusCode: 409),
                _ => Results.NotFound(),
            };
        });

        admin.MapGet("/secoes", SecoesAsync);
        admin.MapGet("/acessos", ListarAcessosAsync);
        admin.MapPost("/acessos", CriarAcessoAsync);
        admin.MapDelete("/acessos/{id:int}", async (int id, HttpContext ctx, IAntiforgery af, AcessoStore st, ICurrentUser cu) =>
        {
            if (await AdminEndpoints.ValidarAntiforgery(af, ctx) is { } err) return err;
            return await st.ExcluirAcessoAsync(id, cu.Sam) ? Results.NoContent() : Results.NotFound();
        });

        admin.MapPost("/vinculos/sugestoes", SugerirAsync);
        admin.MapPost("/vinculos/lote", VincularLoteAsync);
    }

    // ── Base de gestores ───────────────────────────────────────────────────────

    private static async Task<IResult> ImportarBaseAsync(HttpContext ctx, IAntiforgery af, AcessoStore st, HeStore store,
        ICurrentUser cu, IMemoryCache cache)
    {
        if (await AdminEndpoints.ValidarAntiforgery(af, ctx) is { } err) return err;

        IFormCollection form;
        try { form = await ctx.Request.ReadFormAsync(); }
        catch (Exception ex) when (ex is InvalidDataException or IOException or BadHttpRequestException)
        { return Results.Json(new { erro = "Multipart/form-data inválido." }, statusCode: 400); }

        var arquivo = form.Files.GetFile("arquivo");
        if (AdminEndpoints.ValidarArquivo(arquivo) is { } errArq)
            return Results.Json(new { erro = errArq }, statusCode: 400);
        if (await AdminEndpoints.ValidarMagicBytesAsync(arquivo!) is { } errMagic)
            return Results.Json(new { erro = errMagic }, statusCode: 400);
        if (AdminEndpoints.UploadEstourou(cache, cu.Sam))
            return Results.StatusCode(429);
        if (await ValidadorPacoteXlsx.ValidarAsync(arquivo!) is { } errPacote)
            return Results.Json(new { erro = errPacote }, statusCode: 400);

        BaseGestorImportResult res;
        await using (var stream = arquivo!.OpenReadStream())
            res = BaseGestorImportador.Importar(stream);
        if (res.Abortar)
            return Results.Json(new { erro = "Planilha de gestores inválida.", erros = res.Erros, avisos = res.Avisos }, statusCode: 400);

        var atuais = (await st.FontesAsync()).Titulares.Select(t => t.NormNome).ToHashSet(StringComparer.Ordinal);
        var novos = res.Dados.Titulares.Select(t => t.NormNome).ToHashSet(StringComparer.Ordinal);
        var chavesBase = res.Dados.Secoes.Select(s => EscopoService.Chave(s.Descricao)).ToHashSet(StringComparer.Ordinal);
        var ativa = await store.AtivaAsync();
        var semBase = ativa is null
            ? new List<string>()
            : (await store.SecoesDa(ativa.Id).Select(s => s.Descricao).ToListAsync())
                .Where(d => !chavesBase.Contains(EscopoService.Chave(d))).OrderBy(d => d).ToList();

        var confirmar = string.Equals(form["confirmar"].ToString(), "true", StringComparison.OrdinalIgnoreCase);
        if (confirmar)
            await st.SubstituirBaseAsync(res.Dados, cu.Sam, Path.GetFileName(arquivo.FileName));

        return Results.Ok(new
        {
            confirmado = confirmar,
            secoes = res.Dados.Secoes.Count,
            titulares = res.Dados.Titulares.Count,
            semAcessoNaPlanilha = res.Dados.Titulares.Count(t => t.Excluido),
            entram = res.Dados.Titulares.Where(t => !atuais.Contains(t.NormNome)).Select(t => t.Nome).Distinct().OrderBy(n => n),
            saem = atuais.Where(n => !novos.Contains(n)).OrderBy(n => n),
            excluidosManualmenteMantidos = await ContarExcluidosManuaisAsync(st, res.Dados),
            secoesCompetenciaSemBase = semBase,
            avisos = res.Avisos,
        });
    }

    /// Titulares da nova BASE que passam a ficar excluídos só por causa da exclusão manual
    /// (desligados pela planilha não entram: já estariam excluídos mesmo sem a exclusão manual).
    private static async Task<int> ContarExcluidosManuaisAsync(AcessoStore st, BaseGestorDados dados)
    {
        var manuais = await st.ExcluidosManualAsync();
        return dados.Titulares.Count(t => !t.Excluido && manuais.Any(m => m.Corresponde(t)));
    }

    private static async Task<IResult> ListarBaseAsync(HttpContext ctx, AcessoStore st)
    {
        ctx.Response.Headers.CacheControl = "no-store";
        var imp = await st.UltimaImportacaoAsync();
        var f = await st.FontesAsync();
        return Results.Ok(new
        {
            importacao = imp is null ? null : new { imp.ImportadaEm, imp.Usuario, imp.Arquivo, imp.Secoes, imp.Titulares },
            secoes = f.SecoesBase.OrderBy(s => s.Codigo, StringComparer.Ordinal)
                .Select(s => new { s.Codigo, s.Descricao, s.Nivel }),
            titulares = f.Titulares.OrderBy(t => t.Nome, StringComparer.Ordinal).Select(t => new
            {
                t.Id, t.Chapa, t.Nome, t.NormNome, t.Funcao, t.CodigoSecao, secao = t.DescricaoSecao, t.Situacao, t.Excluido,
                numeroSecoes = HierarquiaSecao.Descendentes(f.SecoesBase, t.CodigoSecao).Count()
            })
        });
    }

    /// Seções que podem ser concedidas: as da competência ativa e as da base do RH, sem repetir
    /// (mesma chave). Código vem da base quando a descrição casa.
    private static async Task<IResult> SecoesAsync(HttpContext ctx, HeStore store, AcessoStore st)
    {
        ctx.Response.Headers.CacheControl = "no-store";
        var baseSecoes = (await st.FontesAsync()).SecoesBase;
        var porChave = new Dictionary<string, (string descricao, string? codigo, bool naCompetencia)>(StringComparer.Ordinal);
        var ativa = await store.AtivaAsync();
        if (ativa is not null)
            foreach (var d in await store.SecoesDa(ativa.Id).Select(s => s.Descricao).ToListAsync())
                porChave[EscopoService.Chave(d)] = (d.Trim(), null, true);
        foreach (var b in baseSecoes)
        {
            var k = EscopoService.Chave(b.Descricao);
            porChave[k] = porChave.TryGetValue(k, out var x) ? (x.descricao, b.Codigo, true) : (b.Descricao, b.Codigo, false);
        }
        return Results.Ok(porChave.Values.OrderBy(v => v.descricao, StringComparer.Ordinal)
            .Select(v => new { v.descricao, v.codigo, v.naCompetencia }));
    }

    // ── Acessos manuais ────────────────────────────────────────────────────────

    private static async Task<IResult> ListarAcessosAsync(HttpContext ctx, AcessoStore st, AcessoService acesso)
    {
        ctx.Response.Headers.CacheControl = "no-store";
        var hoje = acesso.Hoje();
        return Results.Ok((await st.ListarAcessosAsync()).Select(a => new
        {
            a.Id, a.Nome, a.NormNome, secoes = a.ListaSecoes(), a.IncluiSubordinadas, a.Motivo,
            validoAte = a.ValidoAte?.ToString("yyyy-MM-dd"), a.CriadoEm, a.CriadoPor, vigente = a.Vigente(hoje)
        }));
    }

    private static async Task<IResult> CriarAcessoAsync(AcessoDto? d, HttpContext ctx, IAntiforgery af, AcessoStore st,
        HeStore store, AcessoService acesso, ICurrentUser cu)
    {
        if (await AdminEndpoints.ValidarAntiforgery(af, ctx) is { } err) return err;
        if (d is null) return Erro("Corpo inválido.");

        var nome = (d.Nome ?? d.DisplayName ?? "").Trim();
        var motivo = (d.Motivo ?? "").Trim();
        var secoes = (d.Secoes ?? Array.Empty<string>()).Select(s => (s ?? "").Trim()).Where(s => s.Length > 0)
            .Distinct(StringComparer.Ordinal).ToList();
        if (Texto.Norm(nome).Length == 0) return Erro("Informe a pessoa.");
        if (nome.Length > MaxTexto || (d.Sam?.Length ?? 0) > MaxTexto || (d.DisplayName?.Length ?? 0) > MaxTexto)
            return Erro("Nome ou conta longos demais.");
        if (!string.IsNullOrWhiteSpace(d.Sid) && !SidValido(d.Sid)) return Erro("SID inválido.");
        if (secoes.Count == 0) return Erro("Escolha ao menos uma seção.");
        if (motivo.Length == 0) return Erro("Informe o motivo (ex.: substituição de férias).");
        if (motivo.Length > MaxMotivo) return Erro($"Motivo com no máximo {MaxMotivo} caracteres.");
        if (secoes.Any(s => s.Contains(AcessoManual.Separador))) return Erro("Nome de seção inválido.");

        DateOnly? validoAte = null;
        if (!string.IsNullOrWhiteSpace(d.ValidoAte))
        {
            if (!DateOnly.TryParseExact(d.ValidoAte.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
                return Erro("Data de fim inválida (use AAAA-MM-DD).");
            if (dt < acesso.Hoje()) return Erro("A data de fim não pode estar no passado.");
            validoAte = dt;
        }

        // Só seções que existem na competência ativa ou na base do RH.
        var conhecidas = (await st.FontesAsync()).SecoesBase.Select(s => s.NormDescricao).ToList();
        var ativa = await store.AtivaAsync();
        if (ativa is not null)
            conhecidas.AddRange(await store.SecoesDa(ativa.Id).Select(s => s.Descricao).ToListAsync());
        var chaves = conhecidas.Select(EscopoService.Chave).ToHashSet(StringComparer.Ordinal);
        var desconhecida = secoes.FirstOrDefault(s => !chaves.Contains(EscopoService.Chave(s)));
        if (desconhecida is not null) return Erro($"Seção desconhecida: {desconhecida}.");

        // Pessoa: se veio conta AD, o acesso fica no nome do vínculo dessa conta (cria se não há).
        var norm = Texto.Norm(nome);
        if (!string.IsNullOrWhiteSpace(d.Sid))
        {
            var v = await store.PorSidAsync(d.Sid.Trim());
            if (v is not null) norm = v.NormNome;
            else if (string.IsNullOrWhiteSpace(d.Sam)
                     || !await st.TentarVincularAsync(d.Sid.Trim(), d.Sam.Trim(), (d.DisplayName ?? nome).Trim(), norm, cu.Sam))
                return Results.Json(new { erro = "Este nome já está vinculado a outra conta AD." }, statusCode: 409);
        }

        var criado = await st.CriarAcessoAsync(new AcessoManual
        {
            Nome = nome, NormNome = norm, Secoes = string.Join(AcessoManual.Separador, secoes),
            IncluiSubordinadas = d.IncluiSubordinadas, Motivo = motivo, ValidoAte = validoAte
        }, cu.Sam);
        return Results.Json(new { id = criado.Id, normNome = norm }, statusCode: 201);
    }

    // ── Vínculo em lote ────────────────────────────────────────────────────────

    private static async Task<IResult> SugerirAsync(SugestoesDto? d, HttpContext ctx, IAntiforgery af, IAdSearch ad,
        IMemoryCache cache, HeStore store, AcessoStore st, ICurrentUser cu, ILoggerFactory lf, IConfiguration cfg)
    {
        if (await AdminEndpoints.ValidarAntiforgery(af, ctx) is { } err) return err;
        var max = cfg.GetValue("Auth:AdSearch:MaxPerMinute", 30);
        if (max > 0 && AdminEndpoints.AdSearchEstourou(cache, cu.Sam, max))
            return Results.StatusCode(429);
        var nomes = (d?.Nomes ?? Array.Empty<string>()).Where(n => !string.IsNullOrWhiteSpace(n)).ToList();
        if (nomes.Count == 0) return Erro("Nenhum nome informado.");
        if (nomes.Count > MaxLote) return Erro($"No máximo {MaxLote} nomes por vez.");

        List<AdCandidato> usuarios;
        try
        {
            if (!cache.TryGetValue(CacheUsuariosAd, out List<AdCandidato>? emCache) || emCache is null)
            {
                await ListagemAd.WaitAsync(ctx.RequestAborted);
                try
                {
                    if (!cache.TryGetValue(CacheUsuariosAd, out emCache) || emCache is null)
                    {
                        emCache = await ad.ListarUsuariosAtivosAsync();
                        cache.Set(CacheUsuariosAd, emCache, TtlUsuariosAd);
                        lf.CreateLogger("AcessosEndpoints").LogInformation("Contas AD ativas listadas para sugestão: {Total}", emCache.Count);
                    }
                }
                finally { ListagemAd.Release(); }
            }
            usuarios = emCache;
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            lf.CreateLogger("AcessosEndpoints").LogError(ex, "Falha ao listar usuários do AD para sugestão de vínculo");
            return Results.Json(new { erro = "Falha na consulta ao AD." }, statusCode: 503);
        }

        var vinculados = (await store.ListarVinculosAsync()).Select(v => v.ObjectSid).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var homonimos = Homonimos.Agrupar((await st.FontesAsync()).Titulares).Keys.ToHashSet(StringComparer.Ordinal);
        var sugestoes = MontarSugestoes(nomes, usuarios, homonimos, vinculados);

        await store.GravarAuditoriaAsync(new AuditoriaAdmin
        {
            Utc = DateTime.UtcNow, SamAccountName = cu.Sam, Acao = "sugestao-ad",
            Detalhe = $"nomes={nomes.Count}; exatos={sugestoes.Count(s => s.Status == "exato")}"
        });
        return Results.Ok(new { sugestoes });
    }

    private static List<SugestaoNomeDto> MontarSugestoes(IReadOnlyList<string> nomes, List<AdCandidato> usuarios,
        HashSet<string> homonimos, HashSet<string> vinculados)
        => nomes.Select(n =>
        {
            var s = SugestaoVinculo.Classificar(n, usuarios);
            var norm = Texto.Norm(n);
            return new SugestaoNomeDto(n, norm, homonimos.Contains(norm), s.Status,
                s.Sugerido is null ? null : Cand(s.Sugerido, vinculados),
                s.Candidatos.Select(c => Cand(c, vinculados)).ToList());
        }).ToList();

    private static object Cand(AdCandidato c, HashSet<string> vinculados)
        => new { sid = c.Sid, sam = c.Sam, displayName = c.DisplayName, jaVinculado = vinculados.Contains(c.Sid) };

    private static async Task<IResult> VincularLoteAsync(VinculoLoteDto? d, HttpContext ctx, IAntiforgery af,
        AcessoStore st, ICurrentUser cu)
    {
        if (await AdminEndpoints.ValidarAntiforgery(af, ctx) is { } err) return err;
        var itens = d?.Itens ?? Array.Empty<VincularDto>();
        if (itens.Length == 0) return Erro("Nenhum vínculo informado.");
        if (itens.Length > MaxLote) return Erro($"No máximo {MaxLote} vínculos por vez.");

        var ok = 0;
        var falhas = new List<object>();
        foreach (var i in itens)
        {
            var norm = Texto.Norm(i?.NormNome);
            if (i is null || norm.Length == 0 || string.IsNullOrWhiteSpace(i.Sid) || string.IsNullOrWhiteSpace(i.Sam)
                || string.IsNullOrWhiteSpace(i.DisplayName))
            {
                falhas.Add(new { normNome = norm, erro = "Campos obrigatórios: sid, sam, displayName, normNome." });
                continue;
            }
            if (!SidValido(i.Sid) || i.Sam.Length > MaxTexto || i.DisplayName.Length > MaxTexto || norm.Length > MaxTexto)
            {
                falhas.Add(new { normNome = norm, erro = "SID ou campos inválidos." });
                continue;
            }
            if (await st.TentarVincularAsync(i.Sid.Trim(), i.Sam.Trim(), i.DisplayName.Trim(), norm, cu.Sam)) ok++;
            else falhas.Add(new { normNome = norm, erro = "Conta ou nome já vinculado." });
        }
        return Results.Ok(new { vinculados = ok, falhas });
    }

    // ── Lista unificada de pessoas (aba Gestores) ─────────────────────────────

    internal static async Task<List<object>> PessoasAsync(Competencia? comp, HeStore store, AcessoStore st, DateOnly hoje)
    {
        var secoes = comp is null ? new List<Secao>() : await store.SecoesDa(comp.Id).ToListAsync();
        var catalogo = RelatorioService.CatalogoDe(secoes);
        var f = await st.FontesAsync();
        var vinculos = (await store.ListarVinculosAsync()).Where(v => v.NormNome.Length > 0)
            .GroupBy(v => v.NormNome, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        var porNorm = new Dictionary<string, Linha>(StringComparer.Ordinal);
        Linha Obter(string norm, string nome)
        {
            if (!porNorm.TryGetValue(norm, out var l)) porNorm[norm] = l = new Linha { NormNome = norm, Nome = nome };
            return l;
        }

        foreach (var p in catalogo)
        {
            var l = Obter(p.NormNome, p.Nome);
            l.Origens.Add("mapa"); l.Niveis.AddRange(p.Niveis); l.Area ??= p.Area;
            l.Secoes.UnionWith(p.Secoes.Select(EscopoService.Chave));
        }
        foreach (var t in f.Titulares)
        {
            var l = Obter(t.NormNome, t.Nome);
            l.Origens.Add("titular");
            l.Titulares.Add(new { t.Id, t.Funcao, secao = t.DescricaoSecao, t.Situacao, t.Excluido });
            if (t.Excluido) continue;
            l.Area ??= t.Funcao + " — " + t.DescricaoSecao;
            l.Secoes.UnionWith(HierarquiaSecao.Descendentes(f.SecoesBase, t.CodigoSecao).Select(s => EscopoService.Chave(s.NormDescricao)));
        }
        foreach (var a in f.Acessos.Where(a => a.Vigente(hoje)))
        {
            var l = Obter(a.NormNome, a.Nome);
            l.Origens.Add("manual");
            l.Area ??= "Acesso temporário";
            l.Secoes.UnionWith(EscopoService.SecoesDoAcesso(a, f.SecoesBase).Select(EscopoService.Chave));
        }

        return porNorm.Values.OrderBy(l => l.NormNome, StringComparer.Ordinal).Select(l =>
        {
            vinculos.TryGetValue(l.NormNome, out var v);
            return (object)new
            {
                pessoa = l.Nome,
                normNome = l.NormNome,
                niveis = l.Niveis.Distinct(),
                origens = l.Origens,
                titulares = l.Titulares,
                numeroSecoes = l.Secoes.Count,
                area = l.Area,
                vinculo = v is null ? null : new { sam = v.SamAccountName, sid = v.ObjectSid },
                status = v is null ? "semVinculo" : "vinculado"
            };
        }).ToList();
    }

    private sealed class Linha
    {
        public string NormNome { get; init; } = "";
        public string Nome { get; init; } = "";
        public SortedSet<string> Origens { get; } = new(StringComparer.Ordinal);
        public List<string> Niveis { get; } = new();
        public List<object> Titulares { get; } = new();
        public HashSet<string> Secoes { get; } = new(StringComparer.Ordinal);
        public string? Area { get; set; }
    }

    private static IResult Erro(string msg) => Results.Json(new { erro = msg }, statusCode: 400);
}
