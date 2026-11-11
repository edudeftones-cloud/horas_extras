using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using He.App.Data;
using He.App.Domain;
using He.App.Identity;
using He.App.Tests.Fakes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace He.App.Tests.Api;

public class DadosPessoaisApiTests
{
    private const string Sam = "paulo.ad";
    private const string Sid = "S-1-5-21-x-3001";
    private const string NomeTitular = "PAULO";
    private const string ChapaTitular = "000101";
    private const string ChapaHomonimo = "000999";

    // ----- exportação (spec 2.1) ------------------------------------------

    [Fact]
    public async Task Export_por_sam_traz_as_seis_secoes_preenchidas()
    {
        using var host = await CriarAsync();
        await SemearAsync(host.Factory);
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var r = await c.GetAsync($"/api/admin/dados/exportar?sam={Sam}");
        Assert.Equal(200, (int)r.StatusCode);

        var corpo = await r.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(corpo);
        var root = doc.RootElement;

        foreach (var chave in new[] { "pessoa", "vinculos", "lancamentos", "folha",
                                      "divergencias", "eventosAcesso", "auditoria" })
            Assert.True(root.TryGetProperty(chave, out _), $"seção '{chave}' ausente: {corpo}");

        Assert.Equal(Sam, root.GetProperty("pessoa").GetProperty("sam").GetString());
        Assert.Equal(Sid, root.GetProperty("pessoa").GetProperty("sid").GetString());
        Assert.Single(root.GetProperty("vinculos").EnumerateArray());
        Assert.NotEmpty(root.GetProperty("lancamentos").EnumerateArray());
        Assert.NotEmpty(root.GetProperty("folha").EnumerateArray());
        Assert.NotEmpty(root.GetProperty("divergencias").EnumerateArray());
    }

    // O export cobre o histórico inteiro, não só a competência ativa: direito de acesso
    // alcança tudo que o controlador guarda. Duas competências semeadas, ambas no payload.
    [Fact]
    public async Task Export_cobre_todas_as_competencias_nao_so_a_ativa()
    {
        using var host = await CriarAsync();
        await SemearAsync(host.Factory, segundaCompetencia: true);
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var r = await c.GetAsync($"/api/admin/dados/exportar?sam={Sam}");
        Assert.Equal(200, (int)r.StatusCode);

        using var doc = JsonDocument.Parse(await r.Content.ReadAsStringAsync());
        var competencias = doc.RootElement.GetProperty("lancamentos").EnumerateArray()
            .Select(l => l.GetProperty("competencia").GetString())
            .Distinct().ToList();

        Assert.Equal(2, competencias.Count);
        Assert.Contains("Setembro/2026", competencias);
        Assert.Contains("Agosto/2026", competencias);
    }

    // Colaborador sem vínculo AD só é alcançável por chapa — se o export exigisse sam,
    // a maioria dos titulares ficaria sem como exercer o direito de acesso.
    [Fact]
    public async Task Export_por_chapa_funciona_sem_vinculo_ad()
    {
        using var host = await CriarAsync();
        await SemearAsync(host.Factory, comVinculo: false);
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var r = await c.GetAsync($"/api/admin/dados/exportar?chapa={ChapaTitular}");
        Assert.Equal(200, (int)r.StatusCode);

        using var doc = JsonDocument.Parse(await r.Content.ReadAsStringAsync());
        var root = doc.RootElement;
        Assert.Equal(ChapaTitular, root.GetProperty("pessoa").GetProperty("chapa").GetString());
        Assert.Equal(NomeTitular, root.GetProperty("pessoa").GetProperty("nome").GetString());
        Assert.Empty(root.GetProperty("vinculos").EnumerateArray());
        Assert.NotEmpty(root.GetProperty("lancamentos").EnumerateArray());
    }

    // Quando a matricula TEM vinculo AD, o export por chapa precisa trazer vinculo, eventos
    // de acesso e auditoria tambem — senao o direito de acesso sai incompleto so porque o
    // operador consultou pelo identificador "errado".
    [Fact]
    public async Task Export_por_chapa_com_vinculo_traz_vinculo_e_eventos()
    {
        using var host = await CriarAsync();
        await SemearAsync(host.Factory);   // semeia COM vinculo
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var r = await c.GetAsync($"/api/admin/dados/exportar?chapa={ChapaTitular}");
        Assert.Equal(200, (int)r.StatusCode);

        using var doc = JsonDocument.Parse(await r.Content.ReadAsStringAsync());
        var root = doc.RootElement;
        Assert.Single(root.GetProperty("vinculos").EnumerateArray());
        Assert.NotEmpty(root.GetProperty("eventosAcesso").EnumerateArray());
    }

    // Pessoa que só aparece na folha (sem lançamento de extra): o export por chapa também
    // precisa achar o vínculo AD pelo nome gravado na folha.
    [Fact]
    public async Task Export_por_chapa_de_pessoa_so_na_folha_traz_vinculo_AD()
    {
        using var host = await CriarAsync();
        using (var scope = host.Factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<HeStore>().SubstituirFolhaAsync(new FolhaDados
            {
                Nome = "09/2026", Ano = 2026, Mes = 9,
                Lancamentos =
                {
                    new FolhaLancamentoDados { Chapa = "000202", Nome = "SO FOLHA", Funcao = "F",
                        Secao = "SETOR UM", Evento = "HE60", Horas = 1m, Valor = 10m },
                },
            }, "admin");
            await scope.ServiceProvider.GetRequiredService<HeStore>()
                .VincularAsync(Sid, Sam, "So Folha", Texto.Norm("SO FOLHA"), "admin");
        }
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var r = await c.GetAsync("/api/admin/dados/exportar?chapa=000202");
        Assert.Equal(200, (int)r.StatusCode);
        using var doc = JsonDocument.Parse(await r.Content.ReadAsStringAsync());
        Assert.Single(doc.RootElement.GetProperty("vinculos").EnumerateArray());
    }

    // Exclusão manual da BASE de gestores guarda chapa e nome: entra no export e some na anonimização.
    [Fact]
    public async Task Export_inclui_exclusoes_manuais_do_titular()
    {
        using var host = await CriarAsync();
        await SemearAsync(host.Factory);
        await SemearExclusaoManualAsync(host.Factory);
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var r = await c.GetAsync($"/api/admin/dados/exportar?chapa={ChapaTitular}");
        Assert.Equal(200, (int)r.StatusCode);
        using var doc = JsonDocument.Parse(await r.Content.ReadAsStringAsync());
        var exclusao = Assert.Single(doc.RootElement.GetProperty("exclusoesManuais").EnumerateArray());
        Assert.Equal("101", exclusao.GetProperty("chaveChapa").GetString());
        Assert.Equal("admin", exclusao.GetProperty("por").GetString());
    }

    // Ações feitas SOBRE o titular por outro operador (conceder acesso, excluir/reativar da
    // BASE, pedidos LGPD) são gravadas com o SAM do autor e o titular no Detalhe. O direito de
    // acesso alcança essas linhas; nome que só começa igual (homônimo parcial) não entra.
    [Fact]
    public async Task Export_inclui_auditoria_sobre_o_titular_feita_por_outro_autor()
    {
        using var host = await CriarAsync();
        await SemearAsync(host.Factory);
        using (var scope = host.Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var norm = Texto.Norm(NomeTitular);
            db.AuditoriaAdmin.AddRange(
                new AuditoriaAdmin { Utc = DateTime.UtcNow, SamAccountName = "outro.auditor", Acao = "conceder-acesso",
                    Detalhe = $"norm={norm}; secoes=SETOR UM; subordinadas=True; ate=-; motivo=ferias" },
                new AuditoriaAdmin { Utc = DateTime.UtcNow, SamAccountName = "outro.auditor", Acao = "lgpd-exportar",
                    Detalhe = $"chapa={ChapaTitular}" },
                new AuditoriaAdmin { Utc = DateTime.UtcNow, SamAccountName = "outro.auditor", Acao = "conceder-acesso",
                    Detalhe = $"norm={norm} SILVA; secoes=SETOR DOIS; subordinadas=False; ate=-; motivo=x" },
                // motivo é texto livre: um ";norm=" digitado nele não pode atribuir a linha ao titular
                new AuditoriaAdmin { Utc = DateTime.UtcNow, SamAccountName = "outro.auditor", Acao = "conceder-acesso",
                    Detalhe = $"norm=OUTRA PESSOA; secoes=SETOR TRES; subordinadas=False; ate=-; motivo=ferias; norm={norm}" });
            await db.SaveChangesAsync();
        }
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var r = await c.GetAsync($"/api/admin/dados/exportar?sam={Sam}");
        Assert.Equal(200, (int)r.StatusCode);
        using var doc = JsonDocument.Parse(await r.Content.ReadAsStringAsync());
        var detalhes = doc.RootElement.GetProperty("auditoria").EnumerateArray()
            .Where(a => a.GetProperty("sam").GetString() == "outro.auditor")
            .Select(a => a.GetProperty("detalhe").GetString()).ToList();

        Assert.Contains(detalhes, d => d!.Contains("secoes=SETOR UM"));
        Assert.Contains(detalhes, d => d == $"chapa={ChapaTitular}");
        Assert.DoesNotContain(detalhes, d => d!.Contains("SETOR DOIS"));
        Assert.DoesNotContain(detalhes, d => d!.Contains("SETOR TRES"));
    }

    [Fact]
    public async Task Anonimizar_remove_exclusoes_manuais_do_titular()
    {
        using var host = await CriarAsync();
        await SemearAsync(host.Factory);
        await SemearExclusaoManualAsync(host.Factory);
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var r = await c.PostJsonAsync("/api/admin/dados/anonimizar", new { chapa = ChapaTitular, motivo = "teste" });
        Assert.Equal(200, (int)r.StatusCode);
        using var doc = JsonDocument.Parse(await r.Content.ReadAsStringAsync());
        Assert.Equal(1, doc.RootElement.GetProperty("anonimizados").GetProperty("exclusoesManuais").GetInt32());

        using var scope = host.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Empty(await db.TitularesExcluidosManual.ToListAsync());
    }

    private static async Task SemearExclusaoManualAsync(WebApplicationFactory<Program> factory)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.TitularesExcluidosManual.Add(new TitularExcluidoManual
        {
            ChaveChapa = Texto.ChaveChapa(ChapaTitular), NormNome = Texto.Norm(NomeTitular),
            ExcluidoEm = DateTime.UtcNow, Por = "admin",
        });
        await db.SaveChangesAsync();
    }

    // Homonimos: o vinculo AD casa por NOME, nao por matricula. Entregar o conjunto inteiro
    // devolveria o historico de outra pessoa a quem pediu o seu.
    [Fact]
    public async Task Export_com_homonimo_retorna_409_pedindo_desambiguacao()
    {
        using var host = await CriarAsync();
        await SemearAsync(host.Factory, comHomonimo: true);
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var r = await c.GetAsync($"/api/admin/dados/exportar?sam={Sam}");
        Assert.Equal(409, (int)r.StatusCode);

        using var doc = JsonDocument.Parse(await r.Content.ReadAsStringAsync());
        var chapas = doc.RootElement.GetProperty("chapas").EnumerateArray()
            .Select(x => x.GetString()).ToList();
        Assert.Contains(ChapaTitular, chapas);
        Assert.Contains(ChapaHomonimo, chapas);
    }

    // Pior que no export: a anonimizacao e irreversivel, entao atingir o homonimo errado
    // nao tem desfazer.
    [Fact]
    public async Task Anonimizar_com_homonimo_retorna_409_e_nao_altera_nada()
    {
        using var host = await CriarAsync();
        await SemearAsync(host.Factory, comHomonimo: true);
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var r = await c.PostJsonAsync("/api/admin/dados/anonimizar",
            new { sam = Sam, motivo = "pedido" });
        Assert.Equal(409, (int)r.StatusCode);

        using var scope = host.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        // Nenhum dos dois homonimos foi tocado.
        Assert.Equal(NomeTitular, (await db.Lancamentos.FirstAsync(l => l.Chapa == ChapaTitular)).Nome);
        Assert.Equal(NomeTitular, (await db.Lancamentos.FirstAsync(l => l.Chapa == ChapaHomonimo)).Nome);
        Assert.Empty(await db.AuditoriaAdmin.Where(a => a.Acao == "lgpd-anonimizar").ToListAsync());
    }

    [Theory]
    [InlineData("?sam=paulo.ad&chapa=000101")]  // ambíguo: qual titular ficaria na trilha?
    [InlineData("")]                            // nenhum: exportaria a base inteira
    public async Task Export_exige_exatamente_um_parametro(string query)
    {
        using var host = await CriarAsync();
        await SemearAsync(host.Factory);
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var r = await c.GetAsync("/api/admin/dados/exportar" + query);
        Assert.Equal(400, (int)r.StatusCode);
        Assert.Contains("exatamente um", await r.Content.ReadAsStringAsync());
    }

    // 404, não 200 com payload vazio: confirma inexistência sem ambiguidade.
    [Fact]
    public async Task Export_de_titular_inexistente_retorna_404()
    {
        using var host = await CriarAsync();
        await SemearAsync(host.Factory);
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var r = await c.GetAsync("/api/admin/dados/exportar?sam=ninguem.ad");
        Assert.Equal(404, (int)r.StatusCode);
    }

    [Fact]
    public async Task Export_grava_trilha_de_auditoria_sem_o_conteudo_exportado()
    {
        using var host = await CriarAsync();
        await SemearAsync(host.Factory);
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var r = await c.GetAsync($"/api/admin/dados/exportar?sam={Sam}");
        Assert.Equal(200, (int)r.StatusCode);

        using var scope = host.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var trilha = await db.AuditoriaAdmin.Where(a => a.Acao == "lgpd-export").ToListAsync();

        var reg = Assert.Single(trilha);
        Assert.Equal("admin", reg.SamAccountName);          // quem exportou
        Assert.Contains(Sam, reg.Detalhe);                   // de quem
        // O conteúdo exportado NÃO pode entrar na trilha — seria duplicar o dado pessoal
        // num lugar que a anonimização preserva de propósito.
        Assert.DoesNotContain("lancamentos", reg.Detalhe);
        Assert.DoesNotContain(NomeTitular, reg.Detalhe);
    }

    [Fact]
    public async Task Export_responde_como_anexo_e_sem_cache()
    {
        using var host = await CriarAsync();
        await SemearAsync(host.Factory);
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var r = await c.GetAsync($"/api/admin/dados/exportar?sam={Sam}");
        Assert.Equal(200, (int)r.StatusCode);

        var cd = r.Content.Headers.TryGetValues("Content-Disposition", out var vals)
            ? string.Join(" ", vals)
            : r.Headers.TryGetValues("Content-Disposition", out var hv) ? string.Join(" ", hv) : "";
        Assert.Contains("attachment", cd);
        Assert.Contains("dados-pessoais-", cd);
        Assert.Contains("no-store", string.Join(" ", r.Headers.GetValues("Cache-Control")));
    }

    [Fact]
    public async Task Export_para_gestor_nao_auditor_retorna_403()
    {
        using var host = await CriarAsync(f => f.EhAuditor = false);
        await SemearAsync(host.Factory);
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "gestor", senha = "x" });

        var r = await c.GetAsync($"/api/admin/dados/exportar?sam={Sam}");
        Assert.Equal(403, (int)r.StatusCode);
    }

    [Fact]
    public async Task Export_sem_sessao_retorna_401()
    {
        using var host = await CriarAsync();
        await SemearAsync(host.Factory);
        using var c = new Cliente(host.Factory);

        var r = await c.GetAsync($"/api/admin/dados/exportar?sam={Sam}");
        Assert.Equal(401, (int)r.StatusCode);
    }

    // Alvo vem da query string e vai para um header HTTP: CRLF ou barra no nome de arquivo
    // permitiria injeção de header / path traversal.
    [Theory]
    [InlineData("a\r\nX-Injetado: 1", "aX-Injetado1")]
    [InlineData("../../etc/passwd", "....etcpasswd")]
    [InlineData("!!!", "titular")]
    [InlineData("paulo.ad", "paulo.ad")]
    public void Sanitizar_remove_o_que_nao_pode_ir_para_header(string bruto, string esperado)
        => Assert.Equal(esperado, He.App.Api.DadosPessoaisEndpoints.Sanitizar(bruto));

    // ----- anonimizacao (spec 2.2) ----------------------------------------

    [Fact]
    public async Task Anonimizar_zera_campos_pessoais_e_preserva_agregados()
    {
        using var host = await CriarAsync();
        await SemearAsync(host.Factory);
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var r = await c.PostJsonAsync("/api/admin/dados/anonimizar",
            new { chapa = ChapaTitular, motivo = "pedido do titular" });
        Assert.Equal(200, (int)r.StatusCode);

        using var doc = JsonDocument.Parse(await r.Content.ReadAsStringAsync());
        var pseudo = doc.RootElement.GetProperty("pseudonimo").GetString()!;
        Assert.StartsWith("ANON-", pseudo);
        // 12 hex = 48 bits. Com 6 hex (24 bits) e ~10 mil colaboradores a expectativa era de
        // ~3 colisoes, e colisao funde pessoas distintas em agregado por nome.
        Assert.Equal("ANON-".Length + 12, pseudo.Length);

        using var scope = host.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var lanc = await db.Lancamentos.FirstAsync(l => l.Chapa == ChapaTitular);
        Assert.Equal(pseudo, lanc.Nome);
        Assert.Equal("", lanc.Funcao);
        // Agregado preservado: sem isso o historico de horas da secao mudaria
        // retroativamente e o painel passaria a mentir sobre o passado.
        Assert.Equal(60, lanc.Minutos);

        var fol = await db.FolhaLancamentos.FirstAsync(l => l.Chapa == ChapaTitular);
        Assert.Equal(pseudo, fol.Nome);
        Assert.Equal(500m, fol.Valor);
        Assert.Equal(2m, fol.Horas);

        var div = await db.DivergenciaLancamentos.FirstAsync(l => l.Chapa == ChapaTitular);
        Assert.Equal(pseudo, div.Nome);
        Assert.Equal("", div.Horario);            // jornada individual e dado pessoal
        Assert.Equal("09:39", div.ExtraAcima2h);  // o fato da divergencia permanece
        Assert.Equal(2, div.BatidasIncluidas);
    }

    [Fact]
    public async Task Anonimizar_por_sam_remove_vinculo_e_mascara_evento_de_acesso()
    {
        using var host = await CriarAsync();
        await SemearAsync(host.Factory);
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var r = await c.PostJsonAsync("/api/admin/dados/anonimizar",
            new { sam = Sam, motivo = "desligamento" });
        Assert.Equal(200, (int)r.StatusCode);

        using var doc = JsonDocument.Parse(await r.Content.ReadAsStringAsync());
        var pseudo = doc.RootElement.GetProperty("pseudonimo").GetString()!;
        Assert.Equal(1, doc.RootElement.GetProperty("anonimizados").GetProperty("vinculos").GetInt32());

        using var scope = host.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.Empty(await db.Vinculos.Where(v => v.SamAccountName == Sam).ToListAsync());

        // EventoAcesso e log de navegacao, nao trilha de obrigacao legal: pseudonimiza por
        // inteiro. O SAM do AD costuma ser "nome.sobrenome", entao mante-lo deixaria a
        // pessoa identificada justamente nos registros de uso do painel.
        Assert.Empty(await db.EventosAcesso.Where(e => e.SamAccountName == Sam).ToListAsync());
        var ev = await db.EventosAcesso.FirstAsync();
        Assert.Equal(pseudo, ev.DisplayName);
        Assert.Equal(pseudo, ev.SamAccountName);
    }

    // Anonimizar por chapa tem que alcancar o vinculo AD e os eventos de acesso. Sem isso a
    // pessoa seguia totalmente identificada (DisplayNameAD, ObjectSid, SAM) so porque o
    // operador pediu pela matricula em vez da conta.
    [Fact]
    public async Task Anonimizar_por_chapa_tambem_remove_vinculo_e_alcanca_eventos()
    {
        using var host = await CriarAsync();
        await SemearAsync(host.Factory);
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var r = await c.PostJsonAsync("/api/admin/dados/anonimizar",
            new { chapa = ChapaTitular, motivo = "teste" });
        Assert.Equal(200, (int)r.StatusCode);

        using var doc = JsonDocument.Parse(await r.Content.ReadAsStringAsync());
        var anon = doc.RootElement.GetProperty("anonimizados");
        Assert.Equal(1, anon.GetProperty("vinculos").GetInt32());
        Assert.Equal(1, anon.GetProperty("eventos").GetInt32());

        using var scope = host.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Empty(await db.Vinculos.ToListAsync());
    }

    // As quatro marcacoes de ponto sao o dado mais sensivel da tabela de divergencias: a
    // jornada da pessoa minuto a minuto. Limpar so `Horario` e deixar Batida1..4 seria
    // incoerente com a propria justificativa.
    [Fact]
    public async Task Anonimizar_apaga_batidas_de_ponto_e_horas_trabalhadas()
    {
        using var host = await CriarAsync();
        await SemearAsync(host.Factory);
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var r = await c.PostJsonAsync("/api/admin/dados/anonimizar",
            new { chapa = ChapaTitular, motivo = "teste" });
        Assert.Equal(200, (int)r.StatusCode);

        using var scope = host.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var div = await db.DivergenciaLancamentos.FirstAsync(l => l.Chapa == ChapaTitular);

        Assert.Null(div.Batida1);
        Assert.Null(div.Batida2);
        Assert.Null(div.HTrab);
        Assert.Equal("", div.Horario);
        // O fato da divergencia permanece: e o que sustenta o indicador.
        Assert.Equal("09:39", div.ExtraAcima2h);
    }

    [Fact]
    public async Task Anonimizar_e_idempotente_e_o_pseudonimo_e_estavel()
    {
        using var host = await CriarAsync();
        await SemearAsync(host.Factory);
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var r1 = await c.PostJsonAsync("/api/admin/dados/anonimizar",
            new { chapa = ChapaTitular, motivo = "primeira" });
        Assert.Equal(200, (int)r1.StatusCode);
        using var d1 = JsonDocument.Parse(await r1.Content.ReadAsStringAsync());

        var r2 = await c.PostJsonAsync("/api/admin/dados/anonimizar",
            new { chapa = ChapaTitular, motivo = "segunda" });
        Assert.Equal(200, (int)r2.StatusCode);
        using var d2 = JsonDocument.Parse(await r2.Content.ReadAsStringAsync());

        // Mesma chapa -> mesmo pseudonimo, senao as linhas ja anonimizadas deixariam
        // de agrupar com as novas e o agregado por pessoa se fragmentaria.
        Assert.Equal(d1.RootElement.GetProperty("pseudonimo").GetString(),
                     d2.RootElement.GetProperty("pseudonimo").GetString());
        Assert.Equal(d1.RootElement.GetProperty("anonimizados").GetProperty("lancamentos").GetInt32(),
                     d2.RootElement.GetProperty("anonimizados").GetProperty("lancamentos").GetInt32());
    }

    [Fact]
    public async Task Anonimizar_grava_trilha_sem_o_nome_original()
    {
        using var host = await CriarAsync();
        await SemearAsync(host.Factory);
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var r = await c.PostJsonAsync("/api/admin/dados/anonimizar",
            new { chapa = ChapaTitular, motivo = "pedido formal 123" });
        Assert.Equal(200, (int)r.StatusCode);

        using var scope = host.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var reg = Assert.Single(await db.AuditoriaAdmin.Where(a => a.Acao == "lgpd-anonimizar").ToListAsync());

        Assert.Equal("admin", reg.SamAccountName);
        Assert.Contains("pedido formal 123", reg.Detalhe);
        Assert.Contains("ANON-", reg.Detalhe);
        // Nome original na trilha desfaria a anonimizacao dentro da propria prova
        // de que ela aconteceu.
        Assert.DoesNotContain(NomeTitular, reg.Detalhe);
    }

    // AuditoriaAdmin e preservada de proposito: trilha tem base legal propria e e o que
    // prova quem fez o que. Anonimiza-la apagaria a prova da propria anonimizacao.
    [Fact]
    public async Task Anonimizar_preserva_a_trilha_de_auditoria_existente()
    {
        using var host = await CriarAsync();
        await SemearAsync(host.Factory);
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        using (var scope = host.Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.AuditoriaAdmin.Add(new AuditoriaAdmin
            {
                Utc = DateTime.UtcNow, SamAccountName = Sam, Acao = "import", Detalhe = "anterior",
            });
            await db.SaveChangesAsync();
        }

        await c.PostJsonAsync("/api/admin/dados/anonimizar", new { sam = Sam, motivo = "x" });

        using var scope2 = host.Factory.Services.CreateScope();
        var db2 = scope2.ServiceProvider.GetRequiredService<AppDbContext>();
        var antiga = await db2.AuditoriaAdmin.FirstAsync(a => a.Acao == "import");
        Assert.Equal(Sam, antiga.SamAccountName);
        Assert.Equal("anterior", antiga.Detalhe);
    }

    [Fact]
    public async Task Anonimizar_sem_motivo_retorna_400()
    {
        using var host = await CriarAsync();
        await SemearAsync(host.Factory);
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var r = await c.PostJsonAsync("/api/admin/dados/anonimizar",
            new { chapa = ChapaTitular, motivo = "   " });
        Assert.Equal(400, (int)r.StatusCode);
        Assert.Contains("motivo", await r.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Anonimizar_exige_exatamente_um_parametro()
    {
        using var host = await CriarAsync();
        await SemearAsync(host.Factory);
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var ambos = await c.PostJsonAsync("/api/admin/dados/anonimizar",
            new { sam = Sam, chapa = ChapaTitular, motivo = "x" });
        Assert.Equal(400, (int)ambos.StatusCode);

        var nenhum = await c.PostJsonAsync("/api/admin/dados/anonimizar", new { motivo = "x" });
        Assert.Equal(400, (int)nenhum.StatusCode);
    }

    [Fact]
    public async Task Anonimizar_sem_antiforgery_retorna_400()
    {
        using var host = await CriarAsync();
        await SemearAsync(host.Factory);
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var r = await c.PostJsonSemXsrfAsync("/api/admin/dados/anonimizar",
            new { chapa = ChapaTitular, motivo = "x" });
        Assert.Equal(400, (int)r.StatusCode);
        Assert.Contains("antiforgery", await r.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Anonimizar_de_titular_inexistente_retorna_404()
    {
        using var host = await CriarAsync();
        await SemearAsync(host.Factory);
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var r = await c.PostJsonAsync("/api/admin/dados/anonimizar",
            new { chapa = "999999", motivo = "x" });
        Assert.Equal(404, (int)r.StatusCode);
    }

    [Fact]
    public async Task Anonimizar_para_gestor_nao_auditor_retorna_403()
    {
        using var host = await CriarAsync(f => f.EhAuditor = false);
        await SemearAsync(host.Factory);
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "gestor", senha = "x" });

        var r = await c.PostJsonAsync("/api/admin/dados/anonimizar",
            new { chapa = ChapaTitular, motivo = "x" });
        Assert.Equal(403, (int)r.StatusCode);
    }

    // ----- security.txt (spec 2.4) ----------------------------------------

    // Precisa responder a quem esta FORA e achou uma falha: sem sessao, sem cookie.
    [Fact]
    public async Task Security_txt_responde_sem_autenticacao()
    {
        using var host = await CriarAsync(cfg: new Dictionary<string, string?>
        {
            ["Security:Contact"] = "mailto:seguranca@exemplo.org",
        });
        using var c = new Cliente(host.Factory);

        var r = await c.GetAsync("/.well-known/security.txt");
        Assert.Equal(200, (int)r.StatusCode);

        var corpo = await r.Content.ReadAsStringAsync();
        Assert.Contains("Contact: mailto:seguranca@exemplo.org", corpo);
        Assert.Contains("Expires:", corpo);   // obrigatorio pela RFC 9116
        Assert.Contains("Preferred-Languages:", corpo);
    }

    // Publicar com contato placeholder manda o pesquisador escrever para ninguem,
    // e a falha fica sem reporte. 404 e mais honesto que um contato falso.
    [Fact]
    public async Task Security_txt_sem_contato_configurado_retorna_404()
    {
        using var host = await CriarAsync();
        using var c = new Cliente(host.Factory);

        var r = await c.GetAsync("/.well-known/security.txt");
        Assert.Equal(404, (int)r.StatusCode);
    }

    [Fact]
    public async Task Security_txt_respeita_expires_configurado()
    {
        using var host = await CriarAsync(cfg: new Dictionary<string, string?>
        {
            ["Security:Contact"] = "mailto:a@b.org",
            ["Security:Expires"] = "2027-01-01T00:00:00Z",
        });
        using var c = new Cliente(host.Factory);

        var r = await c.GetAsync("/.well-known/security.txt");
        Assert.Contains("Expires: 2027-01-01T00:00:00Z", await r.Content.ReadAsStringAsync());
    }

    // ----- flag de seguranca da anonimizacao -------------------------------

    // Default seguro: a anonimizacao e a unica operacao do sistema que destroi dado de
    // forma irreversivel, e a pergunta que define se ela esta certa (preservar a matricula
    // atende ao pedido de eliminacao?) ainda depende do DPO. Sem config explicita, fora.
    [Fact]
    public async Task Anonimizar_vem_desabilitada_por_padrao()
    {
        using var host = await CriarAsync(anonimizacaoHabilitada: false);
        await SemearAsync(host.Factory);
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var r = await c.PostJsonAsync("/api/admin/dados/anonimizar",
            new { chapa = ChapaTitular, motivo = "pedido" });

        // 503, nao 403: 403 significa "nao e auditor" e confundiria o diagnostico.
        Assert.Equal(503, (int)r.StatusCode);
        Assert.Contains("DPO", await r.Content.ReadAsStringAsync());

        // E, o que mais importa: nada foi alterado.
        using var scope = host.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(NomeTitular, (await db.Lancamentos.FirstAsync(l => l.Chapa == ChapaTitular)).Nome);
        Assert.NotEmpty(await db.Vinculos.ToListAsync());
        Assert.Empty(await db.AuditoriaAdmin.Where(a => a.Acao == "lgpd-anonimizar").ToListAsync());
    }

    // GetValue<bool> LANCA com valor vazio ou nao-booleano, o que viraria 500 no endpoint.
    // Qualquer valor que nao seja "true" tem que deixar desligado, sem excecao.
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("1")]
    [InlineData("yes")]
    [InlineData("sim")]
    [InlineData("FALSE")]
    public async Task Anonimizar_com_flag_ilegivel_fica_desligada_sem_estourar(string valor)
    {
        using var host = await CriarAsync(anonimizacaoHabilitada: false,
            cfg: new Dictionary<string, string?> { ["Lgpd:AnonimizacaoHabilitada"] = valor });
        await SemearAsync(host.Factory);
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var r = await c.PostJsonAsync("/api/admin/dados/anonimizar",
            new { chapa = ChapaTitular, motivo = "pedido" });

        Assert.Equal(503, (int)r.StatusCode);
    }

    [Fact]
    public async Task Anonimizar_com_flag_true_funciona()
    {
        using var host = await CriarAsync(anonimizacaoHabilitada: false,
            cfg: new Dictionary<string, string?> { ["Lgpd:AnonimizacaoHabilitada"] = "true" });
        await SemearAsync(host.Factory);
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var r = await c.PostJsonAsync("/api/admin/dados/anonimizar",
            new { chapa = ChapaTitular, motivo = "pedido" });

        Assert.Equal(200, (int)r.StatusCode);
    }

    // O export e leitura: nao pode ser derrubado junto com a flag da anonimizacao, senao
    // desligar a operacao perigosa tiraria tambem o direito de acesso do titular.
    [Fact]
    public async Task Export_continua_funcionando_com_anonimizacao_desabilitada()
    {
        using var host = await CriarAsync(anonimizacaoHabilitada: false);
        await SemearAsync(host.Factory);
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var r = await c.GetAsync($"/api/admin/dados/exportar?sam={Sam}");
        Assert.Equal(200, (int)r.StatusCode);
    }

    // Chapa gravada com zero à esquerda ("021975") e consultada sem ("21975") é a mesma
    // pessoa: o export tem que achar a folha, senão o direito de acesso sai vazio.
    [Fact]
    public async Task Exportar_por_chapa_sem_zero_encontra_folha_gravada_com_zero()
    {
        using var host = await CriarAsync();
        using (var scope = host.Factory.Services.CreateScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<HeStore>();
            await store.SubstituirFolhaAsync(new FolhaDados
            {
                Nome = "09/2026",
                Ano = 2026,
                Mes = 9,
                Lancamentos =
                {
                    new FolhaLancamentoDados
                    {
                        Chapa = "021975", Nome = "MARIA", Funcao = "AUXILIAR",
                        Secao = "SETOR UM", Evento = "HE60", Horas = 3m, Valor = 700m,
                    },
                },
            }, "admin");
        }
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var r = await c.GetAsync("/api/admin/dados/exportar?chapa=21975");
        Assert.Equal(200, (int)r.StatusCode);

        using var doc = JsonDocument.Parse(await r.Content.ReadAsStringAsync());
        var folha = doc.RootElement.GetProperty("folha").EnumerateArray().ToList();
        Assert.Single(folha);
        Assert.Equal("021975", folha[0].GetProperty("chapa").GetString());
    }

    // Recorte de evento de outro gestor com o nome do titular: o nome tem que sair junto.
    [Fact]
    public async Task Anonimizar_limpa_nome_do_titular_no_recorte_de_outros_gestores()
    {
        using var host = await CriarAsync();
        await SemearAsync(host.Factory);
        using (var scope = host.Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.EventosAcesso.Add(new EventoAcesso
            {
                Utc = DateTime.UtcNow, SamAccountName = "gestor.ad", DisplayName = "Gestor",
                Tipo = "filtro", Pagina = "/painel.html", Recorte = NomeTitular,
            });
            await db.SaveChangesAsync();
        }
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var r = await c.PostJsonAsync("/api/admin/dados/anonimizar",
            new { chapa = ChapaTitular, motivo = "teste" });
        Assert.Equal(200, (int)r.StatusCode);
        using var doc = JsonDocument.Parse(await r.Content.ReadAsStringAsync());
        var pseudo = doc.RootElement.GetProperty("pseudonimo").GetString()!;

        using var scope2 = host.Factory.Services.CreateScope();
        var db2 = scope2.ServiceProvider.GetRequiredService<AppDbContext>();
        var outro = await db2.EventosAcesso.FirstAsync(e => e.SamAccountName == "gestor.ad");
        Assert.Equal(pseudo, outro.Recorte);
    }

    // Titular com vínculo AD e só folha (sem extras): o export por SAM tem que trazer a folha.
    [Fact]
    public async Task Exportar_por_sam_inclui_folha_sem_extra()
    {
        using var host = await CriarAsync();
        using (var scope = host.Factory.Services.CreateScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<HeStore>();
            await store.SubstituirFolhaAsync(new FolhaDados
            {
                Nome = "09/2026",
                Ano = 2026,
                Mes = 9,
                Lancamentos =
                {
                    new FolhaLancamentoDados
                    {
                        Chapa = "000202", Nome = "CARLOS", Funcao = "AUXILIAR",
                        Secao = "SETOR UM", Evento = "HE60", Horas = 3m, Valor = 700m,
                    },
                },
            }, "admin");
            await store.VincularAsync("S-1-5-21-x-3002", "carlos.ad", "Carlos", Texto.Norm("CARLOS"), "admin");
        }
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var r = await c.GetAsync("/api/admin/dados/exportar?sam=carlos.ad");
        Assert.Equal(200, (int)r.StatusCode);

        using var doc = JsonDocument.Parse(await r.Content.ReadAsStringAsync());
        Assert.Empty(doc.RootElement.GetProperty("lancamentos").EnumerateArray().ToList());
        var folha = doc.RootElement.GetProperty("folha").EnumerateArray().ToList();
        Assert.Single(folha);
        Assert.Equal("000202", folha[0].GetProperty("chapa").GetString());
    }

    // Pedido de eliminação com a flag desligada: não executa, mas fica registrado (quem pediu,
    // quando, qual titular) para que o pedido não se perca enquanto o DPO não valida.
    [Fact]
    public async Task Pedido_de_eliminacao_com_flag_desligada_fica_registrado()
    {
        using var host = await CriarAsync(anonimizacaoHabilitada: false);
        await SemearAsync(host.Factory);
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var r = await c.PostJsonAsync("/api/admin/dados/anonimizar",
            new { chapa = ChapaTitular, motivo = "pedido" });
        Assert.Equal(503, (int)r.StatusCode);

        using var scope = host.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var pedido = Assert.Single(await db.AuditoriaAdmin
            .Where(a => a.Acao == "lgpd-eliminacao-pedido").ToListAsync());
        Assert.Equal("admin", pedido.SamAccountName);
        Assert.Equal("sam=-;chapa=" + ChapaTitular + ";flag=off", pedido.Detalhe);
        Assert.DoesNotContain(NomeTitular, pedido.Detalhe);
    }

    // secure_delete zera o conteúdo apagado nas páginas livres do SQLite; sem ele, o nome
    // anonimizado continua legível no arquivo .db depois do UPDATE.
    [Fact]
    public async Task Conexao_tem_secure_delete_ligado()
    {
        var dir = Path.Combine(Path.GetTempPath(), "he-pragma-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var opts = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite("Data Source=" + Path.Combine(dir, "pragma.db"))
            .AddInterceptors(new PragmaConnectionInterceptor())
            .Options;

        await using (var db = new AppDbContext(opts))
        {
            await db.Database.OpenConnectionAsync();
            using var cmd = db.Database.GetDbConnection().CreateCommand();
            cmd.CommandText = "PRAGMA secure_delete";
            Assert.Equal(1, Convert.ToInt32(await cmd.ExecuteScalarAsync()));
        }

        // Libera as conexões do pool antes de apagar o diretório (o arquivo fica travado no Windows).
        SqliteConnection.ClearAllPools();
        Directory.Delete(dir, recursive: true);
    }

    // Com a flag desligada, antiforgery e validação rodam ANTES do registro: pedido sem token
    // válido ou malformado não pode deixar rastro na trilha.
    [Fact]
    public async Task Pedido_com_flag_desligada_sem_antiforgery_nao_registra_nada()
    {
        using var host = await CriarAsync(anonimizacaoHabilitada: false);
        await SemearAsync(host.Factory);
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var r = await c.PostJsonSemXsrfAsync("/api/admin/dados/anonimizar",
            new { chapa = ChapaTitular, motivo = "pedido" });

        Assert.Equal(400, (int)r.StatusCode);
        Assert.Contains("antiforgery", await r.Content.ReadAsStringAsync());
        await AssertSemPedidoRegistradoAsync(host.Factory);
    }

    [Fact]
    public async Task Pedido_com_flag_desligada_com_token_invalido_nao_registra_nada()
    {
        using var host = await CriarAsync(anonimizacaoHabilitada: false);
        await SemearAsync(host.Factory);
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var r = await c.PostJsonComTokenAsync("/api/admin/dados/anonimizar",
            new { chapa = ChapaTitular, motivo = "pedido" }, "token-invalido");

        Assert.Equal(400, (int)r.StatusCode);
        Assert.Contains("antiforgery", await r.Content.ReadAsStringAsync());
        await AssertSemPedidoRegistradoAsync(host.Factory);
    }

    [Fact]
    public async Task Pedido_com_flag_desligada_e_entrada_invalida_nao_registra_nada()
    {
        using var host = await CriarAsync(anonimizacaoHabilitada: false);
        await SemearAsync(host.Factory);
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        // Nem sam nem chapa: entrada inválida, 400 antes do registro.
        var r = await c.PostJsonAsync("/api/admin/dados/anonimizar", new { motivo = "pedido" });

        Assert.Equal(400, (int)r.StatusCode);
        await AssertSemPedidoRegistradoAsync(host.Factory);
    }

    // Identificador vem do operador: `;` e quebras de linha quebrariam o formato chave=valor
    // da trilha, e um valor enorme inflaria a linha. Sai limpo e com tamanho limitado.
    [Fact]
    public async Task Pedido_sanitiza_identificadores_antes_de_gravar_na_trilha()
    {
        using var host = await CriarAsync(anonimizacaoHabilitada: false);
        await SemearAsync(host.Factory);
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var samHostil = "x;chapa=999\r\n" + new string('a', 100);
        var r = await c.PostJsonAsync("/api/admin/dados/anonimizar",
            new { sam = samHostil, motivo = "pedido" });
        Assert.Equal(503, (int)r.StatusCode);

        using var scope = host.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var pedido = Assert.Single(await db.AuditoriaAdmin
            .Where(a => a.Acao == "lgpd-eliminacao-pedido").ToListAsync());
        // "x;chapa=999\r\n" perde ';', CR e LF -> "xchapa=999" (10) + 'a' repetido até 64 caracteres.
        var esperado = "sam=xchapa=999" + new string('a', 54) + ";chapa=-;flag=off";
        Assert.Equal(esperado, pedido.Detalhe);
    }

    // ----- helpers ---------------------------------------------------------

    private static async Task AssertSemPedidoRegistradoAsync(WebApplicationFactory<Program> factory)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Empty(await db.AuditoriaAdmin.Where(a => a.Acao == "lgpd-eliminacao-pedido").ToListAsync());
    }

    private static async Task SemearAsync(WebApplicationFactory<Program> factory,
        bool comVinculo = true, bool segundaCompetencia = false, bool comHomonimo = false)
    {
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<HeStore>();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await store.SubstituirCompetenciaAsync(Competencia("Setembro/2026", 8, 9), "admin");
        if (segundaCompetencia)
            await store.SubstituirCompetenciaAsync(Competencia("Agosto/2026", 7, 8), "admin");

        await store.SubstituirFolhaAsync(new FolhaDados
        {
            Nome = "09/2026",
            Ano = 2026,
            Mes = 9,
            Lancamentos =
            {
                new FolhaLancamentoDados
                {
                    Chapa = ChapaTitular, Nome = NomeTitular, Funcao = "ENFERMEIRO",
                    Secao = "SETOR UM", Evento = "HE60", Horas = 2m, Valor = 500m,
                },
            },
        }, "admin");

        var ativa = await store.AtivaAsync();
        db.DivergenciaCompetencias.Add(new DivergenciaCompetencia
        {
            Nome = "Setembro/2026",
            PeriodoInicio = new DateOnly(2026, 8, 20),
            PeriodoFim = new DateOnly(2026, 9, 19),
            ImportadaEm = DateTime.UtcNow,
            UsuarioImportacao = "admin",
            CompetenciaId = ativa!.Id,
        });
        await db.SaveChangesAsync();
        var divComp = await db.DivergenciaCompetencias.FirstAsync();
        db.DivergenciaLancamentos.Add(new DivergenciaLancamento
        {
            DivergenciaCompetenciaId = divComp.Id,
            Chapa = ChapaTitular, Nome = NomeTitular, Funcao = "ENFERMEIRO",
            Secao = "SETOR UM", NormSecao = Texto.Norm("SETOR UM"),
            Data = new DateOnly(2026, 9, 17), Turno = "NOTURNO", Horario = "19:00|07:00",
            ExtraAcima2h = "09:39", BatidasIncluidas = 2,
        });

        // Segundo colaborador com o MESMO nome normalizado e matricula diferente: e isso que
        // torna a resolucao por nome ambigua.
        if (comHomonimo)
        {
            db.Lancamentos.Add(new Lancamento
            {
                CompetenciaId = ativa!.Id,
                SecaoId = (await db.Secoes.FirstAsync(x => x.CompetenciaId == ativa.Id)).Id,
                Chapa = ChapaHomonimo, Nome = NomeTitular, Funcao = "TECNICO",
                Data = new DateOnly(2026, 9, 2), Minutos = 30,
            });
            await db.SaveChangesAsync();
        }

        if (comVinculo)
            await store.VincularAsync(Sid, Sam, "Paulo da Silva", Texto.Norm(NomeTitular), "admin");

        db.EventosAcesso.Add(new EventoAcesso
        {
            Utc = DateTime.UtcNow, SamAccountName = Sam, DisplayName = "Paulo da Silva",
            Tipo = "login", Pagina = "/index.html", Recorte = "",
        });
        await db.SaveChangesAsync();
    }

    private static CompetenciaDados Competencia(string nome, int mesInicio, int mesFim) => new()
    {
        Nome = nome,
        PeriodoInicio = new DateOnly(2026, mesInicio, 20),
        PeriodoFim = new DateOnly(2026, mesFim, 19),
        Secoes = { new SecaoDados { Descricao = "SETOR UM", Supervisor = "ANA", Gerencia = "BIA", Diretoria = "CIDA" } },
        Lancamentos =
        {
            new LancamentoDados
            {
                Chapa = ChapaTitular, Nome = NomeTitular, Funcao = "ENFERMEIRO",
                Secao = "SETOR UM", Data = new DateOnly(2026, mesFim, 1), Minutos = 60,
            },
        },
    };

    private static async Task<Host> CriarAsync(Action<FakeLdapLogin>? configFake = null,
        IDictionary<string, string?>? cfg = null, bool anonimizacaoHabilitada = true)
    {
        var dir = Path.Combine(Path.GetTempPath(), "he-lgpd-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var cs = "Data Source=" + Path.Combine(dir, "lgpd.db") + ";Foreign Keys=True";

        var ldap = new FakeLdapLogin(true, ehAuditor: true);
        configFake?.Invoke(ldap);

        var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Production");
            // UseSetting funciona para chave AUSENTE do appsettings.json (o appsettings do
            // content root vence a config de teste no WebApplicationFactory). Security:* e
            // Lgpd:AnonimizacaoHabilitada nao estao no appsettings, entao passam.
            //
            // A flag nasce LIGADA aqui para os testes exercitarem a anonimizacao; o default
            // de producao e desligado e tem teste proprio.
            var efetiva = new Dictionary<string, string?>();
            if (anonimizacaoHabilitada)
                efetiva["Lgpd:AnonimizacaoHabilitada"] = "true";
            if (cfg is not null)
                foreach (var kv in cfg)
                    efetiva[kv.Key] = kv.Value;
            foreach (var kv in efetiva)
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
                svc.AddSingleton<IAdSearch>(new FakeAdSearch());
            });
        });

        return new Host(factory, dir);
    }

    private sealed class Host(WebApplicationFactory<Program> factory, string dir) : IDisposable
    {
        public WebApplicationFactory<Program> Factory { get; } = factory;

        public void Dispose()
        {
            Factory.Dispose();
            // Pools guardam handles de arquivo: sem limpar, o Directory.Delete falha no Windows.
            SqliteConnection.ClearAllPools();
            Directory.Delete(dir, recursive: true);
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

        public async Task<HttpResponseMessage> PostJsonSemXsrfAsync(string url, object corpo)
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(corpo) };
            Anexar(req);
            var r = await _http.SendAsync(req);
            Coletar(r);
            return r;
        }

        public async Task<HttpResponseMessage> PostJsonComTokenAsync(string url, object corpo, string token)
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(corpo) };
            Anexar(req);
            req.Headers.Add("X-XSRF-TOKEN", token);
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
