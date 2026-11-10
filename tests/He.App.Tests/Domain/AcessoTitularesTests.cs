using System;
using System.Collections.Generic;
using System.Linq;
using ClosedXML.Excel;
using He.App.Domain;
using He.App.Identity;
using Xunit;

public class HierarquiaSecaoTests
{
    [Theory]
    [InlineData("16.0.1.02.02.01.00", "16.0.1.02.02.01")]
    [InlineData("16.0.1.02.02.01.01", "16.0.1.02.02.01.01")]
    [InlineData("16.0.1.02.02.00.00", "16.0.1.02.02")]
    [InlineData("16.0.0.00.00.00.00", "16.0.0")]
    [InlineData(" 16.0.4.00.00.00.00 ", "16.0.4")]
    public void Prefixo_remove_segmentos_finais_00(string codigo, string esperado)
        => Assert.Equal(esperado, HierarquiaSecao.Prefixo(codigo));

    private static readonly List<SecaoBase> Base = new()
    {
        new() { Codigo = "16.0.1.02.02.00.00", Descricao = "COMEAGT - COORD", NormDescricao = "COMEAGT - COORD" },
        new() { Codigo = "16.0.1.02.02.01.00", Descricao = "SUAT - SUPERVISAO", NormDescricao = "SUAT - SUPERVISAO" },
        new() { Codigo = "16.0.1.02.02.01.01", Descricao = "SEAGT - SERVICO", NormDescricao = "SEAGT - SERVICO" },
        new() { Codigo = "16.0.1.02.02.10.00", Descricao = "OUTRA SUP", NormDescricao = "OUTRA SUP" },
        new() { Codigo = "16.0.1.02.03.00.00", Descricao = "COMEDUC", NormDescricao = "COMEDUC" },
    };

    [Fact]
    public void Supervisao_ve_a_si_e_servico_abaixo()
        => Assert.Equal(new[] { "SEAGT - SERVICO", "SUAT - SUPERVISAO" },
            HierarquiaSecao.Descendentes(Base, "16.0.1.02.02.01.00").Select(s => s.NormDescricao).OrderBy(x => x));

    [Fact]
    public void Coordenacao_ve_todo_o_ramo_e_nao_ve_ramo_vizinho()
    {
        var r = HierarquiaSecao.Descendentes(Base, "16.0.1.02.02.00.00").Select(s => s.NormDescricao).ToList();
        Assert.Equal(4, r.Count);
        Assert.DoesNotContain("COMEDUC", r);
    }

    [Fact]
    public void Prefixo_nao_casa_segmento_parcial()
    {
        // "16.0.1.02.02.1" não pode casar "16.0.1.02.02.10.00" — o casamento é por segmento inteiro.
        var b = new List<SecaoBase>
        {
            new() { Codigo = "16.0.1.02.02.01.00", NormDescricao = "A" },
            new() { Codigo = "16.0.1.02.02.010.00", NormDescricao = "B" },
        };
        Assert.Equal(new[] { "A" }, HierarquiaSecao.Descendentes(b, "16.0.1.02.02.01.00").Select(s => s.NormDescricao));
    }

    [Fact]
    public void Servico_folha_ve_so_a_si()
        => Assert.Equal(new[] { "SEAGT - SERVICO" },
            HierarquiaSecao.Descendentes(Base, "16.0.1.02.02.01.01").Select(s => s.NormDescricao));

    [Fact]
    public void Codigo_desconhecido_nao_ve_nada()
        => Assert.Empty(HierarquiaSecao.Descendentes(Base, "99.9.9.99.99.99.99"));
}

public class EscopoCalculoTests
{
    private static readonly DateOnly Hoje = new(2026, 11, 10);

    private static List<SecaoDados> Competencia() => new()
    {
        new() { Descricao = "SEHIG - SERVICO DE HIGIENIZACAO - CHS", Supervisor = "SUP GOV", Gerencia = "GER X", Diretoria = "DIR Y" },
        new() { Descricao = "SUAT - SUPERVISAO", Supervisor = "PAULO", Gerencia = "DIEMENSON", Diretoria = "QUEZIA" },
        new() { Descricao = "SEAGT - SERVICO", Supervisor = "ELCY", Gerencia = "PAULO", Diretoria = "QUEZIA" },
        new() { Descricao = "OUTRA", Supervisor = "Z", Gerencia = "Z", Diretoria = "Z" },
    };

    private static FontesEscopo Fontes(List<Titular>? t = null, List<AcessoManual>? a = null) => new(
        new List<SecaoBase>
        {
            new() { Codigo = "16.0.3.03.00.01.03", Descricao = "SEHIG - SERVICO DE HIGIENIZACAO - CHS\n", NormDescricao = Texto.Norm("SEHIG - SERVICO DE HIGIENIZACAO - CHS") },
            new() { Codigo = "16.0.1.02.02.01.00", Descricao = "SUAT - SUPERVISAO", NormDescricao = "SUAT - SUPERVISAO" },
            new() { Codigo = "16.0.1.02.02.01.01", Descricao = "SEAGT - SERVICO", NormDescricao = "SEAGT - SERVICO" },
        },
        t ?? new List<Titular>(),
        a ?? new List<AcessoManual>());

    [Fact]
    public void Encarregado_titular_ve_so_a_propria_secao()
    {
        var f = Fontes(new() { new() { Nome = "ALEF CARVALHO", NormNome = "ALEF CARVALHO", CodigoSecao = "16.0.3.03.00.01.03",
            Funcao = "ENCARREGADO (A) DE HIGIENIZACAO", DescricaoSecao = "SEHIG - SERVICO DE HIGIENIZACAO - CHS" } });
        var e = EscopoService.Calcular(Competencia(), "ALEF CARVALHO", f, Hoje);
        Assert.True(e.Contem("SEHIG - SERVICO DE HIGIENIZACAO - CHS"));
        Assert.False(e.Contem("SUAT - SUPERVISAO"));
        Assert.Equal("ENCARREGADO (A) DE HIGIENIZACAO — SEHIG - SERVICO DE HIGIENIZACAO - CHS", e.Rotulo);
    }

    [Fact]
    public void Contem_ignora_quebra_de_linha_e_espacos_extras()
    {
        var f = Fontes(new() { new() { NormNome = "ALEF", CodigoSecao = "16.0.3.03.00.01.03" } });
        var e = EscopoService.Calcular(Competencia(), "ALEF", f, Hoje);
        Assert.True(e.Contem("SEHIG -  SERVICO DE HIGIENIZACAO - CHS\n"));
    }

    [Fact]
    public void Titular_excluido_nao_ve_nada()
    {
        var f = Fontes(new() { new() { NormNome = "ALEF", CodigoSecao = "16.0.3.03.00.01.03", Excluido = true } });
        Assert.False(EscopoService.Calcular(Competencia(), "ALEF", f, Hoje).TemAcesso);
    }

    [Fact]
    public void Mapa_e_titular_se_somam_sem_perder_secao()
    {
        // PAULO é Supervisor do SUAT e Gerência do SEAGT no mapa; como titular da SUAT, a união é a mesma.
        var f = Fontes(new() { new() { NormNome = "PAULO", CodigoSecao = "16.0.1.02.02.01.00" } });
        var e = EscopoService.Calcular(Competencia(), "PAULO", f, Hoje);
        Assert.True(e.Contem("SUAT - SUPERVISAO"));
        Assert.True(e.Contem("SEAGT - SERVICO"));
        Assert.False(e.Contem("OUTRA"));
        Assert.Equal("Gerência — PAULO", e.Rotulo); // rótulo do mapa tem prioridade (comportamento atual)
    }

    [Fact]
    public void Gestor_so_do_mapa_continua_igual()
    {
        var e = EscopoService.Calcular(Competencia(), "Z", Fontes(), Hoje);
        Assert.True(e.Contem("OUTRA"));
        Assert.False(e.Contem("SUAT - SUPERVISAO"));
    }

    [Theory]
    [InlineData(2026, 11, 10, true)]   // vale até o fim do dia de hoje
    [InlineData(2026, 11, 9, false)]   // terminou ontem
    [InlineData(2026, 12, 31, true)]
    public void Acesso_manual_respeita_data_de_fim_inclusiva(int a, int m, int d, bool ve)
    {
        var f = Fontes(a: new() { new() { NormNome = "SUBSTITUTA", Secoes = "OUTRA", ValidoAte = new DateOnly(a, m, d) } });
        Assert.Equal(ve, EscopoService.Calcular(Competencia(), "SUBSTITUTA", f, Hoje).Contem("OUTRA"));
    }

    [Fact]
    public void Acesso_manual_sem_data_vale_ate_excluir_e_inclui_subordinadas()
    {
        var f = Fontes(a: new() { new() { NormNome = "SUBST", Secoes = "SUAT - SUPERVISAO", IncluiSubordinadas = true } });
        var e = EscopoService.Calcular(Competencia(), "SUBST", f, Hoje);
        Assert.True(e.Contem("SUAT - SUPERVISAO"));
        Assert.True(e.Contem("SEAGT - SERVICO"));
        Assert.StartsWith("Acesso temporário", e.Rotulo);
    }

    [Fact]
    public void Acesso_manual_sem_subordinadas_nao_desce()
    {
        var f = Fontes(a: new() { new() { NormNome = "SUBST", Secoes = "SUAT - SUPERVISAO" } });
        var e = EscopoService.Calcular(Competencia(), "SUBST", f, Hoje);
        Assert.False(e.Contem("SEAGT - SERVICO"));
    }

    [Fact]
    public void Acesso_de_outra_pessoa_nao_vaza()
    {
        var f = Fontes(new() { new() { NormNome = "ALEF", CodigoSecao = "16.0.3.03.00.01.03" } },
            new() { new() { NormNome = "OUTRO", Secoes = "OUTRA" } });
        Assert.False(EscopoService.Calcular(Competencia(), "NINGUEM", f, Hoje).TemAcesso);
    }
}

public class FusoHospitalTests
{
    [Fact]
    public void Hoje_usa_utc_menos_4()
    {
        // 03:30 UTC de 11/11 ainda é 23:30 de 10/11 em UTC−4.
        Assert.Equal(new DateOnly(2026, 11, 10),
            FusoHospital.Hoje(new DateTimeOffset(2026, 11, 11, 3, 30, 0, TimeSpan.Zero), "America/Manaus"));
        Assert.Equal(new DateOnly(2026, 11, 11),
            FusoHospital.Hoje(new DateTimeOffset(2026, 11, 11, 4, 0, 0, TimeSpan.Zero), "America/Manaus"));
    }

    [Fact]
    public void Fuso_invalido_cai_em_utc_menos_4()
        => Assert.Equal(new DateOnly(2026, 11, 10),
            FusoHospital.Hoje(new DateTimeOffset(2026, 11, 11, 3, 30, 0, TimeSpan.Zero), "Nao/Existe"));
}

public class BaseGestorImportadorTests
{
    private static System.IO.MemoryStream Planilha(Action<XLWorkbook>? extra = null, bool semTitulares = false,
        string codigoTitular = "16.0.3.03.00.01.03", string situacao = "Ativo")
    {
        var wb = new XLWorkbook();
        var g = wb.AddWorksheet("BASE_GESTOR");
        g.Cell(1, 1).Value = "IGNORADA";
        var b = wb.AddWorksheet("BASE SEÇÃO");
        b.Cell(1, 1).Value = "Seção"; b.Cell(1, 2).Value = "Descrição Seção"; b.Cell(1, 3).Value = "NÍVEL";
        b.Cell(2, 1).Value = "16.0.3.03.00.01.03"; b.Cell(2, 2).Value = "SEHIG - SERVICO DE HIGIENIZACAO - CHS\n"; b.Cell(2, 3).Value = "SERVIÇO";
        b.Cell(3, 1).Value = "16.0.3.03.00.01.00"; b.Cell(3, 2).Value = "SUGOV - SUPERVISAO DE GOVERNANCA - CHS"; b.Cell(3, 3).Value = "SUPERVISÃO";
        if (!semTitulares)
        {
            var t = wb.AddWorksheet("TITULARES_CONFIANÇA");
            string[] h = { "Chapa", "Nome", "Seção", "Descrição Seção", "Função de Confiança", "Situação" };
            for (var i = 0; i < h.Length; i++) t.Cell(1, i + 1).Value = h[i];
            t.Cell(2, 1).Value = "032597"; t.Cell(2, 2).Value = "ALEF CARVALHO"; t.Cell(2, 3).Value = codigoTitular;
            t.Cell(2, 4).Value = "SEHIG - SERVICO DE HIGIENIZACAO - CHS"; t.Cell(2, 5).Value = "ENCARREGADO (A) DE HIGIENIZACAO"; t.Cell(2, 6).Value = situacao;
            t.Cell(3, 1).Value = "000002"; t.Cell(3, 2).Value = "ANGELICA CHRYSTINA CRUZ MATIAS"; t.Cell(3, 3).Value = "16.0.3.03.00.01.00";
            t.Cell(3, 4).Value = "SUGOV - SUPERVISAO DE GOVERNANCA - CHS"; t.Cell(3, 5).Value = "SUPERVISOR (A) DE GOVERNANCA"; t.Cell(3, 6).Value = "Férias";
        }
        extra?.Invoke(wb);
        var ms = new System.IO.MemoryStream(); wb.SaveAs(ms); ms.Position = 0; return ms;
    }

    [Fact]
    public void Importa_secoes_e_titulares()
    {
        var r = BaseGestorImportador.Importar(Planilha());
        Assert.False(r.Abortar);
        Assert.Equal(2, r.Dados.Secoes.Count);
        Assert.Equal("SEHIG - SERVICO DE HIGIENIZACAO - CHS", r.Dados.Secoes[0].Descricao);   // trim do \n
        Assert.Equal(2, r.Dados.Titulares.Count);
        var alef = r.Dados.Titulares[0];
        Assert.Equal("032597", alef.Chapa);
        Assert.Equal("ALEF CARVALHO", alef.NormNome);
        Assert.Equal("16.0.3.03.00.01.03", alef.CodigoSecao);
        Assert.False(alef.Excluido);
        Assert.False(r.Dados.Titulares[1].Excluido); // férias mantém acesso (D6)
    }

    [Fact]
    public void Aba_titulares_ausente_aborta()
    {
        var r = BaseGestorImportador.Importar(Planilha(semTitulares: true));
        Assert.True(r.Abortar);
        Assert.Contains(r.Erros, e => e.Contains("TITULARES", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Codigo_de_titular_fora_da_base_aborta()
    {
        var r = BaseGestorImportador.Importar(Planilha(codigoTitular: "16.9.9.99.99.99.99"));
        Assert.True(r.Abortar);
        Assert.Contains(r.Erros, e => e.Contains("16.9.9.99.99.99.99"));
    }

    [Fact]
    public void Desligado_entra_excluido_com_aviso()
    {
        var r = BaseGestorImportador.Importar(Planilha(situacao: "Demitido"));
        Assert.False(r.Abortar);
        Assert.True(r.Dados.Titulares[0].Excluido);
        Assert.Contains(r.Avisos, a => a.Contains("ALEF CARVALHO"));
    }

    [Fact]
    public void Situacao_desconhecida_gera_aviso_mas_mantem_acesso()
    {
        var r = BaseGestorImportador.Importar(Planilha(situacao: "Afast. Doença"));
        Assert.False(r.Dados.Titulares[0].Excluido);
        Assert.Equal("Afastado", r.Dados.Titulares[0].Situacao);
        Assert.Contains(r.Avisos, a => a.Contains("ALEF CARVALHO") && a.Contains("Afastado") && !a.Contains("Doença"));
    }

    [Fact]
    public void Licenca_maternidade_vira_Afastado_e_nao_aparece_em_aviso()
    {
        var r = BaseGestorImportador.Importar(Planilha(situacao: "Licença Mater."));
        Assert.Equal("Afastado", r.Dados.Titulares[0].Situacao);
        Assert.False(r.Dados.Titulares[0].Excluido);
        Assert.DoesNotContain(r.Avisos, a => a.Contains("Mater"));
    }

    [Fact]
    public void Ferias_vira_Afastado()
    {
        var r = BaseGestorImportador.Importar(Planilha(situacao: "Férias"));
        Assert.Equal("Afastado", r.Dados.Titulares[0].Situacao);
        Assert.False(r.Dados.Titulares[0].Excluido);
    }

    [Fact]
    public void Ativo_continua_Ativo()
    {
        var r = BaseGestorImportador.Importar(Planilha(situacao: "Ativo"));
        Assert.Equal("Ativo", r.Dados.Titulares[0].Situacao);
    }

    [Fact]
    public void Ativo_com_complemento_vira_Ativo()
    {
        var r = BaseGestorImportador.Importar(Planilha(situacao: "Ativo (interino)"));
        Assert.Equal("Ativo", r.Dados.Titulares[0].Situacao);
        Assert.False(r.Dados.Titulares[0].Excluido);
    }

    [Fact]
    public void Vazio_fica_vazio()
    {
        var r = BaseGestorImportador.Importar(Planilha(situacao: ""));
        Assert.Equal("", r.Dados.Titulares[0].Situacao);
        Assert.False(r.Dados.Titulares[0].Excluido);
    }

    [Fact]
    public void Demitido_vira_Desligado_sem_acesso()
    {
        var r = BaseGestorImportador.Importar(Planilha(situacao: "Demitido"));
        Assert.Equal("Desligado", r.Dados.Titulares[0].Situacao);
        Assert.True(r.Dados.Titulares[0].Excluido);
    }

    [Fact]
    public void Demissao_vira_Desligado_sem_acesso()
    {
        var r = BaseGestorImportador.Importar(Planilha(situacao: "Demissão"));
        Assert.Equal("Desligado", r.Dados.Titulares[0].Situacao);
        Assert.True(r.Dados.Titulares[0].Excluido);
    }
}

public class SugestaoVinculoTests
{
    private static readonly List<AdCandidato> Ad = new()
    {
        new("S-1", "eduardo.carvalho", "Eduardo Gonçalves de Carvalho"),
        new("S-2", "alef.carvalho", "Alef Carvalho"),
        new("S-3", "alef.souza", "Alef Souza Carvalho"),
        new("S-4", "maria.silva", "Maria Silva"),
        new("S-5", "maria.silva2", "Maria da Silva"),
    };

    [Fact]
    public void Nome_identico_sem_acento_e_exato()
    {
        var s = SugestaoVinculo.Classificar("EDUARDO GONCALVES DE CARVALHO", Ad);
        Assert.Equal("exato", s.Status);
        Assert.Equal("S-1", s.Sugerido!.Sid);
    }

    [Fact]
    public void Exato_vence_parciais()
    {
        var s = SugestaoVinculo.Classificar("ALEF CARVALHO", Ad);
        Assert.Equal("exato", s.Status);
        Assert.Equal("S-2", s.Sugerido!.Sid);
        Assert.Contains(s.Candidatos, c => c.Sid == "S-3");
    }

    [Fact]
    public void Primeiro_e_ultimo_nome_sem_exato_vira_multiplo_ou_parcial()
    {
        var s = SugestaoVinculo.Classificar("MARIA APARECIDA SILVA", Ad);
        Assert.Equal("multiplo", s.Status);
        Assert.Null(s.Sugerido);
        Assert.Equal(2, s.Candidatos.Count);
    }

    [Fact]
    public void Parcial_unico_nao_e_pre_selecionado()
    {
        var s = SugestaoVinculo.Classificar("EDUARDO CARVALHO", Ad);
        Assert.Equal("parcial", s.Status);
        Assert.Null(s.Sugerido);
        Assert.Single(s.Candidatos);
    }

    [Fact]
    public void Sem_candidato_e_nenhum()
        => Assert.Equal("nenhum", SugestaoVinculo.Classificar("FULANO INEXISTENTE", Ad).Status);
}
