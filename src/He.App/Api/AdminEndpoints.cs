using System.Globalization;
using System.Text.Json;
using ClosedXML.Excel;
using He.App.Data;
using He.App.Domain;
using He.App.Identity;
using He.App.Services;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace He.App.Api;

public sealed record VincularDto(string Sid, string Sam, string DisplayName, string NormNome);

public static class AdminEndpoints
{
    private static readonly TimeSpan JanelaAdSearch = TimeSpan.FromMinutes(1);

    // Janela deslizante de 1 min por auditor para a busca AD (rate-limit).
    private sealed class JanelaContador
    {
        public DateTime Inicio { get; set; }
        public int Contagem { get; set; }
    }

    private static class F
    {
        public const string Arquivo = "arquivo";
        public const string Arquivos = "arquivos";
        public const string Nome = "nome";
        public const string Inicio = "inicio";
        public const string Fim = "fim";
        public const string Competencia = "competencia";
        public const string Meta = "meta";
    }

    public static void Map(WebApplication app)
    {
        app.MapGet("/api/competencias", async (HeStore store, HttpContext ctx) =>
        {
            ctx.Response.Headers.CacheControl = "no-store";
            var lista = await store.ListarAsync();
            return Results.Ok(lista.Select(c => new
            {
                c.Id,
                c.Nome,
                c.PeriodoInicio,
                c.PeriodoFim,
                c.Ativa,
                c.ImportadaEm
            }));
        }).RequireAuthorization("Auditor");

        var admin = app.MapGroup("/api/admin").RequireAuthorization("Auditor");

        admin.MapGet("/template", () =>
        {
            using var wb = new XLWorkbook();

            // Aba 1: GESTORES POR SEÇÃO
            var wsMapa = wb.AddWorksheet("GESTORES POR SEÇÃO");
            string[] hMapa = { "Seção", "Supervisor", "Gerência", "Diretoria" };
            for (var c = 0; c < hMapa.Length; c++)
            {
                var cell = wsMapa.Cell(1, c + 1);
                cell.Value = hMapa[c];
                cell.Style.Font.Bold = true;
            }
            wsMapa.Cell(2, 1).Value = "SEALM - SERV. ALMOXARIFADO";
            wsMapa.Cell(2, 2).Value = "NOME DO SUPERVISOR";
            wsMapa.Cell(2, 3).Value = "NOME DO GERENTE";
            wsMapa.Cell(2, 4).Value = "NOME DO DIRETOR";
            wsMapa.Row(2).Style.Font.FontColor = XLColor.Gray;

            // Aba 2: EXTRAS
            var wsExtras = wb.AddWorksheet("EXTRAS");
            string[] hExtras = { "Chapa", "Nome", "Função", "Seção", "Supervisor", "Gerência", "Diretoria", "Data", "Duração" };
            for (var c = 0; c < hExtras.Length; c++)
            {
                var cell = wsExtras.Cell(1, c + 1);
                cell.Value = hExtras[c];
                cell.Style.Font.Bold = true;
            }
            wsExtras.Cell(2, 1).Value = "000001";
            wsExtras.Cell(2, 2).Value = "NOME DO COLABORADOR";
            wsExtras.Cell(2, 3).Value = "CARGO";
            wsExtras.Cell(2, 4).Value = "SEALM - SERV. ALMOXARIFADO";
            wsExtras.Cell(2, 5).Value = "NOME DO SUPERVISOR";
            wsExtras.Cell(2, 6).Value = "NOME DO GERENTE";
            wsExtras.Cell(2, 7).Value = "NOME DO DIRETOR";
            wsExtras.Cell(2, 8).Value = "20/09/2026";
            wsExtras.Cell(2, 9).Value = "1:30";
            wsExtras.Row(2).Style.Font.FontColor = XLColor.Gray;

            // Aba 3: FOLHA
            var wsFolha = wb.AddWorksheet("FOLHA");
            string[] hFolha = { "Chapa", "Nome", "Função", "Seção", "Desc. Evento", "Ref. Evento (Horas)", "Valor Evento Total", "MESCOMP", "ANOCOMP" };
            for (var c = 0; c < hFolha.Length; c++)
            {
                var cell = wsFolha.Cell(1, c + 1);
                cell.Value = hFolha[c];
                cell.Style.Font.Bold = true;
            }
            var agora = DateTime.Now;
            wsFolha.Cell(2, 1).Value = "000001";
            wsFolha.Cell(2, 2).Value = "NOME DO COLABORADOR";
            wsFolha.Cell(2, 3).Value = "CARGO";
            wsFolha.Cell(2, 4).Value = "SEÇÃO";
            wsFolha.Cell(2, 5).Value = "HORA EXTRA 60%";
            wsFolha.Cell(2, 6).Value = 10.0;
            wsFolha.Cell(2, 7).Value = 500.00;
            wsFolha.Cell(2, 8).Value = agora.Month;
            wsFolha.Cell(2, 9).Value = agora.Year;
            wsFolha.Row(2).Style.Font.FontColor = XLColor.Gray;

            // Aba 4: DIVERGÊNCIAS
            var wsDiv = wb.AddWorksheet("DIVERGÊNCIAS");
            string[] hDiv = { "Chapa", "Nome", "Seção", "Função", "Horário", "Período",
                "Data", "Dia_Semana", "Batida1", "Batida2", "Batida3", "Batida4",
                "HTrab", "Extra Executadas Acima 2h", "Intrajornada", "Interjornada",
                "7 Dias Sem Folga", "Batidas Incluídas" };
            for (var c = 0; c < hDiv.Length; c++)
            {
                var cell = wsDiv.Cell(1, c + 1);
                cell.Value = hDiv[c];
                cell.Style.Font.Bold = true;
            }
            wsDiv.Cell(2, 1).Value = "000001";
            wsDiv.Cell(2, 2).Value = "NOME DO COLABORADOR";
            wsDiv.Cell(2, 3).Value = "SEÇÃO";
            wsDiv.Cell(2, 4).Value = "CARGO";
            wsDiv.Cell(2, 5).Value = "08:00 - 17:00";
            wsDiv.Cell(2, 6).Value = "20/08/2026 à 19/09/2026";
            wsDiv.Cell(2, 7).Value = "20/08/2026";
            wsDiv.Cell(2, 8).Value = "Quinta";
            wsDiv.Cell(2, 9).Value = "08:00";
            wsDiv.Cell(2, 10).Value = "12:00";
            wsDiv.Cell(2, 11).Value = "13:00";
            wsDiv.Cell(2, 12).Value = "19:30";
            wsDiv.Cell(2, 13).Value = "10:30";
            wsDiv.Cell(2, 14).Value = "02:30";
            wsDiv.Cell(2, 15).Value = "";
            wsDiv.Cell(2, 16).Value = "";
            wsDiv.Cell(2, 17).Value = "";
            wsDiv.Cell(2, 18).Value = 4;
            wsDiv.Row(2).Style.Font.FontColor = XLColor.Gray;

            // Aba 5: GUIA
            var wsGuia = wb.AddWorksheet("GUIA");
            wsGuia.Cell(1, 1).Value = "GUIA DE PREENCHIMENTO DA PLANILHA";
            wsGuia.Cell(1, 1).Style.Font.Bold = true;
            wsGuia.Cell(1, 1).Style.Font.FontSize = 14;

            wsGuia.Cell(3, 1).Value = "Esta planilha tem 4 abas de dados. Preencha as que precisar e importe no painel.";
            wsGuia.Cell(3, 1).Style.Font.Bold = true;

            var r = 5;
            wsGuia.Cell(r, 1).Value = "ABA 1: GESTORES POR SEÇÃO";
            wsGuia.Cell(r, 1).Style.Font.Bold = true;
            wsGuia.Cell(r, 1).Style.Font.FontColor = XLColor.DarkCyan;
            wsGuia.Cell(r + 1, 1).Value = "Define a hierarquia: qual supervisor, gerência e diretoria cada seção pertence.";
            wsGuia.Cell(r + 2, 1).Value = "Colunas: Seção | Supervisor | Gerência | Diretoria";
            wsGuia.Cell(r + 3, 1).Value = "⚠ O nome da seção deve ser IDÊNTICO ao que aparece nas abas EXTRAS e DIVERGÊNCIAS.";
            wsGuia.Cell(r + 3, 1).Style.Font.FontColor = XLColor.DarkGoldenrod;

            r = 10;
            wsGuia.Cell(r, 1).Value = "ABA 2: EXTRAS";
            wsGuia.Cell(r, 1).Style.Font.Bold = true;
            wsGuia.Cell(r, 1).Style.Font.FontColor = XLColor.DarkCyan;
            wsGuia.Cell(r + 1, 1).Value = "Lançamentos de horas extras por colaborador e por dia. Alimenta os rankings e KPIs.";
            wsGuia.Cell(r + 2, 1).Value = "Colunas: Chapa | Nome | Função | Seção | Supervisor | Gerência | Diretoria | Data | Duração";
            wsGuia.Cell(r + 3, 1).Value = "Data no formato DD/MM/AAAA. Duração no formato H:MM (ex: 1:30).";
            wsGuia.Cell(r + 4, 1).Value = "⚠ Se esta aba estiver preenchida, informe Mês de competência, Início e Fim na tela de importação.";
            wsGuia.Cell(r + 4, 1).Style.Font.FontColor = XLColor.DarkGoldenrod;

            r = 16;
            wsGuia.Cell(r, 1).Value = "ABA 3: FOLHA";
            wsGuia.Cell(r, 1).Style.Font.Bold = true;
            wsGuia.Cell(r, 1).Style.Font.FontColor = XLColor.DarkCyan;
            wsGuia.Cell(r + 1, 1).Value = "Dados da folha de pagamento de horas extras. Alimenta a aba Evolução Mensal.";
            wsGuia.Cell(r + 2, 1).Value = "Colunas: Chapa | Nome | Função | Seção | Desc. Evento | Ref. Evento (Horas) | Valor Evento Total | MESCOMP | ANOCOMP";
            wsGuia.Cell(r + 3, 1).Value = "Ref. Evento em horas (número). Valor em reais (número). MESCOMP 1-12. ANOCOMP com 4 dígitos.";

            r = 21;
            wsGuia.Cell(r, 1).Value = "ABA 4: DIVERGÊNCIAS";
            wsGuia.Cell(r, 1).Style.Font.Bold = true;
            wsGuia.Cell(r, 1).Style.Font.FontColor = XLColor.DarkCyan;
            wsGuia.Cell(r + 1, 1).Value = "Registros de divergências de jornada. Alimenta a aba Divergências com indicadores de risco.";
            wsGuia.Cell(r + 2, 1).Value = "Colunas: Chapa | Nome | Seção | Função | Horário | Período | Data | Dia_Semana | Batida1-4 | HTrab | Extra Acima 2h | Intrajornada | Interjornada | 7 Dias Sem Folga | Batidas Incluídas";
            wsGuia.Cell(r + 3, 1).Value = "Nas colunas de divergência, qualquer valor não-vazio conta como 1 ocorrência.";

            r = 26;
            wsGuia.Cell(r, 1).Value = "COMO IMPORTAR";
            wsGuia.Cell(r, 1).Style.Font.Bold = true;
            wsGuia.Cell(r, 1).Style.Font.FontSize = 12;
            wsGuia.Cell(r + 1, 1).Value = "1. Acesse a área administrativa do painel → Importar";
            wsGuia.Cell(r + 2, 1).Value = "2. Selecione o mês de competência (obrigatório se tiver aba EXTRAS)";
            wsGuia.Cell(r + 3, 1).Value = "3. Escolha este arquivo .xlsx e clique em Importar";
            wsGuia.Cell(r + 4, 1).Value = "4. Confira o resultado: abas detectadas, erros, avisos e órfãos";
            wsGuia.Cell(r + 5, 1).Value = "5. Volte ao painel principal e verifique os dados";

            r = 33;
            wsGuia.Cell(r, 1).Value = "DICA: USE IA PARA PREENCHER";
            wsGuia.Cell(r, 1).Style.Font.Bold = true;
            wsGuia.Cell(r, 1).Style.Font.FontSize = 12;
            wsGuia.Cell(r + 1, 1).Value = "Cole o prompt abaixo em uma IA (Claude, ChatGPT, Copilot) junto com seu relatório do sistema de ponto:";
            wsGuia.Cell(r + 2, 1).Style.Font.FontColor = XLColor.Gray;
            wsGuia.Cell(r + 2, 1).Value = "\"Tenho um relatório de horas extras em anexo. Transforme no formato: Chapa | Nome | Função | Seção | Supervisor | Gerência | Diretoria | Data (DD/MM/AAAA) | Duração (H:MM). Gere como tabela para colar no Excel.\"";

            wsGuia.Column(1).Width = 120;

            // Auto-width em todas as abas (exceto GUIA que tem largura fixa)
            foreach (var ws in wb.Worksheets)
                if (ws.Name != "GUIA") ws.Columns().AdjustToContents();

            using var ms = new MemoryStream();
            wb.SaveAs(ms);
            return Results.File(ms.ToArray(),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                "template-horas-extras.xlsx");
        });

        admin.MapDelete("/competencias/{id:int}", async (int id, HttpContext ctx, IAntiforgery af, HeStore store, ICurrentUser cu) =>
        {
            if (await ValidarAntiforgery(af, ctx) is { } err) return err;
            var ok = await store.ExcluirCompetenciaAsync(id, cu.Sam);
            return ok ? Results.NoContent() : Results.NotFound();
        });

        admin.MapGet("/pessoas", async (int? competenciaId, HttpContext ctx, HeStore store, AcessoStore st,
            AcessoService acesso) =>
        {
            ctx.Response.Headers.CacheControl = "no-store";

            var comp = await store.ResolverAsync(competenciaId);
            // Competência pedida e inexistente é erro; sem nenhuma competência ainda (base do RH
            // importada antes da 1ª planilha mensal) a lista sai só com titulares e acessos
            // temporários — senão eles não aparecem para vincular ao AD.
            if (comp is null && competenciaId is not null)
                return Results.Json(new { motivo = "semCompetencia" }, statusCode: 404);

            // União: mapa mensal da competência + titulares da base do RH + acessos manuais vigentes.
            var pessoas = await AcessosEndpoints.PessoasAsync(comp, store, st, acesso.Hoje());
            return Results.Ok(new { competenciaId = comp?.Id, pessoas });
        });

        admin.MapGet("/ad/search", async (string? q, HttpContext ctx, IAdSearch ad, HeStore store,
                ICurrentUser cu, IMemoryCache cache, IConfiguration cfg) =>
            {
                ctx.Response.Headers.CacheControl = "no-store";
                var termo = q?.Trim() ?? "";
                if (termo.Length < 3)
                    return Results.Json(new { erro = "Busca exige ao menos 3 caracteres." }, statusCode: 400);

                // Rate-limit por auditor (busca LDAP é custosa; spec §8/§12). Máximo configurável
                // Auth:AdSearch:MaxPerMinute (default 30) numa janela deslizante de 1 minuto.
                var max = cfg.GetValue("Auth:AdSearch:MaxPerMinute", 30);
                if (max > 0 && AdSearchEstourou(cache, cu.Sam, max))
                    return Results.StatusCode(429);

                var ok = true;
                List<AdCandidato> resultados;
                try
                {
                    resultados = await ad.BuscarAsync(termo);
                }
                catch
                {
                    ok = false;
                    resultados = new List<AdCandidato>();
                }

                await store.GravarAuditoriaAsync(new AuditoriaAdmin
                {
                    Utc = DateTime.UtcNow,
                    SamAccountName = cu.Sam,
                    Acao = "busca-ad",
                    Detalhe = ok ? $"q={termo}; resultados={resultados.Count}" : $"q={termo}; falha"
                });

                if (!ok)
                    return Results.Json(new { erro = "Falha na busca ao AD." }, statusCode: 503);

                return Results.Ok(new
                {
                    q = termo,
                    resultados = resultados.Select(r => new { r.Sid, r.Sam, r.DisplayName })
                });
            });

        admin.MapPost("/import", async (HttpContext ctx, IAntiforgery af,
                ImportacaoService impExtras, FolhaImportacaoService impFolha,
                DivergenciaImportacaoService impDiv, HeStore store, ICurrentUser cu, IMemoryCache cache) =>
        {
            if (await ValidarAntiforgery(af, ctx) is { } err) return err;

            IFormCollection form;
            try { form = await ctx.Request.ReadFormAsync(); }
            catch { return Results.Json(new { erro = "Multipart/form-data inválido." }, statusCode: 400); }

            var arquivo = form.Files.GetFile(F.Arquivo);

            var errArq = ValidarArquivo(arquivo);
            if (errArq is not null)
                return Results.Json(new { erro = errArq }, statusCode: 400);
            var upload = arquivo!;   // ValidarArquivo ja rejeitou null acima
            var errMagic = await ValidarMagicBytesAsync(upload);
            if (errMagic is not null)
                return Results.Json(new { erro = errMagic }, statusCode: 400);
            if (await ValidarPacoteXlsxAsync(upload) is { } errPacote)
                return Results.Json(new { erro = errPacote }, statusCode: 400);
            if (UploadEstourou(cache, cu.Sam))
                return Results.StatusCode(429);

            using var ms = new MemoryStream();
            await upload.OpenReadStream().CopyToAsync(ms);
            ms.Position = 0;

            HashSet<TipoPlanilha> tipos;
            try { tipos = PlanilhaDetector.DetectarTodos(ms); }
            catch { return Results.Json(new { erro = "Arquivo corrompido ou formato inválido." }, statusCode: 400); }

            if (tipos.Count == 0)
                return Results.Json(new { erro = "Nenhuma aba reconhecida. Use o template disponível em GET /api/admin/template." }, statusCode: 400);

            // Ler campos de competência (obrigatórios se EXTRAS presente)
            var nome = form[F.Nome].ToString();
            var inicio = form[F.Inicio].ToString();
            var fim = form[F.Fim].ToString();

            if (string.IsNullOrWhiteSpace(nome) || string.IsNullOrWhiteSpace(inicio) || string.IsNullOrWhiteSpace(fim))
            {
                var meta = form[F.Meta].ToString();
                if (!string.IsNullOrWhiteSpace(meta))
                {
                    try
                    {
                        using var doc = JsonDocument.Parse(meta);
                        var r = doc.RootElement;
                        if (r.TryGetProperty("nome", out var pn)) nome = pn.GetString();
                        if (r.TryGetProperty("inicio", out var pi)) inicio = pi.GetString();
                        if (r.TryGetProperty("fim", out var pf)) fim = pf.GetString();
                    }
                    catch
                    {
                        return Results.Json(new { erro = "Campo 'meta' com JSON inválido." }, statusCode: 400);
                    }
                }
            }

            DateOnly ini = default, f = default;
            nome = nome?.Trim() ?? "";

            if (tipos.Contains(TipoPlanilha.Extras))
            {
                if (nome.Length == 0)
                    return Results.Json(new { erro = "Campo 'nome' é obrigatório quando a planilha contém dados de extras." }, statusCode: 400);
                if (!TentarData(inicio, out ini) || !TentarData(fim, out f))
                    return Results.Json(new { erro = "Datas 'inicio'/'fim' inválidas (esperado yyyy-MM-dd)." }, statusCode: 400);
                if (f < ini)
                    return Results.Json(new { erro = "'fim' deve ser maior ou igual a 'inicio'." }, statusCode: 400);
            }

            object? extrasRes = null, folhaRes = null, divRes = null;
            var abasDetectadas = new List<string>();
            var extrasRecusado = false;

            // EXTRAS
            if (tipos.Contains(TipoPlanilha.Extras))
            {
                abasDetectadas.Add("EXTRAS");
                ms.Position = 0;
                var rE = await impExtras.ImportarAsync(ms, nome, ini, f, cu.Sam);
                extrasRecusado = !rE.Sucesso;
                extrasRes = new
                {
                    sucesso = rE.Sucesso,
                    erro = rE.Erro,
                    competenciaId = rE.CompetenciaId,
                    secoes = rE.Secoes,
                    lancamentos = rE.Lancamentos,
                    erros = rE.Erros,
                    avisos = rE.Avisos,
                    orfaos = rE.Orfaos,
                };
            }

            // FOLHA
            if (tipos.Contains(TipoPlanilha.Folha))
            {
                abasDetectadas.Add("FOLHA");
                ms.Position = 0;
                var rF = await impFolha.ImportarAsync(ms, null, cu.Sam);
                folhaRes = new
                {
                    sucesso = rF.Sucesso,
                    competencia = rF.Competencia,
                    lancamentos = rF.Lancamentos,
                    colaboradores = rF.Colaboradores,
                    horas = rF.Horas,
                    valor = rF.Valor,
                    erros = rF.Erros,
                    avisos = rF.Avisos,
                };
            }

            // DIVERGÊNCIAS
            if (tipos.Contains(TipoPlanilha.Divergencias))
            {
                abasDetectadas.Add("DIVERGÊNCIAS");
                var ativa = await store.AtivaAsync();
                if (extrasRecusado)
                {
                    divRes = DivergenciaJson(DivergenciaImportacaoService.RecusadaPorExtras());
                }
                else if (ativa is null)
                {
                    divRes = new
                    {
                        sucesso = false,
                        erro = (string?)null,
                        competencia = (string?)null,
                        lancamentos = 0,
                        colaboradores = 0,
                        erros = new List<string> { "Nenhuma competência ativa. Importe primeiro a planilha de extras." },
                        avisos = new List<string>(),
                    };
                }
                else
                {
                    ms.Position = 0;
                    var rD = await impDiv.ImportarAsync(ms, ativa.Id, ativa.PeriodoInicio, ativa.PeriodoFim, cu.Sam);
                    divRes = DivergenciaJson(rD);
                }
            }

            return Results.Ok(new
            {
                extras = extrasRes,
                folha = folhaRes,
                divergencias = divRes,
                abasDetectadas,
            });
        });

        admin.MapPost("/folha/import", async (HttpContext ctx, IAntiforgery af,
                FolhaImportacaoService imp, ICurrentUser cu, IMemoryCache cache) =>
        {
            if (await ValidarAntiforgery(af, ctx) is { } err) return err;

            IFormCollection form;
            try
            {
                form = await ctx.Request.ReadFormAsync();
            }
            catch
            {
                return Results.Json(new { erro = "Multipart/form-data inválido." }, statusCode: 400);
            }

            var arquivo = form.Files.GetFile(F.Arquivo);
            var competencia = form[F.Competencia].ToString();

            var errArq = ValidarArquivo(arquivo);
            if (errArq is not null)
                return Results.Json(new { erro = errArq }, statusCode: 400);
            var upload = arquivo!;   // ValidarArquivo ja rejeitou null acima
            var errMagic = await ValidarMagicBytesAsync(upload);
            if (errMagic is not null)
                return Results.Json(new { erro = errMagic }, statusCode: 400);
            if (await ValidarPacoteXlsxAsync(upload) is { } errPacote)
                return Results.Json(new { erro = errPacote }, statusCode: 400);
            if (UploadEstourou(cache, cu.Sam))
                return Results.StatusCode(429);

            using var stream = upload.OpenReadStream();
            var res = await imp.ImportarAsync(stream, string.IsNullOrWhiteSpace(competencia) ? null : competencia, cu.Sam);

            if (!res.Sucesso)
                return Results.Json(new { erro = res.Erro ?? "Falha na importação.", erros = res.Erros }, statusCode: 400);

            return Results.Ok(new
            {
                folhaCompetenciaId = res.FolhaCompetenciaId,
                competencia = res.Competencia,
                lancamentos = res.Lancamentos,
                colaboradores = res.Colaboradores,
                horas = res.Horas,
                valor = res.Valor,
                erros = res.Erros,
                avisos = res.Avisos
            });
        });

        admin.MapGet("/folha/competencias", async (HttpContext ctx, HeStore store) =>
        {
            ctx.Response.Headers.CacheControl = "no-store";
            var lista = await store.ListarFolhaCompetenciasAsync();
            return Results.Ok(lista.Select(c => new { c.Id, c.Nome, c.Ano, c.Mes, c.ImportadaEm }));
        });

        admin.MapDelete("/folha/competencias/{id:int}", async (int id, HttpContext ctx, IAntiforgery af,
                HeStore store, ICurrentUser cu) =>
        {
            if (await ValidarAntiforgery(af, ctx) is { } err) return err;
            var ok = await store.ExcluirFolhaCompetenciaAsync(id, cu.Sam);
            return ok ? Results.NoContent() : Results.NotFound();
        });

        admin.MapPost("/divergencias/import", async (HttpContext ctx, IAntiforgery af,
                DivergenciaImportacaoService imp, HeStore store, ICurrentUser cu, IMemoryCache cache) =>
        {
            if (await ValidarAntiforgery(af, ctx) is { } err) return err;

            IFormCollection form;
            try { form = await ctx.Request.ReadFormAsync(); }
            catch { return Results.Json(new { erro = "Multipart/form-data inválido." }, statusCode: 400); }

            var arquivo = form.Files.GetFile(F.Arquivo);

            var errArq = ValidarArquivo(arquivo);
            if (errArq is not null)
                return Results.Json(new { erro = errArq }, statusCode: 400);
            var upload = arquivo!;   // ValidarArquivo ja rejeitou null acima
            var errMagic = await ValidarMagicBytesAsync(upload);
            if (errMagic is not null)
                return Results.Json(new { erro = errMagic }, statusCode: 400);
            if (await ValidarPacoteXlsxAsync(upload) is { } errPacote)
                return Results.Json(new { erro = errPacote }, statusCode: 400);
            if (UploadEstourou(cache, cu.Sam))
                return Results.StatusCode(429);

            var ativa = await store.AtivaAsync();
            if (ativa is null)
                return Results.Json(new { erro = "Nenhuma competência ativa. Importe primeiro a planilha de extras." }, statusCode: 400);

            using var stream = upload.OpenReadStream();
            var res = await imp.ImportarAsync(stream, ativa.Id, ativa.PeriodoInicio, ativa.PeriodoFim, cu.Sam);

            if (!res.Sucesso)
                return Results.Json(new { erro = res.Erro ?? "Falha na importação.", erros = res.Erros }, statusCode: 400);

            return Results.Ok(new
            {
                divergenciaCompetenciaId = res.DivergenciaCompetenciaId,
                competencia = res.Competencia,
                lancamentos = res.Lancamentos,
                colaboradores = res.Colaboradores,
                erros = res.Erros,
                avisos = res.Avisos,
            });
        });

        admin.MapGet("/divergencias/competencias", async (HttpContext ctx, HeStore store) =>
        {
            ctx.Response.Headers.CacheControl = "no-store";
            var lista = await store.ListarDivergenciaCompetenciasAsync();
            return Results.Ok(lista.Select(c => new { c.Id, c.Nome, c.PeriodoInicio, c.PeriodoFim, c.ImportadaEm, c.CompetenciaId }));
        });

        admin.MapDelete("/divergencias/competencias/{id:int}", async (int id, HttpContext ctx, IAntiforgery af,
                HeStore store, ICurrentUser cu) =>
        {
            if (await ValidarAntiforgery(af, ctx) is { } err) return err;
            var ok = await store.ExcluirDivergenciaCompetenciaAsync(id, cu.Sam);
            return ok ? Results.NoContent() : Results.NotFound();
        });

        admin.MapPost("/import-unificado", async (HttpContext ctx, IAntiforgery af,
                ImportacaoService impExtras, FolhaImportacaoService impFolha,
                DivergenciaImportacaoService impDiv, HeStore store, ICurrentUser cu, IMemoryCache cache) =>
        {
            if (await ValidarAntiforgery(af, ctx) is { } err) return err;

            IFormCollection form;
            try { form = await ctx.Request.ReadFormAsync(); }
            catch { return Results.Json(new { erro = "Multipart/form-data inválido." }, statusCode: 400); }

            var nome = form[F.Nome].ToString().Trim();
            var inicio = form[F.Inicio].ToString();
            var fim = form[F.Fim].ToString();
            var competencia = form[F.Competencia].ToString();

            var arquivos = form.Files.GetFiles(F.Arquivos);
            if (arquivos.Count == 0)
                return Results.Json(new { erro = "Nenhum arquivo enviado." }, statusCode: 400);
            if (arquivos.Count > 3)
                return Results.Json(new { erro = "Máximo de 3 arquivos permitidos." }, statusCode: 400);

            if (UploadEstourou(cache, cu.Sam))
                return Results.StatusCode(429);

            var resultados = new List<object>();
            var tiposEncontrados = new HashSet<TipoPlanilha>();
            var pendentes = new List<(string Arquivo, TipoPlanilha Tipo, MemoryStream Conteudo)>();

            // Fase 1: detecta cada arquivo sem gravar nada.
            foreach (var arq in arquivos)
            {
                if (arq.Length > 50_000_000)
                {
                    resultados.Add(new { arquivo = arq.FileName, tipo = "Erro", erro = "Arquivo excede 50 MB." });
                    continue;
                }
                if (await ValidarPacoteXlsxAsync(arq) is { } errPacote)
                {
                    resultados.Add(new { arquivo = arq.FileName, tipo = "Erro", erro = errPacote });
                    continue;
                }

                var ms = new MemoryStream();
                await arq.CopyToAsync(ms);
                ms.Position = 0;

                TipoPlanilha tipo;
                try { tipo = PlanilhaDetector.Detectar(ms); ms.Position = 0; }
                catch { ms.Dispose(); resultados.Add(new { arquivo = arq.FileName, tipo = "Erro", erro = "Arquivo corrompido." }); continue; }

                if (tipo == TipoPlanilha.Desconhecido)
                {
                    ms.Dispose();
                    resultados.Add(new { arquivo = arq.FileName, tipo = "Desconhecido", erro = "Tipo não reconhecido." });
                    continue;
                }

                if (tiposEncontrados.Contains(tipo))
                {
                    ms.Dispose();
                    resultados.Add(new { arquivo = arq.FileName, tipo = tipo.ToString(), erro = $"Tipo duplicado ({tipo})." });
                    continue;
                }
                tiposEncontrados.Add(tipo);
                pendentes.Add((arq.FileName, tipo, ms));
            }

            // Fase 2: extras e folha antes de divergências, qualquer que seja a ordem do envio.
            // Divergência só grava depois de saber se o extras do mesmo envio foi recusado.
            var extrasRecusado = false;
            foreach (var p in pendentes.OrderBy(p => p.Tipo == TipoPlanilha.Divergencias))
            {
                using var ms = p.Conteudo;
                switch (p.Tipo)
                {
                    case TipoPlanilha.Extras:
                        if (nome.Length == 0)
                        {
                            resultados.Add(new { arquivo = p.Arquivo, tipo = "Extras", erro = "Campo 'nome' é obrigatório para planilha de extras." });
                            break;
                        }
                        if (!TentarData(inicio, out var ini) || !TentarData(fim, out var f))
                        {
                            resultados.Add(new { arquivo = p.Arquivo, tipo = "Extras", erro = "Datas 'inicio'/'fim' inválidas." });
                            break;
                        }
                        var rExtras = await impExtras.ImportarAsync(ms, nome, ini, f, cu.Sam);
                        extrasRecusado = !rExtras.Sucesso;
                        resultados.Add(new { arquivo = p.Arquivo, tipo = "Extras", sucesso = rExtras.Sucesso, lancamentos = rExtras.Lancamentos, secoes = rExtras.Secoes, erros = rExtras.Erros, avisos = rExtras.Avisos, erro = rExtras.Erro });
                        break;

                    case TipoPlanilha.Folha:
                        var rFolha = await impFolha.ImportarAsync(ms, string.IsNullOrWhiteSpace(competencia) ? null : competencia, cu.Sam);
                        resultados.Add(new { arquivo = p.Arquivo, tipo = "Folha", sucesso = rFolha.Sucesso, lancamentos = rFolha.Lancamentos, colaboradores = rFolha.Colaboradores, erros = rFolha.Erros, avisos = rFolha.Avisos, erro = rFolha.Erro });
                        break;

                    case TipoPlanilha.Divergencias:
                        if (extrasRecusado)
                        {
                            resultados.Add(new { arquivo = p.Arquivo, tipo = "Divergências", sucesso = false, erro = DivergenciaImportacaoService.RecusadaPorExtras().Erro });
                            break;
                        }
                        var ativa = await store.AtivaAsync();
                        if (ativa is null)
                        {
                            resultados.Add(new { arquivo = p.Arquivo, tipo = "Divergências", erro = "Importe extras primeiro (necessária competência ativa)." });
                            break;
                        }
                        var rDiv = await impDiv.ImportarAsync(ms, ativa.Id, ativa.PeriodoInicio, ativa.PeriodoFim, cu.Sam);
                        resultados.Add(new { arquivo = p.Arquivo, tipo = "Divergências", sucesso = rDiv.Sucesso, lancamentos = rDiv.Lancamentos, colaboradores = rDiv.Colaboradores, erros = rDiv.Erros, avisos = rDiv.Avisos, erro = rDiv.Erro });
                        break;
                }
            }

            return Results.Ok(new { resultados });
        });

        // Fora do grupo "admin" (Auditor-only) de propósito: auditor e gestor acessam, cada
        // um no seu recorte — mesmo padrão de /api/dados. Autorização mínima vem do
        // FallbackPolicy (usuário autenticado); o escopo real é aplicado dentro do handler.
        app.MapGet("/api/admin/evolucao", async (int[]? comp, string? dir, string? ger, string? sup,
                EvolucaoService evo, HttpContext ctx, IAuthorizationService authz, HeStore store, ICurrentUser cu,
                AcessoService acesso) =>
        {
            ctx.Response.Headers.CacheControl = "no-store";

            var ehAuditor = (await authz.AuthorizeAsync(ctx.User, "Auditor")).Succeeded;
            string? escopoPessoa = null;
            EscopoPessoa? escopo = null;
            if (!ehAuditor)
            {
                var vinculo = await store.PorSidAsync(cu.Sid);
                if (vinculo is null)
                    return Results.Json(new { motivo = "semVinculo" }, statusCode: 403);
                escopoPessoa = vinculo.NormNome;
                // Sem competência: o escopo por seção vem só de titular/acesso temporário. O mapa
                // mensal continua valendo linha a linha pelo nome (regra anterior, sem regressão).
                escopo = await acesso.EscopoAsync(vinculo.NormNome, competenciaId: null);
            }

            var payload = await evo.MontarAsync(comp, dir, ger, sup, escopoPessoa, escopo);
            if (payload is null)
                return Results.Json(new { motivo = "semFolha" }, statusCode: 404);

            return Results.Ok(payload);
        });

        admin.MapPost("/vinculos", async (VincularDto d, HttpContext ctx, IAntiforgery af, HeStore store, ICurrentUser cu) =>
        {
            if (await ValidarAntiforgery(af, ctx) is { } err) return err;

            if (d is null
                || string.IsNullOrWhiteSpace(d.Sid) || string.IsNullOrWhiteSpace(d.Sam)
                || string.IsNullOrWhiteSpace(d.DisplayName) || string.IsNullOrWhiteSpace(d.NormNome))
                return Results.Json(new { erro = "Campos obrigatórios: sid, sam, displayName, normNome." }, statusCode: 400);

            var norm = Texto.Norm(d.NormNome);
            if (norm.Length == 0)
                return Results.Json(new { erro = "normNome inválido." }, statusCode: 400);

            try
            {
                await store.VincularAsync(d.Sid.Trim(), d.Sam.Trim(), d.DisplayName.Trim(), norm, cu.Sam);
            }
            catch (DbUpdateException)
            {
                return Results.Json(new { erro = "SID ou nome já vinculado a outro gestor." }, statusCode: 409);
            }

            // Trilha de "vincular" consolidada no endpoint (DesvincularAsync já grava a dela).
            await store.GravarAuditoriaAsync(new AuditoriaAdmin
            {
                Utc = DateTime.UtcNow,
                SamAccountName = d.Sam.Trim(),
                Acao = "vincular",
                Detalhe = $"norm={norm}; por={cu.Sam}"
            });

            return Results.NoContent();
        });

        admin.MapDelete("/vinculos/{sid}", async (string sid, HttpContext ctx, IAntiforgery af, HeStore store, ICurrentUser cu) =>
        {
            if (await ValidarAntiforgery(af, ctx) is { } err) return err;

            await store.DesvincularAsync(sid, cu.Sam);
            return Results.NoContent();
        });

        admin.MapGet("/relatorio", async (int? competenciaId, HttpContext ctx, HeStore store,
                RelatorioService rel, ICurrentUser cu) =>
            {
                ctx.Response.Headers.CacheControl = "no-store";
                var id = competenciaId ?? (await store.AtivaAsync())?.Id;
                if (id is null)
                    return Results.Json(new { motivo = "semCompetencia" }, statusCode: 404);

                var relatorio = await rel.MontarAsync(id.Value);
                if (relatorio is null)
                    return Results.Json(new { motivo = "semCompetencia" }, statusCode: 404);

                await store.GravarAuditoriaAsync(new AuditoriaAdmin
                {
                    Utc = DateTime.UtcNow,
                    SamAccountName = cu.Sam,
                    Acao = "relatorio",
                    Detalhe = $"competenciaId={id}"
                });

                return Results.Ok(relatorio);
            });

        admin.MapGet("/relatorio.xlsx", async (int? competenciaId, HttpContext ctx, HeStore store,
                RelatorioService rel, ICurrentUser cu) =>
            {
                ctx.Response.Headers.CacheControl = "no-store";
                var id = competenciaId ?? (await store.AtivaAsync())?.Id;
                if (id is null)
                    return Results.Json(new { motivo = "semCompetencia" }, statusCode: 404);

                var relatorio = await rel.MontarAsync(id.Value);
                if (relatorio is null)
                    return Results.Json(new { motivo = "semCompetencia" }, statusCode: 404);

                await store.GravarAuditoriaAsync(new AuditoriaAdmin
                {
                    Utc = DateTime.UtcNow,
                    SamAccountName = cu.Sam,
                    Acao = "relatorio",
                    Detalhe = $"competenciaId={id}; xlsx"
                });

                var bytes = XlsxDe(relatorio);
                var nomeArq = $"relatorio-{relatorio.Competencia.Nome.Replace('/', '-')}-{relatorio.Competencia.PeriodoInicio:yyyyMM}.xlsx";
                return Results.File(bytes,
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", nomeArq);
            });

        // Snapshot consistente (VACUUM INTO) do SQLite em Backup:Dir, via BackupService
        // (mesma rotina do backup agendado). Exige banco em arquivo real — não roda em :memory:.
        admin.MapGet("/backup", async (HttpContext ctx, BackupService backup, ICurrentUser cu) =>
        {
            ctx.Response.Headers.CacheControl = "no-store";
            try
            {
                var destino = await backup.ExecutarAsync(cu.Sam);
                return Results.File(destino, "application/octet-stream", Path.GetFileName(destino));
            }
            catch (InvalidOperationException ex)
            {
                return Results.Json(new { erro = ex.Message }, statusCode: 500);
            }
        });
    }

    // Mesmo formato nos dois uploads: `sucesso`/`erro` no topo, como no bloco de extras.
    private static object DivergenciaJson(DivergenciaImportacaoResultadoDto r) => new
    {
        sucesso = r.Sucesso,
        erro = r.Erro,
        competencia = r.Competencia,
        lancamentos = r.Lancamentos,
        colaboradores = r.Colaboradores,
        erros = r.Erros,
        avisos = r.Avisos,
    };

    private static bool TentarData(string? s, out DateOnly data)
    {
        data = default;
        return !string.IsNullOrWhiteSpace(s)
            && (DateOnly.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out data)
                || DateOnly.TryParseExact(s, "dd/MM/yyyy", CultureInfo.GetCultureInfo("pt-BR"),
                    DateTimeStyles.None, out data));
    }

    // Retorna true quando o auditor já atingiu Auth:AdSearch:MaxPerMinute na janela deslizante
    // de 1 min; incrementa o contador caso contrário (mesmo padrão de cache do /api/audit).
    internal static bool AdSearchEstourou(IMemoryCache cache, string sam, int max)
    {
        var chave = "adsearch:" + sam;
        var agora = DateTime.UtcNow;
        if (!cache.TryGetValue(chave, out JanelaContador? janela) || janela is null
            || agora - janela.Inicio >= JanelaAdSearch)
            janela = new JanelaContador { Inicio = agora, Contagem = 0 };

        if (janela.Contagem >= max)
            return true;

        janela.Contagem++;
        cache.Set(chave, janela, JanelaAdSearch + TimeSpan.FromSeconds(5));
        return false;
    }

    private static byte[] XlsxDe(RelatorioDto rel)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Relatório");

        string[] h = { "Pessoa", "Níveis", "Nº seções", "Extras (min)", "Vínculo (sam)", "Sessões",
            "Eventos", "Tentativas", "Minutos total", "Primeiro acesso", "Último acesso", "Status" };
        for (var c = 0; c < h.Length; c++) ws.Cell(1, c + 1).Value = h[c];

        var r = 2;
        foreach (var l in rel.Linhas)
        {
            ws.Cell(r, 1).Value = l.Pessoa;
            ws.Cell(r, 2).Value = string.Join(", ", l.Niveis);
            ws.Cell(r, 3).Value = l.NumeroSecoes;
            ws.Cell(r, 4).Value = l.ExtrasMinutosNaArea;
            ws.Cell(r, 5).Value = l.Vinculo ?? "";
            ws.Cell(r, 6).Value = l.Sessoes;
            ws.Cell(r, 7).Value = l.Eventos;
            ws.Cell(r, 8).Value = l.Tentativas;
            ws.Cell(r, 9).Value = l.MinutosTotal;
            ws.Cell(r, 10).Value = l.PrimeiroAcesso?.ToString("yyyy-MM-dd HH:mm") ?? "";
            ws.Cell(r, 11).Value = l.UltimoAcesso?.ToString("yyyy-MM-dd HH:mm") ?? "";
            ws.Cell(r, 12).Value = l.Status;
            r++;
        }

        ws.Columns(1, 12).AdjustToContents();
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    private static readonly byte[] ZipMagic = { 0x50, 0x4B, 0x03, 0x04 };

    // Limites contra zip bomb: o total declarado no diretório central e a razão de compressão
    // por entrada. Um .xlsx real comprime algo perto de 5-20x; 100x já é anomalia.
    internal const long MaxDescomprimidoBytes = 200_000_000;
    internal const long MaxRazaoCompressao = 100;
    private const string ErroDescomprimidoExcedido =
        "Arquivo excede o limite de 200 MB descompactado.";
    private const string ErroRazaoCompressao =
        "Arquivo rejeitado: taxa de compressão suspeita no conteúdo descompactado.";

    internal static string? ValidarArquivo(IFormFile? arquivo)
    {
        if (arquivo is null || arquivo.Length == 0)
            return "Anexe o arquivo .xlsx no campo correspondente.";
        if (arquivo.Length > 50_000_000)
            return "Arquivo excede o limite de 50 MB.";
        var ct = arquivo.ContentType ?? "";
        if (!ct.Contains("spreadsheetml", StringComparison.OrdinalIgnoreCase)
            && !ct.Contains("openxmlformats", StringComparison.OrdinalIgnoreCase)
            && !ct.Contains("octet-stream", StringComparison.OrdinalIgnoreCase)
            && !ct.Contains("zip", StringComparison.OrdinalIgnoreCase))
            return $"Tipo de arquivo não aceito: '{ct}'. Envie um .xlsx.";
        return null;
    }

    internal static async Task<string?> ValidarMagicBytesAsync(IFormFile arquivo)
    {
        var peek = arquivo.OpenReadStream();
        try
        {
            var buf = new byte[4];
            var lidos = await peek.ReadAsync(buf.AsMemory(0, 4));
            if (lidos < 4 || !buf.AsSpan().SequenceEqual(ZipMagic))
                return "Arquivo não é um .xlsx válido (cabeçalho incorreto).";
            return null;
        }
        finally
        {
            if (peek.CanSeek) peek.Position = 0;
            else peek.Dispose();
        }
    }

    internal static bool UploadEstourou(IMemoryCache cache, string sam)
    {
        var chave = "upload:" + sam;
        var agora = DateTime.UtcNow;
        var janela = TimeSpan.FromHours(1);
        if (!cache.TryGetValue(chave, out JanelaContador? j) || j is null
            || agora - j.Inicio >= janela)
            j = new JanelaContador { Inicio = agora, Contagem = 0 };

        if (j.Contagem >= 5)
            return true;

        j.Contagem++;
        cache.Set(chave, j, janela + TimeSpan.FromMinutes(5));
        return false;
    }

    // Lê só o diretório central (sem descomprimir o conteúdo): síncrono por natureza, o Task
    // existe para casar com as chamadas async de validação de magic bytes.
    internal static Task<string?> ValidarPacoteXlsxAsync(IFormFile arquivo)
        => Task.FromResult(ValidarPacoteXlsx(arquivo));

    private static string? ValidarPacoteXlsx(IFormFile arquivo)
    {
        using var fluxo = arquivo.OpenReadStream();
        try
        {
            using var pacote = new System.IO.Compression.ZipArchive(
                fluxo, System.IO.Compression.ZipArchiveMode.Read, leaveOpen: true);
            return VerificarEntradasZip(pacote.Entries);
        }
        catch (InvalidDataException)
        {
            return "Arquivo não é um .xlsx válido (estrutura ZIP corrompida).";
        }
    }

    private static string? VerificarEntradasZip(IEnumerable<System.IO.Compression.ZipArchiveEntry> entradas)
    {
        long totalDescomprimido = 0;
        foreach (var entrada in entradas)
        {
            totalDescomprimido += entrada.Length;
            if (totalDescomprimido > MaxDescomprimidoBytes)
                return ErroDescomprimidoExcedido;
            if (RazaoCompressaoAbsurda(entrada))
                return ErroRazaoCompressao;
        }
        return null;
    }

    private static bool RazaoCompressaoAbsurda(System.IO.Compression.ZipArchiveEntry entrada)
    {
        // Entrada que declara bytes descomprimidos sem nenhum byte comprimido não é válida.
        if (entrada.CompressedLength == 0)
            return entrada.Length > 0;
        return entrada.Length / entrada.CompressedLength > MaxRazaoCompressao;
    }

    internal static async Task<IResult?> ValidarAntiforgery(IAntiforgery af, HttpContext ctx)
    {
        try { await af.ValidateRequestAsync(ctx); return null; }
        catch (AntiforgeryValidationException)
        { return Results.Json(new { erro = "Token antiforgery ausente ou inválido." }, statusCode: 400); }
    }
}
