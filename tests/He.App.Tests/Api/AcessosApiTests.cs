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
using He.App.Tests.Fakes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

/// Acesso de titulares (BASE_GESTOR) e acessos manuais com validade — PRD 2026-11-10.
public class AcessosApiTests
{
    private const string Sehig = "SEHIG - SERVICO DE HIGIENIZACAO - CHS";
    private const string Sugov = "SUGOV - SUPERVISAO DE GOVERNANCA - CHS";
    private const string Outra = "SEOUV - SERVICO DE OUVIDORIA - CHS";
    private const string Encarregado = "ALEF CARVALHO";

    // ── Painel: escopo do titular ───────────────────────────────────────────────

    [Fact]
    public async Task Encarregado_titular_ve_so_a_propria_secao_no_painel_e_nas_divergencias()
    {
        using var host = await CriarAsync(auditor: false);
        await SeedCompetenciaAsync(host.Factory);
        await SeedDivergenciasAsync(host.Factory);
        await SeedBaseAsync(host.Factory);
        await SeedVinculoAsync(host.Factory, Texto.Norm(Encarregado));

        using var c = await LogarAsync(host);
        var me = Json(await (await c.GetAsync("/api/me")).Content.ReadAsStringAsync()).RootElement;
        Assert.Equal("gestor", me.GetProperty("papel").GetString());
        Assert.Equal("ENCARREGADO (A) DE HIGIENIZACAO — " + Sehig, me.GetProperty("area").GetString());

        var dados = await c.GetAsync("/api/dados");
        Assert.Equal(200, (int)dados.StatusCode);
        Assert.Equal(new[] { Sehig }, Secoes(await dados.Content.ReadAsStringAsync()));

        var div = await c.GetAsync("/api/divergencias");
        Assert.Equal(200, (int)div.StatusCode);
        var corpo = await div.Content.ReadAsStringAsync();
        Assert.Contains("JOAO SEHIG", corpo);
        Assert.DoesNotContain("PEDRO OUTRA", corpo);
    }

    [Fact]
    public async Task Supervisor_titular_ve_a_secao_e_as_subordinadas()
    {
        using var host = await CriarAsync(auditor: false);
        await SeedCompetenciaAsync(host.Factory);
        await SeedBaseAsync(host.Factory);
        await SeedVinculoAsync(host.Factory, Texto.Norm("ANGELICA CHRYSTINA CRUZ MATIAS"));

        using var c = await LogarAsync(host);
        var secoes = Secoes(await (await c.GetAsync("/api/dados")).Content.ReadAsStringAsync());
        Assert.Equal(new[] { Sehig, Sugov }, secoes.OrderBy(x => x));
    }

    [Fact]
    public async Task Titular_excluido_pelo_admin_perde_acesso()
    {
        using var host = await CriarAsync();
        await SeedCompetenciaAsync(host.Factory);
        await SeedBaseAsync(host.Factory);
        await SeedVinculoAsync(host.Factory, Texto.Norm(Encarregado));

        using (var adm = await LogarAsync(host))
        {
            var lista = Json(await (await adm.GetAsync("/api/admin/base-gestores")).Content.ReadAsStringAsync()).RootElement;
            var id = lista.GetProperty("titulares").EnumerateArray()
                .First(t => t.GetProperty("nome").GetString() == Encarregado).GetProperty("id").GetInt32();
            Assert.Equal(204, (int)(await adm.DeleteAsync("/api/admin/titulares/" + id)).StatusCode);
        }

        ViraGestor(host);
        using var c = await LogarAsync(host, "gestor");
        Assert.Equal(403, (int)(await c.GetAsync("/api/dados")).StatusCode);
        var me = Json(await (await c.GetAsync("/api/me")).Content.ReadAsStringAsync()).RootElement;
        Assert.Equal("semVinculo", me.GetProperty("papel").GetString());
    }

    [Fact]
    public async Task Exclusao_manual_persiste_apos_reimportar_base()
    {
        using var host = await CriarAsync();
        await SeedCompetenciaAsync(host.Factory);
        await SeedVinculoAsync(host.Factory, Texto.Norm(Encarregado));

        using var adm = await LogarAsync(host);
        Assert.Equal(200, (int)(await adm.UploadAsync("/api/admin/base-gestores/import", BaseXlsx(), confirmar: true)).StatusCode);
        var id = Json(await (await adm.GetAsync("/api/admin/base-gestores")).Content.ReadAsStringAsync()).RootElement
            .GetProperty("titulares").EnumerateArray()
            .First(t => t.GetProperty("nome").GetString() == Encarregado).GetProperty("id").GetInt32();
        Assert.Equal(204, (int)(await adm.DeleteAsync("/api/admin/titulares/" + id)).StatusCode);

        var previa = await adm.UploadAsync("/api/admin/base-gestores/import", BaseXlsx(), confirmar: false);
        Assert.Equal(200, (int)previa.StatusCode);
        Assert.Equal(1, Json(await previa.Content.ReadAsStringAsync()).RootElement
            .GetProperty("excluidosManualmenteMantidos").GetInt32());

        Assert.Equal(200, (int)(await adm.UploadAsync("/api/admin/base-gestores/import", BaseXlsx(), confirmar: true)).StatusCode);
        var lista = Json(await (await adm.GetAsync("/api/admin/base-gestores")).Content.ReadAsStringAsync()).RootElement;
        Assert.True(lista.GetProperty("titulares").EnumerateArray()
            .First(t => t.GetProperty("nome").GetString() == Encarregado).GetProperty("excluido").GetBoolean());

        ViraGestor(host);
        using var c = await LogarAsync(host, "gestor");
        Assert.Equal(403, (int)(await c.GetAsync("/api/dados")).StatusCode);
    }

    [Fact]
    public async Task Titular_desligado_e_excluido_a_mao_nao_conta_e_segue_excluido_na_reimportacao()
    {
        using var host = await CriarAsync();
        await SeedCompetenciaAsync(host.Factory);
        var desligado = new object[][] { new object[] { "000003", "DEMITIDO TESTE", "16.0.3.03.00.01.03", Sehig, "AUXILIAR", "Desligado" } };

        using var adm = await LogarAsync(host);
        Assert.Equal(200, (int)(await adm.UploadAsync("/api/admin/base-gestores/import", BaseXlsx(desligado), confirmar: true)).StatusCode);
        Assert.Equal(204, (int)(await adm.DeleteAsync("/api/admin/titulares/" + await IdTitularAsync(adm, "DEMITIDO TESTE"))).StatusCode);
        Assert.Equal(204, (int)(await adm.DeleteAsync("/api/admin/titulares/" + await IdTitularAsync(adm, Encarregado))).StatusCode);

        var previa = await adm.UploadAsync("/api/admin/base-gestores/import", BaseXlsx(desligado), confirmar: false);
        Assert.Equal(1, Json(await previa.Content.ReadAsStringAsync()).RootElement
            .GetProperty("excluidosManualmenteMantidos").GetInt32());

        Assert.Equal(200, (int)(await adm.UploadAsync("/api/admin/base-gestores/import", BaseXlsx(desligado), confirmar: true)).StatusCode);
        Assert.True(await ExcluidoAsync(adm, "DEMITIDO TESTE"));
        Assert.True(await ExcluidoAsync(adm, Encarregado));
    }

    [Fact]
    public async Task Reativar_titular_devolve_acesso_e_sobrevive_a_reimportacao()
    {
        using var host = await CriarAsync();
        await SeedCompetenciaAsync(host.Factory);
        await SeedVinculoAsync(host.Factory, Texto.Norm(Encarregado));

        using var adm = await LogarAsync(host);
        Assert.Equal(200, (int)(await adm.UploadAsync("/api/admin/base-gestores/import", BaseXlsx(), confirmar: true)).StatusCode);
        var id = await IdTitularAsync(adm, Encarregado);
        Assert.Equal(204, (int)(await adm.DeleteAsync("/api/admin/titulares/" + id)).StatusCode);

        Assert.Equal(204, (int)(await adm.PostJsonAsync("/api/admin/titulares/" + id + "/reativar", new { })).StatusCode);
        Assert.False(await ExcluidoAsync(adm, Encarregado));
        Assert.Equal(200, (int)(await adm.UploadAsync("/api/admin/base-gestores/import", BaseXlsx(), confirmar: true)).StatusCode);
        Assert.False(await ExcluidoAsync(adm, Encarregado));

        using (var scope = host.Factory.Services.CreateScope())
            Assert.Single(await scope.ServiceProvider.GetRequiredService<AppDbContext>().AuditoriaAdmin
                .Where(a => a.Acao == "reativar-titular").ToListAsync());

        ViraGestor(host);
        using var c = await LogarAsync(host, "gestor");
        Assert.Equal(new[] { Sehig }, Secoes(await (await c.GetAsync("/api/dados")).Content.ReadAsStringAsync()));
    }

    [Fact]
    public async Task Reativar_titular_desligado_pelo_rh_e_recusado()
    {
        using var host = await CriarAsync();
        await SeedCompetenciaAsync(host.Factory);
        var desligado = new object[][] { new object[] { "000003", "DEMITIDO TESTE", "16.0.3.03.00.01.03", Sehig, "AUXILIAR", "Desligado" } };

        using var adm = await LogarAsync(host);
        Assert.Equal(200, (int)(await adm.UploadAsync("/api/admin/base-gestores/import", BaseXlsx(desligado), confirmar: true)).StatusCode);
        var id = await IdTitularAsync(adm, "DEMITIDO TESTE");

        Assert.Equal(409, (int)(await adm.PostJsonAsync("/api/admin/titulares/" + id + "/reativar", new { })).StatusCode);
        Assert.True(await ExcluidoAsync(adm, "DEMITIDO TESTE"));
    }

    [Fact]
    public async Task Reativar_titular_exige_auditor()
    {
        using var host = await CriarAsync();
        await SeedCompetenciaAsync(host.Factory);
        await SeedBaseAsync(host.Factory);
        int id;
        using (var adm = await LogarAsync(host))
            id = await IdTitularAsync(adm, Encarregado);

        ViraGestor(host);
        using var c = await LogarAsync(host, "gestor");
        Assert.Equal(403, (int)(await c.PostJsonAsync("/api/admin/titulares/" + id + "/reativar", new { })).StatusCode);
    }

    [Fact]
    public async Task Exclusao_manual_de_titular_sem_chapa_persiste_apos_reimportar()
    {
        using var host = await CriarAsync();
        await SeedCompetenciaAsync(host.Factory);
        var semChapa = new object[][] { new object[] { "", "SEM CHAPA TESTE", "16.0.3.03.00.01.03", Sehig, "AUXILIAR", "Ativo" } };

        using var adm = await LogarAsync(host);
        Assert.Equal(200, (int)(await adm.UploadAsync("/api/admin/base-gestores/import", BaseXlsx(semChapa), confirmar: true)).StatusCode);
        Assert.False(await ExcluidoAsync(adm, "SEM CHAPA TESTE"));
        Assert.Equal(204, (int)(await adm.DeleteAsync("/api/admin/titulares/" + await IdTitularAsync(adm, "SEM CHAPA TESTE"))).StatusCode);

        var previa = await adm.UploadAsync("/api/admin/base-gestores/import", BaseXlsx(semChapa), confirmar: false);
        Assert.Equal(1, Json(await previa.Content.ReadAsStringAsync()).RootElement
            .GetProperty("excluidosManualmenteMantidos").GetInt32());

        Assert.Equal(200, (int)(await adm.UploadAsync("/api/admin/base-gestores/import", BaseXlsx(semChapa), confirmar: true)).StatusCode);
        Assert.True(await ExcluidoAsync(adm, "SEM CHAPA TESTE"));
    }

    // ── Acesso manual (substituto)─────────────────────────────────────────────

    [Fact]
    public async Task Substituto_ve_ate_a_data_de_fim_e_perde_no_dia_seguinte()
    {
        using var host = await CriarAsync();
        await SeedCompetenciaAsync(host.Factory);

        using (var adm = await LogarAsync(host))
        {
            var r = await adm.PostJsonAsync("/api/admin/acessos", new
            {
                nome = "Usuário Teste", sid = FakeLdapLogin.SidFixo, sam = "edu", displayName = "Usuário Teste",
                secoes = new[] { Outra }, incluiSubordinadas = false,
                motivo = "Substitui a supervisora nas férias", validoAte = "2026-11-20"
            });
            Assert.Equal(201, (int)r.StatusCode);
        }

        ViraGestor(host);
        host.Relogio.Agora = new DateTimeOffset(2026, 11, 21, 3, 59, 0, TimeSpan.Zero); // 23:59 de 20/11 em UTC−4
        using (var c = await LogarAsync(host, "gestor"))
        {
            Assert.Equal(new[] { Outra }, Secoes(await (await c.GetAsync("/api/dados")).Content.ReadAsStringAsync()));
            var me = Json(await (await c.GetAsync("/api/me")).Content.ReadAsStringAsync()).RootElement;
            Assert.Equal("Acesso temporário até 20/11/2026", me.GetProperty("area").GetString());
        }

        host.Relogio.Agora = new DateTimeOffset(2026, 11, 21, 4, 0, 0, TimeSpan.Zero);    // 00:00 de 21/11
        using (var c = await LogarAsync(host, "gestor"))
            Assert.Equal(403, (int)(await c.GetAsync("/api/dados")).StatusCode);
    }

    [Fact]
    public async Task Revogar_acesso_corta_na_hora()
    {
        using var host = await CriarAsync();
        await SeedCompetenciaAsync(host.Factory);
        int id;
        using (var adm = await LogarAsync(host))
        {
            var r = await adm.PostJsonAsync("/api/admin/acessos", new
            {
                nome = "Usuário Teste", sid = FakeLdapLogin.SidFixo, sam = "edu", displayName = "Usuário Teste",
                secoes = new[] { Outra }, incluiSubordinadas = false, motivo = "Cobertura"
            });
            id = Json(await r.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetInt32();
            var lista = Json(await (await adm.GetAsync("/api/admin/acessos")).Content.ReadAsStringAsync()).RootElement;
            Assert.True(lista.EnumerateArray().Single().GetProperty("vigente").GetBoolean());
            Assert.Equal(204, (int)(await adm.DeleteAsync("/api/admin/acessos/" + id)).StatusCode);
        }

        ViraGestor(host);
        using var c = await LogarAsync(host, "gestor");
        Assert.Equal(403, (int)(await c.GetAsync("/api/dados")).StatusCode);
    }

    [Theory]
    [InlineData("", "Cobertura", null)]                    // sem seção
    [InlineData("SECAO QUE NAO EXISTE", "Cobertura", null)] // seção desconhecida
    [InlineData(Outra, "", null)]                          // sem motivo
    [InlineData(Outra, "Cobertura", "2026-11-09")]         // fim no passado
    [InlineData(Outra, "Cobertura", "20/11/2026")]         // data mal formatada
    public async Task Acesso_manual_invalido_e_400(string secao, string motivo, string? validoAte)
    {
        using var host = await CriarAsync();
        await SeedCompetenciaAsync(host.Factory);
        using var adm = await LogarAsync(host);
        var r = await adm.PostJsonAsync("/api/admin/acessos", new
        {
            nome = "Fulano", secoes = secao.Length == 0 ? Array.Empty<string>() : new[] { secao },
            incluiSubordinadas = false, motivo, validoAte
        });
        Assert.Equal(400, (int)r.StatusCode);
    }

    [Fact]
    public async Task Rotas_de_acesso_exigem_auditor()
    {
        using var host = await CriarAsync(auditor: false);
        using var c = await LogarAsync(host);
        Assert.Equal(403, (int)(await c.GetAsync("/api/admin/acessos")).StatusCode);
        Assert.Equal(403, (int)(await c.GetAsync("/api/admin/base-gestores")).StatusCode);
        Assert.Equal(403, (int)(await c.PostJsonAsync("/api/admin/vinculos/sugestoes", new { nomes = new[] { "X" } })).StatusCode);
    }

    [Fact]
    public async Task Secoes_para_conceder_unem_competencia_e_base_sem_repetir()
    {
        using var host = await CriarAsync();
        await SeedCompetenciaAsync(host.Factory);
        await SeedBaseAsync(host.Factory);
        using var adm = await LogarAsync(host);
        var lista = Json(await (await adm.GetAsync("/api/admin/secoes")).Content.ReadAsStringAsync()).RootElement
            .EnumerateArray().ToList();
        Assert.Equal(3, lista.Count); // SEHIG (nas duas; com quebra de linha na base), SUGOV (nas duas), SEOUV (só competência)
        var sehig = lista.Single(x => x.GetProperty("descricao").GetString() == Sehig);
        Assert.Equal("16.0.3.03.00.01.03", sehig.GetProperty("codigo").GetString());
        Assert.True(sehig.GetProperty("naCompetencia").GetBoolean());
    }

    // ── Importação da base ─────────────────────────────────────────────────────

    [Fact]
    public async Task Importar_base_previa_nao_grava_e_confirmar_grava()
    {
        using var host = await CriarAsync();
        await SeedCompetenciaAsync(host.Factory);
        using var adm = await LogarAsync(host);

        var previa = await adm.UploadAsync("/api/admin/base-gestores/import", BaseXlsx(), confirmar: false);
        Assert.Equal(200, (int)previa.StatusCode);
        var p = Json(await previa.Content.ReadAsStringAsync()).RootElement;
        Assert.False(p.GetProperty("confirmado").GetBoolean());
        Assert.Equal(2, p.GetProperty("titulares").GetInt32());
        Assert.Contains(Outra, p.GetProperty("secoesCompetenciaSemBase").EnumerateArray().Select(x => x.GetString()));
        Assert.Equal(0, Json(await (await adm.GetAsync("/api/admin/base-gestores")).Content.ReadAsStringAsync())
            .RootElement.GetProperty("titulares").GetArrayLength());

        var ok = await adm.UploadAsync("/api/admin/base-gestores/import", BaseXlsx(), confirmar: true);
        Assert.Equal(200, (int)ok.StatusCode);
        Assert.True(Json(await ok.Content.ReadAsStringAsync()).RootElement.GetProperty("confirmado").GetBoolean());
        var b = Json(await (await adm.GetAsync("/api/admin/base-gestores")).Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(2, b.GetProperty("titulares").GetArrayLength());

        var pessoas = await (await adm.GetAsync("/api/admin/pessoas")).Content.ReadAsStringAsync();
        var alef = Json(pessoas).RootElement.GetProperty("pessoas").EnumerateArray()
            .Single(x => x.GetProperty("normNome").GetString() == Encarregado);
        Assert.Contains("titular", alef.GetProperty("origens").EnumerateArray().Select(o => o.GetString()));
        Assert.Equal(1, alef.GetProperty("numeroSecoes").GetInt32());
    }

    [Fact]
    public async Task Pessoas_conta_subordinadas_do_acesso_manual_como_o_escopo_real()
    {
        // Acesso manual com "incluir subordinadas" concede a seção e as abaixo dela no escopo
        // (EscopoService); a aba Gestores mostrava só a seção informada (caso Jorge → GERE, 11/11).
        using var host = await CriarAsync();
        await SeedBaseAsync(host.Factory);
        using (var scope = host.Factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<AcessoStore>().CriarAcessoAsync(new AcessoManual
            {
                Nome = "Coordenador Teste", NormNome = "COORDENADOR TESTE", Secoes = Sugov,
                IncluiSubordinadas = true, Motivo = "mesmo escopo da gerência"
            }, "admin");
        using var adm = await LogarAsync(host);

        var coord = Json(await (await adm.GetAsync("/api/admin/pessoas")).Content.ReadAsStringAsync()).RootElement
            .GetProperty("pessoas").EnumerateArray().Single(x => x.GetProperty("normNome").GetString() == "COORDENADOR TESTE");

        Assert.Equal(2, coord.GetProperty("numeroSecoes").GetInt32());   // SUGOV + SEHIG
    }

    [Fact]
    public async Task Pessoas_lista_titulares_da_base_mesmo_sem_competencia()
    {
        // Base do RH importada antes da 1ª planilha mensal: os titulares precisam aparecer na
        // aba Gestores para serem vinculados ao AD (antes: 404 semCompetencia e tela vazia).
        using var host = await CriarAsync();
        using var adm = await LogarAsync(host);
        Assert.Equal(200, (int)(await adm.UploadAsync("/api/admin/base-gestores/import", BaseXlsx(), confirmar: true)).StatusCode);

        var r = await adm.GetAsync("/api/admin/pessoas");
        Assert.Equal(200, (int)r.StatusCode);
        var root = Json(await r.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(JsonValueKind.Null, root.GetProperty("competenciaId").ValueKind);
        var alef = root.GetProperty("pessoas").EnumerateArray()
            .Single(x => x.GetProperty("normNome").GetString() == Encarregado);
        Assert.Equal(new[] { "titular" }, alef.GetProperty("origens").EnumerateArray().Select(o => o.GetString()).ToArray());
        Assert.Equal(1, alef.GetProperty("numeroSecoes").GetInt32());

        // Competência pedida explicitamente e inexistente continua 404.
        Assert.Equal(404, (int)(await adm.GetAsync("/api/admin/pessoas?competenciaId=999")).StatusCode);
    }

    [Fact]
    public async Task Importar_base_invalida_e_400_com_erros()
    {
        using var host = await CriarAsync();
        using var adm = await LogarAsync(host);
        var wb = new XLWorkbook();
        wb.AddWorksheet("QUALQUER").Cell(1, 1).Value = "x";
        var ms = new MemoryStream(); wb.SaveAs(ms);
        var r = await adm.UploadAsync("/api/admin/base-gestores/import", ms.ToArray(), confirmar: true);
        Assert.Equal(400, (int)r.StatusCode);
        var erros = Json(await r.Content.ReadAsStringAsync()).RootElement.GetProperty("erros").EnumerateArray()
            .Select(e => e.GetString()!).ToList();
        Assert.Contains(erros, e => e.Contains("BASE SEÇÃO"));
    }

    // ── Vínculo em lote ────────────────────────────────────────────────────────

    [Fact]
    public async Task Sugestao_e_vinculo_em_lote()
    {
        using var host = await CriarAsync(configAd: ad =>
        {
            ad.Usuarios.Add(new AdCandidato("S-1-5-21-alef", "alef.carvalho", "Alef Carvalho"));
            ad.Usuarios.Add(new AdCandidato("S-1-5-21-ang", "angelica.matias", "Angélica Matias"));
        });
        using var adm = await LogarAsync(host);

        var s = await adm.PostJsonAsync("/api/admin/vinculos/sugestoes",
            new { nomes = new[] { Encarregado, "ANGELICA CHRYSTINA CRUZ MATIAS", "NINGUEM AQUI" } });
        Assert.Equal(200, (int)s.StatusCode);
        var itens = Json(await s.Content.ReadAsStringAsync()).RootElement.GetProperty("sugestoes").EnumerateArray().ToList();
        Assert.Equal("exato", itens[0].GetProperty("status").GetString());
        Assert.Equal("S-1-5-21-alef", itens[0].GetProperty("sugerido").GetProperty("sid").GetString());
        Assert.Equal("parcial", itens[1].GetProperty("status").GetString());
        Assert.Equal("nenhum", itens[2].GetProperty("status").GetString());

        var lote = await adm.PostJsonAsync("/api/admin/vinculos/lote", new
        {
            itens = new[]
            {
                new { sid = "S-1-5-21-alef", sam = "alef.carvalho", displayName = "Alef Carvalho", normNome = Encarregado },
                new { sid = "S-1-5-21-alef", sam = "alef.carvalho", displayName = "Alef Carvalho", normNome = "OUTRA PESSOA" },
            }
        });
        Assert.Equal(200, (int)lote.StatusCode);
        var res = Json(await lote.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(1, res.GetProperty("vinculados").GetInt32());
        Assert.Equal("OUTRA PESSOA", res.GetProperty("falhas")[0].GetProperty("normNome").GetString());
    }

    [Fact]
    public async Task Sugestao_de_vinculo_marca_homonimo()
    {
        using var host = await CriarAsync(configAd: ad =>
            ad.Usuarios.Add(new AdCandidato("S-1-5-21-alef", "alef.carvalho", "Alef Carvalho")));
        var wb = new XLWorkbook();
        var b = wb.AddWorksheet("BASE SEÇÃO");
        b.Cell(1, 1).Value = "Seção"; b.Cell(1, 2).Value = "Descrição Seção"; b.Cell(1, 3).Value = "NÍVEL";
        b.Cell(2, 1).Value = "16.0.3.03.00.01.03"; b.Cell(2, 2).Value = Sehig; b.Cell(2, 3).Value = "SERVIÇO";
        var t = wb.AddWorksheet("TITULARES_CONFIANÇA");
        string[] h = { "Chapa", "Nome", "Seção", "Descrição Seção", "Função de Confiança", "Situação" };
        for (var i = 0; i < h.Length; i++) t.Cell(1, i + 1).Value = h[i];
        object[][] linhas =
        {
            new object[] { "000001", Encarregado, "16.0.3.03.00.01.03", Sehig, "ENCARREGADO (A) DE HIGIENIZACAO", "Ativo" },
            new object[] { "000003", Encarregado, "16.0.3.03.00.01.03", Sehig, "ENCARREGADO (A) DE HIGIENIZACAO", "Ativo" },
            new object[] { "000002", "ANGELICA CHRYSTINA CRUZ MATIAS", "16.0.3.03.00.01.03", Sehig, "SUPERVISOR (A)", "Ativo" },
        };
        for (var r = 0; r < linhas.Length; r++)
            for (var c = 0; c < linhas[r].Length; c++)
                t.Cell(r + 2, c + 1).Value = (string)linhas[r][c];
        var ms = new MemoryStream(); wb.SaveAs(ms);
        using (var scope = host.Factory.Services.CreateScope())
        {
            var res = BaseGestorImportador.Importar(new MemoryStream(ms.ToArray()));
            Assert.False(res.Abortar);
            await scope.ServiceProvider.GetRequiredService<AcessoStore>().SubstituirBaseAsync(res.Dados, "admin", "base.xlsx");
        }
        using var adm = await LogarAsync(host);

        var s = await adm.PostJsonAsync("/api/admin/vinculos/sugestoes",
            new { nomes = new[] { Encarregado, "ANGELICA CHRYSTINA CRUZ MATIAS" } });
        Assert.Equal(200, (int)s.StatusCode);
        var itens = Json(await s.Content.ReadAsStringAsync()).RootElement.GetProperty("sugestoes").EnumerateArray().ToList();
        Assert.True(itens[0].GetProperty("homonimo").GetBoolean());
        Assert.Equal("exato", itens[0].GetProperty("status").GetString());
        Assert.False(itens[1].GetProperty("homonimo").GetBoolean());
    }

    [Fact]
    public async Task Sugestao_com_ad_fora_e_503()
    {
        using var host = await CriarAsync(configAd: ad => ad.Falhar = true);
        using var adm = await LogarAsync(host);
        var s = await adm.PostJsonAsync("/api/admin/vinculos/sugestoes", new { nomes = new[] { Encarregado } });
        Assert.Equal(503, (int)s.StatusCode);
    }

    // ── Revisão adversarial: LGPD, regressão de evolução, integridade ─────────

    [Fact]
    public async Task Exportar_e_anonimizar_cobrem_titular_e_acesso_temporario()
    {
        using var host = await CriarAsync(config: new() { ["Lgpd:AnonimizacaoHabilitada"] = "true" });
        await SeedCompetenciaAsync(host.Factory);
        await SeedBaseAsync(host.Factory);
        await SeedVinculoAsync(host.Factory, Texto.Norm(Encarregado));
        using (var scope = host.Factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<AcessoStore>().CriarAcessoAsync(new AcessoManual
                { Nome = Encarregado, NormNome = Texto.Norm(Encarregado), Secoes = Outra, Motivo = "férias" }, "admin");

        using var adm = await LogarAsync(host);
        var exp = Json(await (await adm.GetAsync("/api/admin/dados/exportar?sam=edu")).Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(1, exp.GetProperty("funcoesConfianca").GetArrayLength());
        Assert.Equal(1, exp.GetProperty("acessosTemporarios").GetArrayLength());

        var r = await adm.PostJsonAsync("/api/admin/dados/anonimizar", new { sam = "edu", motivo = "pedido do titular" });
        Assert.Equal(200, (int)r.StatusCode);
        var anon = Json(await r.Content.ReadAsStringAsync()).RootElement.GetProperty("anonimizados");
        Assert.Equal(1, anon.GetProperty("titulares").GetInt32());
        Assert.Equal(1, anon.GetProperty("acessosTemporarios").GetInt32());

        using var s2 = host.Factory.Services.CreateScope();
        var db = s2.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await db.Titulares.AnyAsync(t => t.NormNome == Encarregado));
        Assert.False(await db.AcessosManuais.AnyAsync());
        Assert.True(await db.Titulares.AnyAsync()); // o outro titular fica
    }

    [Fact]
    public async Task Evolucao_gestor_do_mapa_nao_herda_linhas_de_outro_supervisor()
    {
        // Regressão: antes, gestor do mapa via só linhas da folha com o nome dele. O escopo por
        // seção (titular/temporário) não pode estender isso às seções do mapa mensal.
        using var host = await CriarAsync(auditor: false);
        await SeedCompetenciaAsync(host.Factory);
        await SeedFolhaAsync(host.Factory);
        await SeedVinculoAsync(host.Factory, "SUP GOV");
        using var c = await LogarAsync(host, "gestor");
        var r = await c.GetAsync("/api/admin/evolucao");
        Assert.Equal(200, (int)r.StatusCode);
        Assert.Equal(1, Json(await r.Content.ReadAsStringAsync()).RootElement.GetProperty("kpis").GetProperty("colaboradores").GetInt32());
    }

    [Fact]
    public async Task Evolucao_titular_ve_todas_as_linhas_da_secao()
    {
        using var host = await CriarAsync(auditor: false);
        await SeedCompetenciaAsync(host.Factory);
        await SeedFolhaAsync(host.Factory);
        await SeedBaseAsync(host.Factory);
        await SeedVinculoAsync(host.Factory, Texto.Norm(Encarregado));
        using var c = await LogarAsync(host, "gestor");
        var r = await c.GetAsync("/api/admin/evolucao");
        Assert.Equal(2, Json(await r.Content.ReadAsStringAsync()).RootElement.GetProperty("kpis").GetProperty("colaboradores").GetInt32());
    }

    [Fact]
    public async Task Sid_com_formato_invalido_e_recusado()
    {
        using var host = await CriarAsync();
        await SeedCompetenciaAsync(host.Factory);
        using var adm = await LogarAsync(host);
        var a = await adm.PostJsonAsync("/api/admin/acessos", new
            { nome = "X", sid = "nao-e-sid", sam = "x", displayName = "X", secoes = new[] { Outra }, motivo = "m" });
        Assert.Equal(400, (int)a.StatusCode);
        var l = await adm.PostJsonAsync("/api/admin/vinculos/lote", new
            { itens = new[] { new { sid = "nao-e-sid", sam = "x", displayName = "X", normNome = "X" } } });
        var res = Json(await l.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(0, res.GetProperty("vinculados").GetInt32());
        Assert.Equal(1, res.GetProperty("falhas").GetArrayLength());
    }

    [Fact]
    public async Task Relatorio_de_acesso_inclui_titular_e_temporario()
    {
        using var host = await CriarAsync();
        await SeedCompetenciaAsync(host.Factory);
        await SeedBaseAsync(host.Factory);
        using (var scope = host.Factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<AcessoStore>().CriarAcessoAsync(new AcessoManual
                { Nome = "Substituta Teste", NormNome = "SUBSTITUTA TESTE", Secoes = Outra, Motivo = "férias" }, "admin");
        using var adm = await LogarAsync(host);
        int compId;
        using (var scope = host.Factory.Services.CreateScope())
            compId = (await scope.ServiceProvider.GetRequiredService<HeStore>().AtivaAsync())!.Id;

        var linhas = Json(await (await adm.GetAsync("/api/admin/relatorio?competenciaId=" + compId)).Content.ReadAsStringAsync())
            .RootElement.GetProperty("linhas").EnumerateArray().ToList();
        var alef = linhas.Single(l => l.GetProperty("normNome").GetString() == Encarregado);
        Assert.Equal(1, alef.GetProperty("numeroSecoes").GetInt32());
        Assert.Equal(60, alef.GetProperty("extrasMinutosNaArea").GetInt32());   // JOAO no SEHIG
        Assert.Contains("Titular (RH)", alef.GetProperty("niveis").EnumerateArray().Select(x => x.GetString()));
        var sub = linhas.Single(l => l.GetProperty("normNome").GetString() == "SUBSTITUTA TESTE");
        Assert.Contains("Temporário", sub.GetProperty("niveis").EnumerateArray().Select(x => x.GetString()));
        Assert.Equal(45, sub.GetProperty("extrasMinutosNaArea").GetInt32());    // PEDRO no SEOUV
        // gestor só do mapa continua com as mesmas seções
        var supGov = linhas.Single(l => l.GetProperty("normNome").GetString() == "SUP GOV");
        Assert.Equal(2, supGov.GetProperty("numeroSecoes").GetInt32());
    }

    private static async Task SeedFolhaAsync(WebApplicationFactory<Program> f)
    {
        using var scope = f.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<HeStore>().SubstituirFolhaAsync(new FolhaDados
        {
            Nome = "03/2026", Ano = 2026, Mes = 3,
            Lancamentos =
            {
                new FolhaLancamentoDados { Chapa = "1", Nome = "JOAO", Secao = Sehig, Supervisor = "SUP GOV", Gerencia = "GER X", Diretoria = "DIR Y", Evento = "HE60", Horas = 2, Valor = 50 },
                new FolhaLancamentoDados { Chapa = "9", Nome = "LUIZ", Secao = Sehig, Supervisor = "SUPERVISOR ANTIGO", Gerencia = "GER ANTIGA", Diretoria = "DIR ANTIGA", Evento = "HE60", Horas = 3, Valor = 70 },
            }
        }, "admin");
    }

    // ── infraestrutura ─────────────────────────────────────────────────────────

    private static byte[] BaseXlsx(object[][]? extras = null)
    {
        var wb = new XLWorkbook();
        var b = wb.AddWorksheet("BASE SEÇÃO");
        b.Cell(1, 1).Value = "Seção"; b.Cell(1, 2).Value = "Descrição Seção"; b.Cell(1, 3).Value = "NÍVEL";
        b.Cell(2, 1).Value = "16.0.3.03.00.01.00"; b.Cell(2, 2).Value = Sugov; b.Cell(2, 3).Value = "SUPERVISÃO";
        b.Cell(3, 1).Value = "16.0.3.03.00.01.03"; b.Cell(3, 2).Value = Sehig + "\n"; b.Cell(3, 3).Value = "SERVIÇO";
        var t = wb.AddWorksheet("TITULARES_CONFIANÇA");
        string[] h = { "Chapa", "Nome", "Seção", "Descrição Seção", "Função de Confiança", "Situação" };
        for (var i = 0; i < h.Length; i++) t.Cell(1, i + 1).Value = h[i];
        object[][] linhas =
        [
            new object[] { "000001", Encarregado, "16.0.3.03.00.01.03", Sehig, "ENCARREGADO (A) DE HIGIENIZACAO", "Ativo" },
            new object[] { "000002", "ANGELICA CHRYSTINA CRUZ MATIAS", "16.0.3.03.00.01.00", Sugov, "SUPERVISOR (A) DE GOVERNANCA", "Férias" },
            .. extras ?? Array.Empty<object[]>(),
        ];
        for (var r = 0; r < linhas.Length; r++)
            for (var c = 0; c < linhas[r].Length; c++)
                t.Cell(r + 2, c + 1).Value = (string)linhas[r][c];
        var ms = new MemoryStream(); wb.SaveAs(ms); return ms.ToArray();
    }

    private static async Task SeedBaseAsync(WebApplicationFactory<Program> f)
    {
        using var scope = f.Services.CreateScope();
        var res = BaseGestorImportador.Importar(new MemoryStream(BaseXlsx()));
        Assert.False(res.Abortar);
        await scope.ServiceProvider.GetRequiredService<AcessoStore>().SubstituirBaseAsync(res.Dados, "admin", "base.xlsx");
    }

    private static async Task SeedCompetenciaAsync(WebApplicationFactory<Program> f)
    {
        using var scope = f.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<HeStore>().SubstituirCompetenciaAsync(new CompetenciaDados
        {
            Nome = "Setembro/2026",
            PeriodoInicio = new DateOnly(2026, 8, 20),
            PeriodoFim = new DateOnly(2026, 9, 19),
            Secoes =
            {
                new SecaoDados { Descricao = Sehig, Supervisor = "SUP GOV", Gerencia = "GER X", Diretoria = "DIR Y" },
                new SecaoDados { Descricao = Sugov, Supervisor = "SUP GOV", Gerencia = "GER X", Diretoria = "DIR Y" },
                new SecaoDados { Descricao = Outra, Supervisor = "SUP O", Gerencia = "GER O", Diretoria = "DIR O" },
            },
            Lancamentos =
            {
                new LancamentoDados { Chapa = "1", Nome = "JOAO", Funcao = "F", Secao = Sehig, Data = new DateOnly(2026, 8, 20), Minutos = 60 },
                new LancamentoDados { Chapa = "2", Nome = "ANA", Funcao = "F", Secao = Sugov, Data = new DateOnly(2026, 8, 20), Minutos = 30 },
                new LancamentoDados { Chapa = "3", Nome = "PEDRO", Funcao = "F", Secao = Outra, Data = new DateOnly(2026, 8, 20), Minutos = 45 },
            }
        }, "admin");
    }

    private static async Task SeedDivergenciasAsync(WebApplicationFactory<Program> f)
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
                new DivergenciaLancamentoDados { Chapa = "1", Nome = "JOAO SEHIG", Secao = Sehig, Data = new DateOnly(2026, 8, 20), ExtraAcima2h = "02:30" },
                new DivergenciaLancamentoDados { Chapa = "3", Nome = "PEDRO OUTRA", Secao = Outra, Data = new DateOnly(2026, 8, 20), ExtraAcima2h = "02:30" },
            }
        }, comp!.Id, "admin");
    }

    private static async Task SeedVinculoAsync(WebApplicationFactory<Program> f, string norm)
    {
        using var scope = f.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<HeStore>()
            .VincularAsync(FakeLdapLogin.SidFixo, "edu", "Usuário Teste", norm, "admin");
    }

    private static void ViraGestor(Host h) { h.Ldap.EhAuditor = false; h.Ldap.GruposAuditor = false; }

    // O papel de auditor fica 5 min em cache por login (AuditorAuthorizationHandler): o gestor
    // usa outro login (mesmo SID no fake), como na vida real.
    private static async Task<Cliente> LogarAsync(Host h, string usuario = "edu")
    {
        var c = new Cliente(h.Factory);
        var r = await c.PostJsonAsync("/api/login", new { usuario, senha = "x" });
        Assert.Equal(200, (int)r.StatusCode);
        return c;
    }

    private static async Task<int> IdTitularAsync(Cliente adm, string nome)
        => Json(await (await adm.GetAsync("/api/admin/base-gestores")).Content.ReadAsStringAsync()).RootElement
            .GetProperty("titulares").EnumerateArray()
            .First(t => t.GetProperty("nome").GetString() == nome).GetProperty("id").GetInt32();

    private static async Task<bool> ExcluidoAsync(Cliente adm, string nome)
        => Json(await (await adm.GetAsync("/api/admin/base-gestores")).Content.ReadAsStringAsync()).RootElement
            .GetProperty("titulares").EnumerateArray()
            .First(t => t.GetProperty("nome").GetString() == nome).GetProperty("excluido").GetBoolean();

    private static List<string> Secoes(string corpo)
        => Json(corpo).RootElement.GetProperty("scope").GetProperty("secoes").EnumerateArray().Select(x => x.GetString()!).ToList();

    private static JsonDocument Json(string body) => JsonDocument.Parse(body);

    private static Task<Host> CriarAsync(bool auditor = true, Action<FakeAdSearch>? configAd = null,
        Dictionary<string, string?>? config = null)
    {
        var dir = Path.Combine(Path.GetTempPath(), "he-acessos-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var cs = "Data Source=" + Path.Combine(dir, "acessos.db") + ";Foreign Keys=True";
        var ldap = new FakeLdapLogin(true, ehAuditor: auditor);
        var ad = new FakeAdSearch();
        configAd?.Invoke(ad);
        var relogio = new RelogioFixo { Agora = new DateTimeOffset(2026, 11, 10, 15, 0, 0, TimeSpan.Zero) };

        var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Production");
            foreach (var kv in config ?? new())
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
                svc.AddSingleton<TimeProvider>(relogio);
            });
        });
        return Task.FromResult(new Host(factory, ldap, relogio, dir));
    }

    private sealed class RelogioFixo : TimeProvider
    {
        public DateTimeOffset Agora { get; set; }
        public override DateTimeOffset GetUtcNow() => Agora;
    }

    private sealed class Host(WebApplicationFactory<Program> factory, FakeLdapLogin ldap, RelogioFixo relogio, string dir)
        : IDisposable
    {
        public WebApplicationFactory<Program> Factory { get; } = factory;
        public FakeLdapLogin Ldap { get; } = ldap;
        public RelogioFixo Relogio { get; } = relogio;

        public void Dispose()
        {
            Factory.Dispose();
            try { Directory.Delete(dir, recursive: true); } catch (IOException) { }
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

        public Task<HttpResponseMessage> GetAsync(string url) => EnviarAsync(new HttpRequestMessage(HttpMethod.Get, url), false);

        public Task<HttpResponseMessage> PostJsonAsync(string url, object corpo)
            => EnviarAsync(new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(corpo) }, true);

        public Task<HttpResponseMessage> DeleteAsync(string url) => EnviarAsync(new HttpRequestMessage(HttpMethod.Delete, url), true);

        public Task<HttpResponseMessage> UploadAsync(string url, byte[] arquivo, bool confirmar)
        {
            var form = new MultipartFormDataContent();
            form.Add(new StringContent(confirmar ? "true" : "false"), "confirmar");
            var file = new ByteArrayContent(arquivo);
            file.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
            form.Add(file, "arquivo", "BASE_GESTOR.xlsx");
            return EnviarAsync(new HttpRequestMessage(HttpMethod.Post, url) { Content = form }, true);
        }

        private async Task<HttpResponseMessage> EnviarAsync(HttpRequestMessage req, bool escrita)
        {
            using (req)
            {
                var ehLogin = req.RequestUri!.OriginalString == "/api/login"; // SendAsync torna a URI absoluta
                if (escrita && _xsrf is null)
                {
                    var t = await EnviarAsync(new HttpRequestMessage(HttpMethod.Get, "/api/antiforgery"), false);
                    _xsrf = JsonDocument.Parse(await t.Content.ReadAsStringAsync()).RootElement.GetProperty("requestToken").GetString();
                }
                if (_cookies.Count > 0)
                    req.Headers.Add("Cookie", string.Join("; ", _cookies.Select(k => k.Key + "=" + k.Value)));
                req.Headers.Add("Origin", Origin);
                if (escrita) req.Headers.Add("X-XSRF-TOKEN", _xsrf!);
                var r = await _http.SendAsync(req);
                if (r.Headers.TryGetValues("Set-Cookie", out var set))
                    foreach (var v in set)
                    {
                        var s = v.Split(';')[0];
                        var i = s.IndexOf('=');
                        if (i > 0) _cookies[s[..i].Trim()] = s[(i + 1)..].Trim();
                    }
                if (ehLogin && r.StatusCode == HttpStatusCode.OK) _xsrf = null;
                return r;
            }
        }
    }
}
