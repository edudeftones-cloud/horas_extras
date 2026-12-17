using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using ClosedXML.Excel;
using He.App.Data;
using He.App.Domain;
using He.App.Identity;
using He.App.Tests;
using He.App.Tests.Fakes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

public class AdminApiTests
{
    private const string Ger = "GERENTE EXEMPLO";

    [Fact]
    public async Task Import_auditor_cria_competencia_ativa_relinka_e_reporta_orfaos()
    {
        using var host = await CriarAsync();
        // Vínculo pré-existente (NormNome casa com líder da nova planilha → permanece) e
        // um vínculo cujo NormNome não lidera mais (→ órfão reportado, não removido).
        await SeedVinculoAsync(host.Factory, "S-1-5-21-x-2001", "gerente.exemplo", Texto.Norm(Ger));
        await SeedVinculoAsync(host.Factory, "S-1-5-21-x-2002", "fulana.ad", Texto.Norm("FULANA DE TAL SUMIU"));

        var xlsx = new XlsxBuilder()
            .ComMapa(("SECAO ALFA", "SUP A", Ger, "DIR A"))
            .ComExtras(
                ("000001", "JOAO", "F", "SECAO ALFA", "SUP A", Ger, "DIR A", "20/08/2026", "1:00"),
                ("000002", "MARIA", "F", "SECAO ALFA", "SUP A", Ger, "DIR A", "21/08/2026", "2:00"))
            .Gerar().ToArray();

        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var r = await c.ImportarAsync("/api/admin/import", "Setembro/2026", "2026-08-20", "2026-09-19", xlsx);
        Assert.Equal(200, (int)r.StatusCode);
        using var doc = Json(await r.Content.ReadAsStringAsync());
        var root = doc.RootElement;
        Assert.Contains("EXTRAS", root.GetProperty("abasDetectadas").EnumerateArray()
            .Select(a => a.GetString()));
        var extras = root.GetProperty("extras");
        var compId = extras.GetProperty("competenciaId").GetInt32();
        Assert.Equal(1, extras.GetProperty("secoes").GetInt32());
        Assert.Equal(2, extras.GetProperty("lancamentos").GetInt32());
        Assert.Empty(extras.GetProperty("erros").EnumerateArray());
        Assert.Empty(extras.GetProperty("avisos").EnumerateArray());

        // Órfão: vínculo cujo NormNome não lidera na nova ativa (mantido + reportado).
        var orfaos = extras.GetProperty("orfaos").EnumerateArray()
            .Select(o => o.GetProperty("normNome").GetString()!).ToList();
        Assert.Contains(Texto.Norm("FULANA DE TAL SUMIU"), orfaos);
        Assert.DoesNotContain(Texto.Norm(Ger), orfaos);

        using (var scope = host.Factory.Services.CreateScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<HeStore>();
            var ativa = (await store.AtivaAsync())!;
            Assert.Equal(compId, ativa.Id);
            Assert.Equal("Setembro/2026", ativa.Nome);
            Assert.True(ativa.Ativa);
            // Vínculo pré-existente sobrevive (relink por NormNome) e o órfão não é removido.
            Assert.NotNull(await store.PorNormNomeAsync(Texto.Norm(Ger)));
            Assert.NotNull(await store.PorNormNomeAsync(Texto.Norm("FULANA DE TAL SUMIU")));
        }

        var pessoas = await c.GetAsync("/api/admin/pessoas?competenciaId=" + compId);
        Assert.Equal(200, (int)pessoas.StatusCode);
        using var docP = Json(await pessoas.Content.ReadAsStringAsync());
        var lista = docP.RootElement.GetProperty("pessoas").EnumerateArray().ToList();
        var lourdes = lista.Single(p => p.GetProperty("normNome").GetString() == Texto.Norm(Ger));
        Assert.Equal("vinculado", lourdes.GetProperty("status").GetString());
        Assert.Equal("gerente.exemplo", lourdes.GetProperty("vinculo").GetProperty("sam").GetString());
        Assert.Contains("Gerente", lourdes.GetProperty("niveis").EnumerateArray().Select(n => n.GetString()));
    }

    [Fact]
    public async Task Relatorio_status_tentativas_sem_sucesso_e_ordenacao()
    {
        using var host = await CriarAsync();
        await SeedCompetenciaAsync(host.Factory, CenarioRelatorio());
        await SeedVinculoAsync(host.Factory, "S-1-5-21-x-3001", "ana.painel", "ANA SUPERVISORA");
        await SeedVinculoAsync(host.Factory, "S-1-5-21-x-3002", "deb.painel", "DEBORA SUPERVISORA");
        // BIA vinculada e sem eventos: também "Não acessou", mas com 0 tentativas.
        await SeedVinculoAsync(host.Factory, "S-1-5-21-x-3003", "bia.painel", "BIA GERENTE");

        using var scope = host.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var compId = (await db.Competencias.AsNoTracking().SingleAsync(c => c.Nome == "Setembro/2026")).Id;
        var t0 = DateTime.UtcNow;
        db.EventosAcesso.AddRange(
            // login bem-sucedido (porta de login) NÃO é tentativa; ana acessou sem falha.
            new EventoAcesso { Utc = t0, SamAccountName = "ana.painel", DisplayName = "Ana", Tipo = "login", Pagina = "login" },
            new EventoAcesso { Utc = t0.AddSeconds(5), SamAccountName = "ana.painel", DisplayName = "Ana", Tipo = "open", CompetenciaId = compId },
            new EventoAcesso { Utc = t0.AddMinutes(5), SamAccountName = "ana.painel", DisplayName = "Ana", Tipo = "heartbeat", CompetenciaId = compId },
            // tentativa não tem CompetenciaId (porta de login) e NÃO colapsa em acesso.
            new EventoAcesso { Utc = t0.AddMinutes(1), SamAccountName = "deb.painel", DisplayName = "Deb", Tipo = "tentativa", Pagina = "login" });
        await db.SaveChangesAsync();

        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var r = await c.GetAsync("/api/admin/relatorio?competenciaId=" + compId);
        Assert.Equal(200, (int)r.StatusCode);
        using var doc = Json(await r.Content.ReadAsStringAsync());
        var rel = doc.RootElement;
        Assert.Equal(compId, rel.GetProperty("competencia").GetProperty("id").GetInt32());
        Assert.True(rel.GetProperty("janelaDisponibilidade").GetProperty("ativa").GetBoolean());

        var linhas = rel.GetProperty("linhas").EnumerateArray().ToList();
        var ana = linhas.Single(l => l.GetProperty("normNome").GetString() == "ANA SUPERVISORA");
        Assert.Equal("Acessou", ana.GetProperty("status").GetString());
        Assert.Equal("ana.painel", ana.GetProperty("vinculo").GetString());
        Assert.True(ana.GetProperty("sessoes").GetInt32() >= 1);
        Assert.Equal(60, ana.GetProperty("extrasMinutosNaArea").GetInt32());
        // Acesso sem falha ⇒ coluna de tentativas = 0 (login bem-sucedido não é tentativa).
        Assert.Equal(0, ana.GetProperty("tentativas").GetInt32());

        var deb = linhas.Single(l => l.GetProperty("normNome").GetString() == "DEBORA SUPERVISORA");
        Assert.Equal("Não acessou", deb.GetProperty("status").GetString());
        Assert.Equal(1, deb.GetProperty("tentativas").GetInt32());
        Assert.Equal(0, deb.GetProperty("sessoes").GetInt32());

        // Dentro de "Não acessou", quem tentou (falhou) vem antes de quem nunca tentou.
        var bia = linhas.Single(l => l.GetProperty("normNome").GetString() == "BIA GERENTE");
        Assert.Equal("Não acessou", bia.GetProperty("status").GetString());
        Assert.Equal(0, bia.GetProperty("tentativas").GetInt32());
        var idxDeb = linhas.IndexOf(deb);
        var idxBia = linhas.IndexOf(bia);
        Assert.True(idxDeb < idxBia, $"esperado DEBORA antes de BIA; ordens {idxDeb} e {idxBia}");

        var cida = linhas.Single(l => l.GetProperty("normNome").GetString() == "CIDA DIRETORA");
        Assert.Equal("Sem vínculo AD", cida.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, cida.GetProperty("vinculo").ValueKind);

        // Não acessou (e tentativas) vêm primeiro que Acessou/Sem vínculo na listagem.
        var statuses = linhas.Select(l => l.GetProperty("status").GetString()).ToList();
        Assert.Equal("Não acessou", statuses[0]);

        // Exportação .xlsx das mesmas linhas.
        var xlsx = await c.GetAsync("/api/admin/relatorio.xlsx?competenciaId=" + compId);
        Assert.Equal(200, (int)xlsx.StatusCode);
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            xlsx.Content.Headers.ContentType!.MediaType);
        var corpo = await xlsx.Content.ReadAsByteArrayAsync();
        Assert.True(corpo.Length > 0 && corpo[0] == (byte)'P' && corpo[1] == (byte)'K'); // assinatura zip/xlsx

        using (var s2 = host.Factory.Services.CreateScope())
        {
            var db2 = s2.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.True(await db2.AuditoriaAdmin.AsNoTracking()
                .AnyAsync(a => a.Acao == "relatorio" && a.SamAccountName == "admin"));
        }
    }

    [Fact]
    public async Task Nao_auditor_recebe_403_em_admin()
    {
        using var host = await CriarAsync(f => { f.EhAuditor = false; f.GruposAuditor = false; });
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "edu", senha = "x" });

        Assert.Equal(403, (int)(await c.GetAsync("/api/competencias")).StatusCode);
        Assert.Equal(403, (int)(await c.GetAsync("/api/admin/pessoas")).StatusCode);
        Assert.Equal(403, (int)(await c.GetAsync("/api/admin/backup")).StatusCode);
        Assert.Equal(403, (int)(await c.PostJsonAsync("/api/admin/vinculos",
            new { sid = "S-1-5-21-x-1", sam = "edu", displayName = "Edu", normNome = "BIA GERENTE" })).StatusCode);
        Assert.Equal(403, (int)(await c.GetAsync("/api/admin/evolucao")).StatusCode);
    }

    [Fact]
    public async Task Evolucao_auditor_ve_tudo_sem_folha_404_e_rota_antiga_some()
    {
        using var host = await CriarAsync();
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var semFolha = await c.GetAsync("/api/admin/evolucao");
        Assert.Equal(404, (int)semFolha.StatusCode);
        using (var vazio = Json(await semFolha.Content.ReadAsStringAsync()))
            Assert.Equal("semFolha", vazio.RootElement.GetProperty("motivo").GetString());

        await SeedFolhaAsync(host.Factory, new FolhaDados
        {
            Nome = "04/2026",
            Ano = 2026,
            Mes = 4,
            Lancamentos =
            {
                new FolhaLancamentoDados { Chapa = "1", Nome = "A", Secao = "S1", Supervisor = "X", Gerencia = "G1", Diretoria = "D1", Evento = "HE100", Horas = 5, Valor = 200 },
                new FolhaLancamentoDados { Chapa = "2", Nome = "B", Secao = "S2", Supervisor = "Y", Gerencia = "G2", Diretoria = "D2", Evento = "HE60", Horas = 3, Valor = 90 },
            }
        });

        var r = await c.GetAsync("/api/admin/evolucao");
        Assert.Equal(200, (int)r.StatusCode);
        Assert.True(r.Headers.TryGetValues("Cache-Control", out var cc)
            && cc.Contains("no-store", StringComparer.OrdinalIgnoreCase));
        using var doc = Json(await r.Content.ReadAsStringAsync());
        Assert.Equal(2, doc.RootElement.GetProperty("colaboradores").EnumerateArray().Count());
        Assert.Equal(290m, doc.RootElement.GetProperty("kpis").GetProperty("valor").GetDecimal());
        Assert.Single(doc.RootElement.GetProperty("meses").EnumerateArray());

        // Rota antiga não deve mais existir — a Evolução Mensal só vive sob /api/admin agora.
        Assert.Equal(404, (int)(await c.GetAsync("/api/evolucao")).StatusCode);
    }

    [Fact]
    public async Task Evolucao_gestor_vinculado_ve_apenas_a_propria_area()
    {
        using var host = await CriarAsync(f => { f.EhAuditor = false; f.GruposAuditor = false; });
        await SeedVinculoAsync(host.Factory, FakeLdapLogin.SidFixo, "edu", Texto.Norm("G1"));
        await SeedFolhaAsync(host.Factory, new FolhaDados
        {
            Nome = "04/2026",
            Ano = 2026,
            Mes = 4,
            Lancamentos =
            {
                new FolhaLancamentoDados { Chapa = "1", Nome = "A", Secao = "S1", Supervisor = "X", Gerencia = "G1", Diretoria = "D1", Evento = "HE100", Horas = 5, Valor = 200 },
                new FolhaLancamentoDados { Chapa = "2", Nome = "B", Secao = "S2", Supervisor = "Y", Gerencia = "G2", Diretoria = "D2", Evento = "HE60", Horas = 3, Valor = 90 },
            }
        });

        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "edu", senha = "x" });

        var r = await c.GetAsync("/api/admin/evolucao");
        Assert.Equal(200, (int)r.StatusCode);
        using var doc = Json(await r.Content.ReadAsStringAsync());
        var root = doc.RootElement;

        var colaboradores = root.GetProperty("colaboradores").EnumerateArray().ToList();
        Assert.Single(colaboradores);
        Assert.Equal("A", colaboradores[0].GetProperty("nome").GetString());
        Assert.Equal(200m, root.GetProperty("kpis").GetProperty("valor").GetDecimal());

        // Opções de filtro expostas ao gestor já vêm restritas à própria área — nunca a de
        // outro gestor, mesmo que ele tente forçar dir/ger/sup na query string.
        var diretorias = root.GetProperty("filtros").GetProperty("diretorias").EnumerateArray()
            .Select(x => x.GetString()).ToList();
        Assert.Contains("D1", diretorias);
        Assert.DoesNotContain("D2", diretorias);

        var burlado = await c.GetAsync("/api/admin/evolucao?dir=D2");
        Assert.Equal(200, (int)burlado.StatusCode);
        using var docBurlado = Json(await burlado.Content.ReadAsStringAsync());
        Assert.Empty(docBurlado.RootElement.GetProperty("colaboradores").EnumerateArray());
    }

    [Fact]
    public async Task Evolucao_gestor_sem_vinculo_403_semVinculo()
    {
        using var host = await CriarAsync(f => { f.EhAuditor = false; f.GruposAuditor = false; });
        await SeedFolhaAsync(host.Factory, new FolhaDados
        {
            Nome = "04/2026",
            Ano = 2026,
            Mes = 4,
            Lancamentos = { new FolhaLancamentoDados { Chapa = "1", Nome = "A", Secao = "S1", Supervisor = "X", Gerencia = "G1", Diretoria = "D1", Evento = "HE100", Horas = 5, Valor = 200 } }
        });
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "edu", senha = "x" });

        var r = await c.GetAsync("/api/admin/evolucao");
        Assert.Equal(403, (int)r.StatusCode);
        using var doc = Json(await r.Content.ReadAsStringAsync());
        Assert.Equal("semVinculo", doc.RootElement.GetProperty("motivo").GetString());
    }

    [Fact]
    public async Task Ad_search_com_q_curto_400()
    {
        using var host = await CriarAsync();
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        Assert.Equal(400, (int)(await c.GetAsync("/api/admin/ad/search?q=ab")).StatusCode);
        Assert.Equal(400, (int)(await c.GetAsync("/api/admin/ad/search")).StatusCode);
    }

    [Fact]
    public async Task Ad_search_valido_retorna_candidatos_e_loga_busca_ad()
    {
        using var host = await CriarAsync(configAd: a =>
        {
            a.Resultados.Add(new AdCandidato("S-1-5-21-x-77", "eduardo", "Eduardo G"));
            a.Resultados.Add(new AdCandidato("S-1-5-21-x-78", "ednalva", "Ednalva M"));
        });
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var r = await c.GetAsync("/api/admin/ad/search?q=edu");
        Assert.Equal(200, (int)r.StatusCode);
        using var doc = Json(await r.Content.ReadAsStringAsync());
        var res = doc.RootElement.GetProperty("resultados").EnumerateArray().ToList();
        Assert.Equal(2, res.Count);
        Assert.Equal("eduardo", res[0].GetProperty("sam").GetString());

        using var scope = host.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.True(await db.AuditoriaAdmin.AsNoTracking()
            .AnyAsync(a => a.Acao == "busca-ad" && a.Detalhe!.Contains("q=edu") && a.Detalhe.Contains("resultados=2")));
    }

    [Fact]
    public async Task Ad_search_rate_limit_429_quando_excede_max_por_minuto()
    {
        using var host = await CriarAsync(configAd: a =>
        {
            a.Resultados.Add(new AdCandidato("S-1-5-21-x-77", "eduardo", "Eduardo G"));
        }, config: new Dictionary<string, string?> { ["Auth:AdSearch:MaxPerMinute"] = "1" });
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var primeira = await c.GetAsync("/api/admin/ad/search?q=edu");
        Assert.Equal(200, (int)primeira.StatusCode);

        // Segunda chamada no mesmo minuto excede MaxPerMinute=1 ⇒ 429.
        var segunda = await c.GetAsync("/api/admin/ad/search?q=edu");
        Assert.Equal(429, (int)segunda.StatusCode);
    }

    [Fact]
    public async Task Vincular_ok_204_duplicado_409_e_desvincular_204()
    {
        using var host = await CriarAsync();
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var corpo = new { sid = "S-1-5-21-x-4001", sam = "bia.painel", displayName = "Bia", normNome = "BIA GERENTE" };
        var ok = await c.PostJsonAsync("/api/admin/vinculos", corpo);
        Assert.Equal(204, (int)ok.StatusCode);

        var dup = await c.PostJsonAsync("/api/admin/vinculos", corpo);
        Assert.Equal(409, (int)dup.StatusCode);
        using var docDup = Json(await dup.Content.ReadAsStringAsync());
        Assert.NotNull(docDup.RootElement.GetProperty("erro").GetString());

        using (var scope = host.Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal(1, await db.Vinculos.AsNoTracking().CountAsync());
            Assert.Equal(1, await db.AuditoriaAdmin.AsNoTracking().CountAsync(a => a.Acao == "vincular"));
        }

        var del = await c.DeleteAsync("/api/admin/vinculos/S-1-5-21-x-4001");
        Assert.Equal(204, (int)del.StatusCode);

        using var s2 = host.Factory.Services.CreateScope();
        var db2 = s2.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Null(await db2.Vinculos.AsNoTracking().FirstOrDefaultAsync(v => v.ObjectSid == "S-1-5-21-x-4001"));
        Assert.Equal(1, await db2.AuditoriaAdmin.AsNoTracking().CountAsync(a => a.Acao == "desvincular"));
    }

    [Fact]
    public async Task Backup_auditor_gera_sqlite_valido_e_registra_auditoria()
    {
        // VACUUM INTO exige banco em arquivo real: o diretório de backup aponta para um
        // subdir do mesmo temp dir usado pelo DB de arquivo da fixture.
        var dir = Path.Combine(Path.GetTempPath(), "he-bk-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var backupDir = Path.Combine(dir, "backups");
        try
        {
            using var host = await CriarAsync(config: new Dictionary<string, string?>
            {
                ["Backup:Dir"] = backupDir
            });
            using var c = new Cliente(host.Factory);
            await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

            using var r = await c.GetAsync("/api/admin/backup");
            Assert.Equal(200, (int)r.StatusCode);
            Assert.Equal("application/octet-stream", r.Content.Headers.ContentType!.MediaType);
            var corpo = await r.Content.ReadAsByteArrayAsync();
            Assert.True(corpo.Length > 0);

            // Assinatura de arquivo SQLite: "SQLite format 3\0".
            byte[] assinatura = { 0x53, 0x51, 0x4c, 0x69, 0x74, 0x65, 0x20, 0x66,
                0x6f, 0x72, 0x6d, 0x61, 0x74, 0x20, 0x33, 0x00 };
            Assert.True(corpo.Length >= assinatura.Length);
            Assert.Equal(assinatura, corpo[..assinatura.Length]);

            var nome = r.Content.Headers.ContentDisposition?.FileName?.Trim('"');
            Assert.NotNull(nome);
            Assert.StartsWith("he_", nome);
            Assert.EndsWith(".db", nome);
            var arquivo = Path.Combine(backupDir, nome);
            Assert.True(File.Exists(arquivo), "esperado backup gravado em Backup:Dir");
            Assert.Equal(corpo.Length, new FileInfo(arquivo).Length);

            // Bytes devolvidos formam um SQLite íntegro: integrity_check devolve "ok".
            var tmp = Path.Combine(dir, "backup-checagem.db");
            await File.WriteAllBytesAsync(tmp, corpo);
            using (var sqlite = new SqliteConnection("Data Source=" + tmp))
            {
                await sqlite.OpenAsync();
                using var cmd = sqlite.CreateCommand();
                cmd.CommandText = "PRAGMA integrity_check";
                Assert.Equal("ok", (string)(await cmd.ExecuteScalarAsync())!);
            }

            // Trilha: AuditoriaAdmin com Acao="backup" e detalhe apontando o arquivo.
            using (var scope = host.Factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                Assert.True(await db.AuditoriaAdmin.AsNoTracking()
                    .AnyAsync(a => a.Acao == "backup" && a.SamAccountName == "admin" && a.Detalhe!.Contains(nome)));
            }
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch (IOException) { }
        }
    }

    // A mesma chapa com valores diferentes no mesmo dia bloqueia o import. O motivo precisa
    // chegar ao operador em `extras.erro`. Antes, a tela dizia "Importação concluída".
    [Fact]
    public async Task Import_com_chapa_conflitante_no_mesmo_dia_nao_grava_e_devolve_motivo()
    {
        using var host = await CriarAsync();
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var xlsx = new XlsxBuilder()
            .ComMapa(("SECAO ALFA", "SUP A", Ger, "DIR A"))
            .ComExtras(
                ("000001", "JOAO", "F", "SECAO ALFA", "SUP A", Ger, "DIR A", "20/08/2026", "1:00"),
                ("000001", "JOAO", "F", "SECAO ALFA", "SUP A", Ger, "DIR A", "20/08/2026", "3:00"))
            .Gerar().ToArray();

        var r = await c.ImportarAsync("/api/admin/import", "Setembro/2026", "2026-08-20", "2026-09-19", xlsx);

        Assert.Equal(200, (int)r.StatusCode);
        using var doc = Json(await r.Content.ReadAsStringAsync());
        var extras = doc.RootElement.GetProperty("extras");
        Assert.False(extras.GetProperty("sucesso").GetBoolean());
        Assert.Contains("000001", extras.GetProperty("erro").GetString());

        using var scope = host.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Empty(await db.Competencias.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task Import_estrutura_invalida_400_com_erros()
    {
        using var host = await CriarAsync();
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        // Só a aba EXTRAS (sem "GESTORES POR SEÇÃO") → não é reconhecida como Extras (falta GESTORES).
        var xlsx = new XlsxBuilder()
            .ComExtras(("000001", "JOAO", "F", "SECAO ALFA", "SUP A", Ger, "DIR A", "20/08/2026", "1:00"))
            .Gerar().ToArray();

        var r = await c.ImportarAsync("/api/admin/import", "Setembro/2026", "2026-08-20", "2026-09-19", xlsx);
        Assert.Equal(400, (int)r.StatusCode);
        using var doc = Json(await r.Content.ReadAsStringAsync());
        var erro = doc.RootElement.GetProperty("erro").GetString();
        Assert.NotNull(erro);
        Assert.Contains("Nenhuma aba reconhecida", erro);

        using var scope = host.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Empty(await db.Competencias.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task Import_rejeita_arquivo_com_magic_bytes_invalidos()
    {
        using var host = await CriarAsync();
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var fakeXlsx = System.Text.Encoding.UTF8.GetBytes("isto não é um xlsx válido");
        var r = await c.ImportarAsync("/api/admin/import", "Test", "2026-01-01", "2026-01-31", fakeXlsx);
        Assert.Equal(400, (int)r.StatusCode);
        var body = await r.Content.ReadAsStringAsync();
        Assert.Contains("cabeçalho incorreto", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Import_rejeita_arquivo_muito_grande()
    {
        using var host = await CriarAsync();
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        // Criar arquivo com >50MB
        var largeArray = new byte[50_000_001];
        // Adicionar ZIP magic bytes no início para passar pela validação de magic bytes
        largeArray[0] = 0x50;
        largeArray[1] = 0x4B;
        largeArray[2] = 0x03;
        largeArray[3] = 0x04;

        var r = await c.ImportarAsync("/api/admin/import", "Test", "2026-01-01", "2026-01-31", largeArray);
        Assert.Equal(400, (int)r.StatusCode);
        var body = await r.Content.ReadAsStringAsync();
        Assert.Contains("50 MB", body);
    }

    [Fact]
    public async Task Template_download_retorna_xlsx_com_4_abas()
    {
        using var host = await CriarAsync();
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        using var r = await c.GetAsync("/api/admin/template");
        Assert.Equal(200, (int)r.StatusCode);
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            r.Content.Headers.ContentType!.MediaType);
        Assert.Contains("template-horas-extras.xlsx",
            r.Content.Headers.ContentDisposition?.FileName);

        var bytes = await r.Content.ReadAsByteArrayAsync();
        using var ms = new MemoryStream(bytes);
        using var wb = new XLWorkbook(ms);

        Assert.True(wb.TryGetWorksheet("GESTORES POR SEÇÃO", out var wsMapa));
        Assert.True(wb.TryGetWorksheet("EXTRAS", out var wsExtras));
        Assert.True(wb.TryGetWorksheet("FOLHA", out var wsFolha));
        Assert.True(wb.TryGetWorksheet("DIVERGÊNCIAS", out var wsDiv));

        // Each tab has header row + 1 example row
        Assert.Contains("Seção", wsMapa.Cell(1, 1).GetFormattedString());
        Assert.Contains("Chapa", wsExtras.Cell(1, 1).GetFormattedString());
        Assert.Contains("Chapa", wsFolha.Cell(1, 1).GetFormattedString());
        Assert.Contains("Chapa", wsDiv.Cell(1, 1).GetFormattedString());

        // Example row exists (row 2 is not empty)
        Assert.False(wsExtras.Row(2).IsEmpty());
        Assert.False(wsFolha.Row(2).IsEmpty());
        Assert.False(wsDiv.Row(2).IsEmpty());

        // FOLHA tab has MESCOMP/ANOCOMP pre-filled with current month/year
        var now = DateTime.Now;
        var mesCompCol = -1;
        var anoCompCol = -1;
        foreach (var cell in wsFolha.Row(1).CellsUsed())
        {
            var n = Texto.Norm(cell.GetFormattedString());
            if (n == "MESCOMP") mesCompCol = cell.Address.ColumnNumber;
            if (n == "ANOCOMP") anoCompCol = cell.Address.ColumnNumber;
        }
        Assert.True(mesCompCol > 0, "MESCOMP header not found");
        Assert.True(anoCompCol > 0, "ANOCOMP header not found");
        Assert.Equal(now.Month, (int)wsFolha.Cell(2, mesCompCol).GetDouble());
        Assert.Equal(now.Year, (int)wsFolha.Cell(2, anoCompCol).GetDouble());
    }

    [Fact]
    public async Task Import_unificado_detecta_e_importa_extras_folha_e_divergencias()
    {
        using var host = await CriarAsync();
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var folhaCab = new[] { "CHAPA", "NOME", "DESC. EVENTO", "VALOR EVENTO TOTAL", "MESCOMP", "ANOCOMP" };
        var divCab = new[] { "CHAPA", "NOME", "DATA", "EXTRA EXECUTADAS ACIMA 2H", "INTRAJORNADA", "INTERJORNADA" };

        var xlsx = new XlsxBuilder()
            .ComMapa(("SECAO ALFA", "SUP A", Ger, "DIR A"))
            .ComExtras(
                ("000001", "JOAO", "F", "SECAO ALFA", "SUP A", Ger, "DIR A", "20/08/2026", "1:00"),
                ("000002", "MARIA", "F", "SECAO ALFA", "SUP A", Ger, "DIR A", "21/08/2026", "2:00"))
            .ComFolha(folhaCab, new object?[] { "000001", "JOAO", "HORA EXTRA 60%", 500.0, 9, 2026 })
            .ComDivergencias(divCab, new object?[] { "000001", "JOAO", "20/08/2026", "02:30", "", "" })
            .Gerar().ToArray();

        var r = await c.ImportarAsync("/api/admin/import", "Setembro/2026", "2026-08-20", "2026-09-19", xlsx);
        Assert.Equal(200, (int)r.StatusCode);

        using var doc = Json(await r.Content.ReadAsStringAsync());
        var root = doc.RootElement;

        // Verify unified response structure with all 3 types detected
        var abas = root.GetProperty("abasDetectadas").EnumerateArray()
            .Select(a => a.GetString()).ToList();
        Assert.Contains("EXTRAS", abas);
        Assert.Contains("FOLHA", abas);
        Assert.Contains("DIVERGÊNCIAS", abas);
        Assert.Equal(3, abas.Count);

        // Verify each import result object exists
        Assert.Equal(JsonValueKind.Object, root.GetProperty("extras").ValueKind);
        Assert.Equal(JsonValueKind.Object, root.GetProperty("folha").ValueKind);
        Assert.Equal(JsonValueKind.Object, root.GetProperty("divergencias").ValueKind);

        // Verify extras succeeded with correct data
        var extras = root.GetProperty("extras");
        Assert.True(extras.GetProperty("sucesso").GetBoolean());
        Assert.Equal(1, extras.GetProperty("secoes").GetInt32());
        Assert.Equal(2, extras.GetProperty("lancamentos").GetInt32());
    }

    [Fact]
    public async Task Import_so_folha_nao_exige_campos_de_competencia()
    {
        using var host = await CriarAsync();
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var folhaCab = new[] { "CHAPA", "NOME", "DESC. EVENTO", "VALOR EVENTO TOTAL", "MESCOMP", "ANOCOMP" };
        var xlsx = new XlsxBuilder()
            .ComFolha(folhaCab, new object?[] { "000001", "JOAO", "HORA EXTRA 60%", 500.0, 9, 2026 })
            .Gerar().ToArray();

        // UploadAsync sem nome/inicio/fim
        var r = await c.UploadAsync("/api/admin/import", xlsx);
        Assert.Equal(200, (int)r.StatusCode);

        using var doc = Json(await r.Content.ReadAsStringAsync());
        var root = doc.RootElement;

        Assert.Equal(JsonValueKind.Null, root.GetProperty("extras").ValueKind);
        Assert.NotEqual(JsonValueKind.Null, root.GetProperty("folha").ValueKind);
        Assert.True(root.GetProperty("folha").GetProperty("sucesso").GetBoolean());
        Assert.Contains("FOLHA", root.GetProperty("abasDetectadas").EnumerateArray()
            .Select(a => a.GetString()));
    }

    [Fact]
    public async Task Import_so_divergencias_sem_competencia_ativa_reporta_erro_no_bloco()
    {
        using var host = await CriarAsync();
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var xlsx = new XlsxBuilder()
            .ComDivergencias(DivCabecalho, DivLinha("000001", "JOAO", "SETOR UM"))
            .Gerar().ToArray();

        // Sem extras importado antes não existe competência ativa: o endpoint unificado
        // responde 200 e reporta a falha DENTRO do bloco de divergências (não 400 global),
        // para que um upload com várias abas não perca o resultado das outras.
        var r = await c.UploadAsync("/api/admin/import", xlsx);
        Assert.Equal(200, (int)r.StatusCode);

        using var doc = Json(await r.Content.ReadAsStringAsync());
        var root = doc.RootElement;

        Assert.Equal(JsonValueKind.Null, root.GetProperty("extras").ValueKind);
        Assert.Equal(JsonValueKind.Null, root.GetProperty("folha").ValueKind);
        Assert.Equal(new[] { "DIVERGÊNCIAS" }, root.GetProperty("abasDetectadas")
            .EnumerateArray().Select(a => a.GetString()).ToArray());

        var div = root.GetProperty("divergencias");
        Assert.False(div.GetProperty("sucesso").GetBoolean());
        Assert.Equal(0, div.GetProperty("lancamentos").GetInt32());
        Assert.Contains("Nenhuma competência ativa", string.Join(" ",
            div.GetProperty("erros").EnumerateArray().Select(e => e.GetString())));
    }

    [Fact]
    public async Task Import_so_divergencias_com_competencia_ativa_importa()
    {
        using var host = await CriarAsync();
        await SeedCompetenciaAsync(host.Factory, CenarioRelatorio());
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var xlsx = new XlsxBuilder()
            .ComDivergencias(DivCabecalho, DivLinha("000101", "PAULO", "SETOR UM"))
            .Gerar().ToArray();

        // Competência ativa já semeada: divergências entram sem precisar de nome/inicio/fim
        // (campos de competência só são exigidos quando a planilha traz EXTRAS).
        var r = await c.UploadAsync("/api/admin/import", xlsx);
        Assert.Equal(200, (int)r.StatusCode);

        var corpo = await r.Content.ReadAsStringAsync();
        using var doc = Json(corpo);
        var root = doc.RootElement;

        Assert.Equal(JsonValueKind.Null, root.GetProperty("extras").ValueKind);
        Assert.Equal(JsonValueKind.Null, root.GetProperty("folha").ValueKind);

        var div = root.GetProperty("divergencias");
        Assert.True(div.GetProperty("sucesso").GetBoolean(), corpo);
        Assert.Equal(1, div.GetProperty("lancamentos").GetInt32());
        Assert.Equal(1, div.GetProperty("colaboradores").GetInt32());
        Assert.Empty(div.GetProperty("erros").EnumerateArray());
    }

    [Fact]
    public async Task Import_sem_abas_reconhecidas_retorna_400()
    {
        using var host = await CriarAsync();
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        // Planilha com colunas genéricas que nenhum importador reconhece
        var xlsx = new XlsxBuilder()
            .ComFolha(new[] { "COL1", "COL2" }, new object?[] { "x", "y" })
            .Gerar().ToArray();

        var r = await c.UploadAsync("/api/admin/import", xlsx);
        Assert.Equal(400, (int)r.StatusCode);
        var body = await r.Content.ReadAsStringAsync();
        Assert.Contains("Nenhuma aba reconhecida", body);
    }

    // Extras recusado (chapa conflitante) no mesmo envio: as divergências não podem entrar
    // numa competência que ficou sem os extras correspondentes.
    [Fact]
    public async Task Upload_com_extras_recusado_nao_grava_divergencias()
    {
        using var host = await CriarAsync();
        await SeedCompetenciaAsync(host.Factory, CenarioRelatorio());
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var xlsx = new XlsxBuilder()
            .ComMapa(("SECAO ALFA", "SUP A", Ger, "DIR A"))
            .ComExtras(
                ("000001", "JOAO", "F", "SECAO ALFA", "SUP A", Ger, "DIR A", "20/08/2026", "1:00"),
                ("000001", "JOAO", "F", "SECAO ALFA", "SUP A", Ger, "DIR A", "20/08/2026", "3:00"))
            .ComDivergencias(DivCabecalho, DivLinha("000001", "JOAO", "SETOR UM"))
            .Gerar().ToArray();

        var r = await c.ImportarAsync("/api/admin/import", "Setembro/2026", "2026-08-20", "2026-09-19", xlsx);
        Assert.Equal(200, (int)r.StatusCode);

        using var doc = Json(await r.Content.ReadAsStringAsync());
        var root = doc.RootElement;
        Assert.False(root.GetProperty("extras").GetProperty("sucesso").GetBoolean());

        var div = root.GetProperty("divergencias");
        Assert.False(div.GetProperty("sucesso").GetBoolean());
        Assert.Contains("a planilha de extras do mesmo envio foi recusada", div.GetProperty("erro").GetString());

        using var scope = host.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Empty(await db.DivergenciaCompetencias.AsNoTracking().ToListAsync());
    }

    // As datas das divergências pertencem ao arquivo, independentemente dos extras ativos.
    [Fact]
    public async Task Divergencia_de_outro_periodo_e_importada_com_suas_datas()
    {
        using var host = await CriarAsync();
        await SeedCompetenciaAsync(host.Factory, CenarioRelatorio());
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var linha = new object?[]
        {
            "000101", "PAULO", "SETOR UM", "20/10/2026 à 19/11/2026", "17/11/2026",
            "09:39", "00:15", null, 2,
        };
        var xlsx = new XlsxBuilder()
            .ComDivergencias(DivCabecalho, linha)
            .Gerar().ToArray();

        var r = await c.UploadAsync("/api/admin/import", xlsx);
        Assert.Equal(200, (int)r.StatusCode);

        using var doc = Json(await r.Content.ReadAsStringAsync());
        var div = doc.RootElement.GetProperty("divergencias");
        Assert.True(div.GetProperty("sucesso").GetBoolean());

        using var scope = host.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var competencia = await db.DivergenciaCompetencias.AsNoTracking().SingleAsync();
        Assert.Equal(new DateOnly(2026, 10, 20), competencia.PeriodoInicio);
        Assert.Equal(new DateOnly(2026, 11, 19), competencia.PeriodoFim);
        var lancamento = await db.DivergenciaLancamentos.AsNoTracking().SingleAsync();
        Assert.Equal(new DateOnly(2026, 11, 17), lancamento.Data);
        var painel = await c.GetAsync("/api/divergencias");
        Assert.Equal(200, (int)painel.StatusCode);
        using var painelDoc = Json(await painel.Content.ReadAsStringAsync());
        Assert.Equal("2026-10-20", painelDoc.RootElement.GetProperty("competencia").GetProperty("periodoInicio").GetString());
        Assert.Contains(painelDoc.RootElement.GetProperty("rows").EnumerateArray(), row => row[2].GetString() == "17/11/2026");
    }

    // Ordem do envio não muda a regra: divergência enviada ANTES do extras recusado não grava.
    [Fact]
    public async Task Unificado_divergencia_antes_de_extras_recusado_nao_grava()
    {
        using var host = await CriarAsync();
        await SeedCompetenciaAsync(host.Factory, CenarioRelatorio());
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var divXlsx = new XlsxBuilder()
            .ComDivergencias(DivCabecalho, DivLinha("000101", "PAULO", "SETOR UM"))
            .Gerar().ToArray();
        var extrasXlsx = new XlsxBuilder()
            .ComMapa(("SECAO ALFA", "SUP A", Ger, "DIR A"))
            .ComExtras(
                ("000001", "JOAO", "F", "SECAO ALFA", "SUP A", Ger, "DIR A", "20/08/2026", "1:00"),
                ("000001", "JOAO", "F", "SECAO ALFA", "SUP A", Ger, "DIR A", "20/08/2026", "3:00"))
            .Gerar().ToArray();

        var r = await c.UnificadoAsync("/api/admin/import-unificado", "Setembro/2026", "2026-08-20", "2026-09-19",
            divXlsx, extrasXlsx);
        Assert.Equal(200, (int)r.StatusCode);

        using var doc = Json(await r.Content.ReadAsStringAsync());
        var resultados = doc.RootElement.GetProperty("resultados").EnumerateArray().ToList();
        var div = resultados.Single(x => x.GetProperty("tipo").GetString() == "Divergências");
        Assert.False(div.GetProperty("sucesso").GetBoolean());
        Assert.Contains("a planilha de extras do mesmo envio foi recusada", div.GetProperty("erro").GetString());

        using var scope = host.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Empty(await db.DivergenciaCompetencias.AsNoTracking().ToListAsync());
    }

    // Competência com divergência importada: excluí-la não pode bater na FK RESTRICT de
    // DivergenciaCompetencias. A divergência sai junto; os lançamentos saem por cascata.
    [Fact]
    public async Task Excluir_competencia_com_divergencia_funciona()
    {
        using var host = await CriarAsync();
        await SeedCompetenciaAsync(host.Factory, CenarioRelatorio());
        await SeedDivergenciaAsync(host.Factory);
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        int compId;
        using (var scope = host.Factory.Services.CreateScope())
            compId = (await scope.ServiceProvider.GetRequiredService<AppDbContext>().Competencias.SingleAsync()).Id;

        var r = await c.DeleteAsync("/api/admin/competencias/" + compId);
        Assert.Equal(204, (int)r.StatusCode);

        using var scopeDepois = host.Factory.Services.CreateScope();
        var db = scopeDepois.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Empty(await db.Competencias.AsNoTracking().ToListAsync());
        Assert.Empty(await db.DivergenciaCompetencias.AsNoTracking().Where(d => d.CompetenciaId == compId).ToListAsync());
        Assert.Empty(await db.DivergenciaLancamentos.AsNoTracking().ToListAsync());
    }

    // ----- helpers ---------------------------------------------------------

    private static async Task SeedDivergenciaAsync(WebApplicationFactory<Program> f)
    {
        using var scope = f.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<HeStore>();
        var comp = await store.AtivaAsync();
        await store.SubstituirDivergenciaAsync(new DivergenciaDados
        {
            Nome = "Setembro/2026",
            PeriodoInicio = new DateOnly(2026, 8, 20),
            PeriodoFim = new DateOnly(2026, 9, 19),
            Lancamentos =
            {
                new DivergenciaLancamentoDados { Chapa = "000101", Nome = "PAULO", Secao = "SETOR UM", Data = new DateOnly(2026, 8, 20), ExtraAcima2h = "02:30" },
            }
        }, comp!.Id, "admin");
    }

    // Cabeçalho mínimo que o DivergenciaImportador aceita: sem PERIODO ele aborta
    // ("Período não determinado"), porque é dele que saem Nome/PeriodoInicio/PeriodoFim.
    private static string[] DivCabecalho => new[]
    {
        "CHAPA", "NOME", "SECAO", "PERIODO", "DATA",
        "EXTRA EXECUTADAS (ACIMA DE 2HRS)", "INTRAJORNADA", "INTERJORNADA", "BATIDAS INCLUIDAS",
    };

    private static object?[] DivLinha(string chapa, string nome, string secao) => new object?[]
    {
        chapa, nome, secao, "20/08/2026 à 19/09/2026", "17/09/2026",
        "09:39", "00:15", null, 2,
    };


    private static CompetenciaDados CenarioRelatorio() => new()
    {
        Nome = "Setembro/2026",
        PeriodoInicio = new DateOnly(2026, 8, 20),
        PeriodoFim = new DateOnly(2026, 9, 19),
        Secoes =
        {
            new SecaoDados { Descricao = "SETOR UM", Supervisor = "ANA SUPERVISORA", Gerencia = "BIA GERENTE", Diretoria = "CIDA DIRETORA" },
            new SecaoDados { Descricao = "SETOR DOIS", Supervisor = "DEBORA SUPERVISORA", Gerencia = "BIA GERENTE", Diretoria = "CIDA DIRETORA" },
        },
        Lancamentos =
        {
            new LancamentoDados { Chapa = "000101", Nome = "PAULO", Funcao = "F", Secao = "SETOR UM", Data = new DateOnly(2026, 8, 20), Minutos = 60 },
            new LancamentoDados { Chapa = "000202", Nome = "TATI", Funcao = "F", Secao = "SETOR DOIS", Data = new DateOnly(2026, 8, 21), Minutos = 45 },
        }
    };

    private static async Task<Host> CriarAsync(Action<FakeLdapLogin>? configFake = null, Action<FakeAdSearch>? configAd = null,
        IDictionary<string, string?>? config = null)
    {
        var dir = Path.Combine(Path.GetTempPath(), "he-admin-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var cs = "Data Source=" + Path.Combine(dir, "admin.db") + ";Foreign Keys=True";

        var ldap = new FakeLdapLogin(true, ehAuditor: true);
        configFake?.Invoke(ldap);
        var ad = new FakeAdSearch();
        configAd?.Invoke(ad);

        var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Production");
            if (config is not null)
                foreach (var kv in config)
                    b.UseSetting(kv.Key, kv.Value);
            b.ConfigureServices(svc =>
            {
                svc.AddScoped(_ =>
                {
                    var ob = new DbContextOptionsBuilder<AppDbContext>();
                    ob.UseSqlite(cs);
                    return ob.Options;
                });
                svc.AddSingleton(ldap);
                svc.AddSingleton<ILdapLogin>(ldap);
                svc.AddSingleton<IAuditoriaRevalidador>(ldap);
                svc.AddSingleton<IAdSearch>(ad);
            });
        });

        return new Host(factory, ldap, ad, dir);
    }

    private static async Task SeedCompetenciaAsync(WebApplicationFactory<Program> factory, CompetenciaDados dados)
    {
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<HeStore>();
        await store.SubstituirCompetenciaAsync(dados, "admin");
    }

    private static async Task SeedVinculoAsync(WebApplicationFactory<Program> factory, string sid, string sam, string norm)
    {
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<HeStore>();
        await store.VincularAsync(sid, sam, "Usuário Teste", norm, "admin");
    }

    private static async Task SeedFolhaAsync(WebApplicationFactory<Program> factory, FolhaDados dados)
    {
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<HeStore>();
        await store.SubstituirFolhaAsync(dados, "admin");
    }

    [Fact]
    public async Task Upload_com_razao_de_compressao_absurda_e_400()
    {
        using var host = await CriarAsync();
        var xlsx = new XlsxBuilder()
            .ComMapa(("SECAO ALFA", "SUP A", Ger, "DIR A"))
            .ComExtras(("000001", "JOAO", "F", "SECAO ALFA", "SUP A", Ger, "DIR A", "20/08/2026", "1:00"))
            .Gerar().ToArray();
        var bomba = ComEntradaDeZeros(xlsx, tamanho: 50_000_000);

        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var r = await c.ImportarAsync("/api/admin/import", "Setembro/2026", "2026-08-20", "2026-09-19", bomba);
        Assert.Equal(400, (int)r.StatusCode);
        using var doc = Json(await r.Content.ReadAsStringAsync());
        Assert.Contains("descompactado", doc.RootElement.GetProperty("erro").GetString());
    }

    [Fact]
    public async Task Upload_que_nao_e_zip_apos_magic_bytes_e_400()
    {
        using var host = await CriarAsync();
        // Começa com PK (passa no magic bytes), mas não é um diretório central ZIP válido.
        var falso = new byte[] { 0x50, 0x4B, 0x03, 0x04, 9, 9, 9, 9, 9, 9, 9, 9, 9, 9, 9, 9 };

        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var r = await c.ImportarAsync("/api/admin/import", "Setembro/2026", "2026-08-20", "2026-09-19", falso);
        Assert.Equal(400, (int)r.StatusCode);
        using var doc = Json(await r.Content.ReadAsStringAsync());
        Assert.Equal("Arquivo não é um .xlsx válido (estrutura ZIP corrompida).",
            doc.RootElement.GetProperty("erro").GetString());
    }

    [Fact]
    public async Task Rajada_de_bombas_esgota_cota_antes_da_validacao_e_recebe_429()
    {
        using var host = await CriarAsync();
        var falso = new byte[] { 0x50, 0x4B, 0x03, 0x04, 9, 9, 9, 9, 9, 9, 9, 9, 9, 9, 9, 9 };

        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        // Cinco envios inválidos consomem a cota horária (conta antes da validação).
        for (var i = 0; i < 5; i++)
        {
            var r = await c.ImportarAsync("/api/admin/import", "Setembro/2026", "2026-08-20", "2026-09-19", falso);
            Assert.Equal(400, (int)r.StatusCode);
        }

        var bomba = ComEntradaDeZeros(new XlsxBuilder()
            .ComMapa(("SECAO ALFA", "SUP A", Ger, "DIR A"))
            .Gerar().ToArray(), tamanho: 50_000_000);
        var sexta = await c.ImportarAsync("/api/admin/import", "Setembro/2026", "2026-08-20", "2026-09-19", bomba);
        Assert.Equal(429, (int)sexta.StatusCode);
    }

    private static byte[] ComEntradaDeZeros(byte[] xlsx, int tamanho)
    {
        using var ms = new MemoryStream();
        ms.Write(xlsx, 0, xlsx.Length);
        using (var zip = new System.IO.Compression.ZipArchive(ms, System.IO.Compression.ZipArchiveMode.Update, leaveOpen: true))
        {
            var entrada = zip.CreateEntry("xl/bomba.bin", System.IO.Compression.CompressionLevel.SmallestSize);
            using var fluxo = entrada.Open();
            fluxo.Write(new byte[tamanho]);
        }
        return ms.ToArray();
    }

    private static JsonDocument Json(string body) => JsonDocument.Parse(body);

    private sealed class Host : IDisposable
    {
        public WebApplicationFactory<Program> Factory;
        public FakeLdapLogin Ldap;
        public FakeAdSearch Ad;
        private readonly string _dir;

        public Host(WebApplicationFactory<Program> factory, FakeLdapLogin ldap, FakeAdSearch ad, string dir)
        {
            Factory = factory;
            Ldap = ldap;
            Ad = ad;
            _dir = dir;
        }

        public void Dispose()
        {
            Factory.Dispose();
            try { Directory.Delete(_dir, recursive: true); } catch (IOException) { }
        }
    }

    private sealed class Cliente : IDisposable
    {
        private const string Origin = "http://localhost";
        private readonly HttpClient _http;
        private readonly Dictionary<string, string> _cookies = new(StringComparer.OrdinalIgnoreCase);
        private string? _xsrf;

        public Cliente(WebApplicationFactory<Program> factory)
            => _http = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        public void Dispose() => _http.Dispose();

        public async Task<HttpResponseMessage> GetAsync(string url)
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            Anexar(req);
            var r = await _http.SendAsync(req);
            Coletar(r);
            return r;
        }

        public async Task<HttpResponseMessage> PostJsonAsync(string url, object corpo)
        {
            await GarantirXsrfAsync();
            using var req = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(corpo) };
            Anexar(req);
            req.Headers.Add("X-XSRF-TOKEN", _xsrf!);
            var r = await _http.SendAsync(req);
            Coletar(r);
            if (url == "/api/login" && r.StatusCode == HttpStatusCode.OK) _xsrf = null;
            return r;
        }

        public async Task<HttpResponseMessage> DeleteAsync(string url)
        {
            await GarantirXsrfAsync();
            using var req = new HttpRequestMessage(HttpMethod.Delete, url);
            Anexar(req);
            req.Headers.Add("X-XSRF-TOKEN", _xsrf!);
            var r = await _http.SendAsync(req);
            Coletar(r);
            return r;
        }

        public async Task<HttpResponseMessage> ImportarAsync(string url, string nome, string inicio, string fim, byte[] arquivo, string contentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")
        {
            await GarantirXsrfAsync();
            using var form = new MultipartFormDataContent();
            form.Add(new StringContent(nome), "nome");
            form.Add(new StringContent(inicio), "inicio");
            form.Add(new StringContent(fim), "fim");
            var fileContent = new ByteArrayContent(arquivo);
            fileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);
            form.Add(fileContent, "arquivo", "he.xlsx");
            using var req = new HttpRequestMessage(HttpMethod.Post, url) { Content = form };
            Anexar(req);
            req.Headers.Add("X-XSRF-TOKEN", _xsrf!);
            var r = await _http.SendAsync(req);
            Coletar(r);
            return r;
        }

        // Envio multi-arquivo na ordem dada (campo "arquivos", como o /import-unificado espera).
        public async Task<HttpResponseMessage> UnificadoAsync(string url, string nome, string inicio, string fim, params byte[][] arquivos)
        {
            await GarantirXsrfAsync();
            using var form = new MultipartFormDataContent();
            form.Add(new StringContent(nome), "nome");
            form.Add(new StringContent(inicio), "inicio");
            form.Add(new StringContent(fim), "fim");
            for (var i = 0; i < arquivos.Length; i++)
            {
                var fileContent = new ByteArrayContent(arquivos[i]);
                fileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
                form.Add(fileContent, "arquivos", $"arq{i}.xlsx");
            }
            using var req = new HttpRequestMessage(HttpMethod.Post, url) { Content = form };
            Anexar(req);
            req.Headers.Add("X-XSRF-TOKEN", _xsrf!);
            var r = await _http.SendAsync(req);
            Coletar(r);
            return r;
        }

        public async Task<HttpResponseMessage> UploadAsync(string url, byte[] arquivo,
            string? nome = null, string? inicio = null, string? fim = null,
            string contentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")
        {
            await GarantirXsrfAsync();
            using var form = new MultipartFormDataContent();
            if (nome is not null) form.Add(new StringContent(nome), "nome");
            if (inicio is not null) form.Add(new StringContent(inicio), "inicio");
            if (fim is not null) form.Add(new StringContent(fim), "fim");
            var fileContent = new ByteArrayContent(arquivo);
            fileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);
            form.Add(fileContent, "arquivo", "he.xlsx");
            using var req = new HttpRequestMessage(HttpMethod.Post, url) { Content = form };
            Anexar(req);
            req.Headers.Add("X-XSRF-TOKEN", _xsrf!);
            var r = await _http.SendAsync(req);
            Coletar(r);
            return r;
        }

        private async Task GarantirXsrfAsync()
        {
            if (_xsrf is not null) return;
            using var resp = await GetAsync("/api/antiforgery");
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            _xsrf = doc.RootElement.GetProperty("requestToken").GetString();
        }

        private void Anexar(HttpRequestMessage req)
        {
            if (_cookies.Count > 0)
                req.Headers.Add("Cookie", string.Join("; ", _cookies.Select(k => k.Key + "=" + k.Value)));
            req.Headers.Add("Origin", Origin);
        }

        private void Coletar(HttpResponseMessage r)
        {
            if (!r.Headers.TryGetValues("Set-Cookie", out var set)) return;
            foreach (var v in set)
            {
                var s = v.Split(';')[0];
                var i = s.IndexOf('=');
                if (i <= 0) continue;
                var nome = s[..i].Trim();
                var valor = s[(i + 1)..];
                if (valor.Length == 0) _cookies.Remove(nome);
                else _cookies[nome] = valor;
            }
        }
    }
}
