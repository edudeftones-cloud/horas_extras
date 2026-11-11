using He.App.Data;
using He.App.Domain;
using He.App.Identity;
using He.App.Services;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.EntityFrameworkCore;

namespace He.App.Api;

/// Endpoints de direitos do titular (LGPD): exportação e anonimização de dados pessoais.
///
/// Vive em arquivo próprio em vez de entrar no AdminEndpoints porque a Fase 3 vai splitar
/// aquele arquivo, e porque é a superfície mais sensível da API — concentrar o acesso a
/// dado pessoal num lugar só torna a auditoria viável.
public static class DadosPessoaisEndpoints
{
    // ----- shape da resposta (spec 2.1) -----------------------------------

    internal sealed record PessoaDto(string? Sam, string? DisplayName, string? Sid, string Chapa, string Nome);

    internal sealed record VinculoDto(string NormNome, string Sam, string DisplayNameAD, string Sid,
        string VinculadoPor, DateTime VinculadoEm);

    internal sealed record LancamentoDto(string Competencia, string Chapa, string Nome, string Funcao,
        string Secao, DateOnly Data, int Minutos);

    internal sealed record FolhaDto(string Competencia, string Chapa, string Nome, string Funcao,
        string Secao, string Evento, decimal Horas, decimal Valor);

    internal sealed record DivergenciaDto(string Competencia, string Chapa, string Nome, string Funcao,
        string Secao, DateOnly Data, string Turno, string Horario,
        string? ExtraAcima2h, string? Intrajornada, string? Interjornada, string? Dias7SemFolga,
        int? BatidasIncluidas);

    internal sealed record EventoAcessoDto(DateTime Utc, string Sam, string DisplayName, string Tipo,
        string Pagina, string Recorte);

    internal sealed record AuditoriaDto(DateTime Utc, string Sam, string Acao, string Detalhe);

    internal sealed record FuncaoConfiancaDto(string Chapa, string Nome, string Funcao, string Secao,
        string Situacao, bool Excluido);

    internal sealed record AcessoTemporarioDto(string Nome, string Secoes, string Motivo, DateOnly? ValidoAte,
        DateTime CriadoEm, string CriadoPor);

    internal sealed record ExclusaoManualDto(string ChaveChapa, string NormNome, DateTime ExcluidoEm, string Por);

    public sealed record AnonimizarDto(string? Sam, string? Chapa, string? Motivo);

    internal sealed record ExportDto(
        PessoaDto Pessoa,
        List<VinculoDto> Vinculos,
        List<LancamentoDto> Lancamentos,
        List<FolhaDto> Folha,
        List<DivergenciaDto> Divergencias,
        List<EventoAcessoDto> EventosAcesso,
        List<AuditoriaDto> Auditoria,
        List<FuncaoConfiancaDto> FuncoesConfianca,
        List<AcessoTemporarioDto> AcessosTemporarios,
        List<ExclusaoManualDto> ExclusoesManuais);

    public static void Map(WebApplication app)
    {
        var grupo = app.MapGroup("/api/admin/dados").RequireAuthorization("Auditor");

        grupo.MapGet("/exportar", async (HttpContext ctx, AppDbContext db, TitularService titulares,
                ICurrentUser cu, string? sam, string? chapa) =>
        {
            ctx.Response.Headers.CacheControl = "no-store";

            // Exatamente um dos dois: os dois juntos deixariam ambíguo qual titular foi
            // exportado na trilha de auditoria, e nenhum exportaria a base inteira.
            var temSam = !string.IsNullOrWhiteSpace(sam);
            var temChapa = !string.IsNullOrWhiteSpace(chapa);
            if (temSam == temChapa)
                return Results.Json(new
                {
                    erro = "Informe exatamente um parâmetro: 'sam' (usuário AD) ou 'chapa' (matrícula)."
                }, statusCode: 400);

            sam = sam?.Trim();
            chapa = chapa?.Trim();

            var titular = await titulares.ResolverAsync(sam, chapa, ctx.RequestAborted);

            // Homônimos: o vínculo AD casa por NOME, não por matrícula. Entregar o conjunto
            // inteiro aqui significaria devolver o histórico de outra pessoa a quem pediu o
            // seu. Exige desambiguação por matrícula em vez de adivinhar.
            if (titular.Ambiguo)
                return Results.Json(new
                {
                    erro = "Mais de uma matrícula corresponde a este usuário (homônimo ou "
                         + "múltiplos contratos). Repita a consulta informando 'chapa'.",
                    chapas = titular.Chapas,
                }, statusCode: 409);

            var export = await MontarExportAsync(db, titular, sam);
            if (export is null)
                return Results.Json(new { erro = "Titular não encontrado." }, statusCode: 404);

            // Trilha: registra QUEM exportou e de QUEM, nunca o conteúdo exportado.
            db.AuditoriaAdmin.Add(new AuditoriaAdmin
            {
                Utc = DateTime.UtcNow,
                SamAccountName = cu.Sam,
                Acao = "lgpd-export",
                Detalhe = temSam ? $"sam={sam}" : $"chapa={chapa}",
            });
            await db.SaveChangesAsync();

            var alvo = temSam ? sam : chapa;
            ctx.Response.Headers.ContentDisposition =
                $"attachment; filename=\"dados-pessoais-{Sanitizar(alvo!)}.json\"";
            return Results.Ok(export);
        });

        grupo.MapPost("/anonimizar", async (HttpContext ctx, IAntiforgery af, IConfiguration cfg,
                AnonimizacaoService svc, TitularService titulares, HeStore store, ICurrentUser cu,
                AnonimizarDto dto) =>
        {
            ctx.Response.Headers.CacheControl = "no-store";

            // Desligado por padrão, de propósito. Esta é a única operação do sistema que
            // destrói dado de forma irreversível, e a pergunta que define se ela está certa
            // — se preservar a matrícula atende ao pedido de eliminação no contexto
            // trabalhista — ainda depende do DPO (docs/PRIVACY.md §5). Até esse aval, o
            // default seguro é não expor o gatilho. Ligar com Lgpd__AnonimizacaoHabilitada=true.
            //
            // 503 e não 403: 403 aqui significa "não é auditor" e confundiria o diagnóstico.
            // O recurso existe e o usuário tem direito a ele; está administrativamente fora.
            // TryParse e não GetValue<bool>: GetValue lança com valor vazio ou não-booleano
            // (`Lgpd__AnonimizacaoHabilitada=` ou `=1`), o que viraria 500 em vez de
            // comportamento definido. Qualquer coisa que não seja "true" deixa desligado —
            // numa flag de segurança, o lado seguro da dúvida é não executar.
            // Antiforgery e validação rodam ANTES da flag: o pedido de eliminação precisa ser
            // registrado mesmo com a operação desligada, e só pedido bem-formado é registrado.
            if (await AdminEndpoints.ValidarAntiforgery(af, ctx) is { } err) return err;

            if (ValidarEntradaAnonimizacao(dto) is { } erroEntrada) return erroEntrada;

            if (!AnonimizacaoHabilitada(cfg))
            {
                // Pedido registrado sem nome: só os identificadores que o operador informou.
                await store.GravarAuditoriaAsync(new AuditoriaAdmin
                {
                    Utc = DateTime.UtcNow,
                    SamAccountName = cu.Sam,
                    Acao = "lgpd-eliminacao-pedido",
                    Detalhe = $"sam={Identificador(dto.Sam)};chapa={Identificador(dto.Chapa)};flag=off",
                });
                return Results.Json(new
                {
                    erro = "Anonimização desabilitada nesta instalação. A operação é "
                         + "irreversível e aguarda validação do encarregado de dados (DPO). "
                         + "Habilite com Lgpd__AnonimizacaoHabilitada=true após o aval.",
                }, statusCode: 503);
            }

            var titular = await titulares.ResolverAsync(dto.Sam?.Trim(), dto.Chapa?.Trim(), ctx.RequestAborted);

            // Ambiguidade aqui é pior que no export: a operação é irreversível, então
            // anonimizar o homônimo errado não tem desfazer.
            if (titular.Ambiguo)
                return Results.Json(new
                {
                    erro = "Mais de uma matrícula corresponde a este usuário (homônimo ou "
                         + "múltiplos contratos). A anonimização é irreversível — repita "
                         + "informando 'chapa'.",
                    chapas = titular.Chapas,
                }, statusCode: 409);

            // Motivo não-vazio já garantido por ValidarEntradaAnonimizacao acima.
            var res = await svc.AnonimizarAsync(titular, dto.Sam?.Trim(), dto.Motivo!,
                cu.Sam, ctx.RequestAborted);
            if (res is null)
                return Results.Json(new { erro = "Titular não encontrado." }, statusCode: 404);

            return Results.Ok(new
            {
                pseudonimo = res.Pseudonimo,
                // Quais matrículas foram efetivamente cobertas. É a mitigação para o caso
                // que o sistema não detecta: mesma pessoa com matrículas de grafia diferente
                // (mudança de nome) — a busca por nome acha só uma, e o operador precisa ver
                // o que ficou de fora para conferir. Ver docs/PRIVACY.md §5.
                chapas = res.Chapas,
                anonimizados = new
                {
                    lancamentos = res.Lancamentos,
                    folha = res.Folha,
                    divergencias = res.Divergencias,
                    eventos = res.Eventos,
                    vinculos = res.Vinculos,
                    titulares = res.Titulares,
                    acessosTemporarios = res.AcessosManuais,
                    exclusoesManuais = res.ExclusoesManuais,
                    total = res.Total,
                },
            });
        });
    }

    /// Auditoria do titular: linhas em que ele é o autor (SAM) e linhas sobre ele feitas por
    /// outro operador — gravadas com o SAM do autor e o titular num segmento do Detalhe
    /// ("norm=NOME; ...", "sam=X", "sam=-;chapa=X;flag=off"). Compara segmento inteiro, então
    /// homônimo parcial não casa ("norm=PAULO" ≠ "norm=PAULO SILVA").
    private static async Task<List<AuditoriaAdmin>> AuditoriaDoTitularAsync(AppDbContext db,
        List<string> sams, List<string> norms, IReadOnlyCollection<string> chapas)
    {
        var chaves = norms.Select(n => "norm=" + n)
            .Concat(sams.Select(s => "sam=" + s))
            .Concat(chapas.Select(c => "chapa=" + c))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (chaves.Count == 0) return new List<AuditoriaAdmin>();

        // Pré-filtro no banco por marcador genérico; o casamento exato por segmento é em
        // memória (não traduzível para SQL). A tabela de auditoria é pequena (centenas/ano).
        var candidatas = await db.AuditoriaAdmin.AsNoTracking()
            .Where(a => sams.Contains(a.SamAccountName)
                        || a.Detalhe.Contains("norm=") || a.Detalhe.Contains("sam=") || a.Detalhe.Contains("chapa="))
            .ToListAsync();

        // Só os segmentos identificadores INICIAIS contam ("norm=A; secoes=..." ou
        // "sam=-;chapa=X;flag=off"). Campos livres que vêm depois (motivo=, nome=, q=) podem
        // conter "; norm=OUTRO" digitado e não podem atribuir a linha a outra pessoa.
        bool SobreOTitular(string detalhe) => detalhe
            .Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .TakeWhile(s => s.StartsWith("norm=", StringComparison.Ordinal)
                            || s.StartsWith("sam=", StringComparison.Ordinal)
                            || s.StartsWith("chapa=", StringComparison.Ordinal))
            .Any(chaves.Contains);

        return candidatas
            .Where(a => sams.Contains(a.SamAccountName, StringComparer.OrdinalIgnoreCase) || SobreOTitular(a.Detalhe))
            .OrderBy(a => a.Utc).ToList();
    }

    /// Monta o export completo do titular, ou null se ele não existe em nenhuma tabela.
    ///
    /// O export cobre TODAS as competências, não só a ativa: direito de acesso alcança tudo
    /// que o controlador guarda sobre a pessoa, e o histórico fica em competências antigas.
    internal static async Task<ExportDto?> MontarExportAsync(AppDbContext db,
        ResolucaoTitular titular, string? sam)
    {
        if (!titular.Existe) return null;

        var vinculos = titular.Vinculos;
        var chapas = titular.Chapas;

        var comps = await db.Competencias.ToDictionaryAsync(c => c.Id, c => c.Nome);
        var secoes = await db.Secoes.ToDictionaryAsync(s => s.Id, s => s.Descricao);
        var folhaComps = await db.FolhaCompetencias.ToDictionaryAsync(c => c.Id, c => c.Nome);
        var divComps = await db.DivergenciaCompetencias.ToDictionaryAsync(c => c.Id, c => c.Nome);

        var lancs = chapas.Count == 0
            ? new List<Lancamento>()
            : await db.Lancamentos.Where(l => chapas.Contains(l.Chapa)).OrderBy(l => l.Data).ToListAsync();

        var folha = chapas.Count == 0
            ? new List<FolhaLancamento>()
            : await db.FolhaLancamentos.Where(l => chapas.Contains(l.Chapa)).OrderBy(l => l.Id).ToListAsync();

        var divs = chapas.Count == 0
            ? new List<DivergenciaLancamento>()
            : await db.DivergenciaLancamentos.Where(l => chapas.Contains(l.Chapa)).OrderBy(l => l.Data).ToListAsync();

        // Eventos de acesso e auditoria são indexados por SAM. Os SAMs vêm dos vínculos do
        // titular (que a resolução por chapa também descobre) somados ao SAM consultado —
        // sem isso o export por chapa saía sem essas seções mesmo havendo vínculo AD, o que
        // tornaria o direito de acesso incompleto.
        var sams = vinculos.Select(v => v.SamAccountName)
            .Concat(string.IsNullOrWhiteSpace(sam) ? Array.Empty<string>() : new[] { sam })
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var eventos = sams.Count == 0
            ? new List<EventoAcesso>()
            : await db.EventosAcesso.Where(e => sams.Contains(e.SamAccountName)).OrderBy(e => e.Utc).ToListAsync();

        // Base do RH (função de confiança) e acessos temporários: por chapa ou pelo nome
        // normalizado dos vínculos — também são dado pessoal guardado sobre a pessoa.
        var norms = vinculos.Select(v => v.NormNome).Where(n => n.Length > 0).Distinct(StringComparer.Ordinal).ToList();

        var auditoria = await AuditoriaDoTitularAsync(db, sams, norms, chapas);
        var funcoes = await db.Titulares.AsNoTracking()
            .Where(t => chapas.Contains(t.Chapa) || norms.Contains(t.NormNome)).OrderBy(t => t.Id).ToListAsync();
        var acessosTemp = norms.Count == 0
            ? new List<AcessoManual>()
            : await db.AcessosManuais.AsNoTracking().Where(a => norms.Contains(a.NormNome)).OrderBy(a => a.Id).ToListAsync();

        // Exclusões manuais: mesma chave de resolução da BASE (chapa ou nome normalizado).
        var chavesChapa = chapas.Select(Texto.ChaveChapa).Where(k => k.Length > 0).ToList();
        var exclusoes = await db.TitularesExcluidosManual.AsNoTracking()
            .Where(m => chavesChapa.Contains(m.ChaveChapa) || norms.Contains(m.NormNome))
            .OrderBy(m => m.Id).ToListAsync();

        var nomeTitular = lancs.FirstOrDefault()?.Nome
            ?? folha.FirstOrDefault()?.Nome
            ?? divs.FirstOrDefault()?.Nome
            ?? vinculos.FirstOrDefault()?.DisplayNameAD
            ?? "";

        return new ExportDto(
            new PessoaDto(
                sams.Count > 0 ? string.Join(", ", sams) : sam,
                vinculos.FirstOrDefault()?.DisplayNameAD,
                vinculos.FirstOrDefault()?.ObjectSid,
                chapas.Count > 0 ? string.Join(", ", chapas) : "",
                nomeTitular),
            vinculos.Select(v => new VinculoDto(v.NormNome, v.SamAccountName, v.DisplayNameAD,
                v.ObjectSid, v.VinculadoPor, v.VinculadoEm)).ToList(),
            lancs.Select(l => new LancamentoDto(
                comps.TryGetValue(l.CompetenciaId, out var cn) ? cn : "",
                l.Chapa, l.Nome, l.Funcao,
                secoes.TryGetValue(l.SecaoId, out var sn) ? sn : "",
                l.Data, l.Minutos)).ToList(),
            folha.Select(l => new FolhaDto(
                folhaComps.TryGetValue(l.FolhaCompetenciaId, out var fn) ? fn : "",
                l.Chapa, l.Nome, l.Funcao, l.Secao, l.Evento, l.Horas, l.Valor)).ToList(),
            divs.Select(l => new DivergenciaDto(
                divComps.TryGetValue(l.DivergenciaCompetenciaId, out var dn) ? dn : "",
                l.Chapa, l.Nome, l.Funcao, l.Secao, l.Data, l.Turno, l.Horario,
                l.ExtraAcima2h, l.Intrajornada, l.Interjornada, l.Dias7SemFolga,
                l.BatidasIncluidas)).ToList(),
            eventos.Select(e => new EventoAcessoDto(e.Utc, e.SamAccountName, e.DisplayName,
                e.Tipo, e.Pagina, e.Recorte)).ToList(),
            auditoria.Select(a => new AuditoriaDto(a.Utc, a.SamAccountName, a.Acao, a.Detalhe)).ToList(),
            funcoes.Select(t => new FuncaoConfiancaDto(t.Chapa, t.Nome, t.Funcao, t.DescricaoSecao,
                t.Situacao, t.Excluido)).ToList(),
            acessosTemp.Select(a => new AcessoTemporarioDto(a.Nome, a.Secoes, a.Motivo, a.ValidoAte,
                a.CriadoEm, a.CriadoPor)).ToList(),
            exclusoes.Select(m => new ExclusaoManualDto(m.ChaveChapa, m.NormNome, m.ExcluidoEm, m.Por)).ToList());
    }

    /// Valida a entrada da anonimização: exatamente um identificador e motivo preenchido.
    /// Devolve o erro 400 ou null quando a entrada é válida.
    internal static IResult? ValidarEntradaAnonimizacao(AnonimizarDto dto)
    {
        var temSam = !string.IsNullOrWhiteSpace(dto.Sam);
        var temChapa = !string.IsNullOrWhiteSpace(dto.Chapa);
        if (temSam == temChapa)
            return Results.Json(new
            {
                erro = "Informe exatamente um: 'sam' (usuário AD) ou 'chapa' (matrícula)."
            }, statusCode: 400);

        // Motivo é o que justifica a operação numa eventual fiscalização: sem ele a
        // trilha registra uma exclusão de dado pessoal sem base declarada.
        if (string.IsNullOrWhiteSpace(dto.Motivo))
            return Results.Json(new { erro = "Campo 'motivo' é obrigatório." }, statusCode: 400);

        return null;
    }

    /// Tamanho máximo de um identificador gravado na trilha (sam ou chapa informados pelo operador).
    internal const int TamanhoMaxIdentificador = 64;

    /// Identificador para a trilha: o valor informado sem espaços, sem `;` nem quebras de linha
    /// (quebrariam o formato chave=valor da trilha) e limitado em tamanho. "-" quando ausente.
    internal static string Identificador(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor)) return "-";
        var limpo = new string(valor.Trim().Where(c => c is not (';' or '\r' or '\n')).ToArray()).Trim();
        if (limpo.Length == 0) return "-";
        return limpo.Length > TamanhoMaxIdentificador ? limpo[..TamanhoMaxIdentificador] : limpo;
    }

    /// A anonimização só roda com `Lgpd:AnonimizacaoHabilitada` explicitamente "true".
    /// Ausente, vazio ou com qualquer outro valor → desligada, sem lançar.
    internal static bool AnonimizacaoHabilitada(IConfiguration cfg)
        => bool.TryParse(cfg["Lgpd:AnonimizacaoHabilitada"]?.Trim(), out var v) && v;

    /// Nome de arquivo seguro: o alvo vem da query string e vai para um header HTTP, então
    /// qualquer coisa fora de [A-Za-z0-9._-] sai (evita CRLF no header e path traversal).
    internal static string Sanitizar(string bruto)
    {
        var limpo = new string(bruto.Where(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-').ToArray());
        return limpo.Length == 0 ? "titular" : limpo;
    }
}
