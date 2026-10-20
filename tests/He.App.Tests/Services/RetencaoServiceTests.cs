using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using He.App.Data;
using He.App.Domain;
using He.App.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace He.App.Tests.Services;

public class RetencaoServiceTests
{
    [Fact]
    public async Task Purga_o_que_passou_do_prazo_e_preserva_o_que_esta_dentro()
    {
        using var ctx = await NovoBancoAsync();
        var agora = DateTime.UtcNow;

        ctx.Db.EventosAcesso.AddRange(
            Evento(agora.AddDays(-400), "antigo1"),
            Evento(agora.AddDays(-366), "antigo2"),
            Evento(agora.AddDays(-10), "recente"));
        ctx.Db.AuditoriaAdmin.AddRange(
            Auditoria(agora.AddDays(-400), "antiga"),
            Auditoria(agora.AddDays(-1), "recente"));
        await ctx.Db.SaveChangesAsync();

        var svc = new RetencaoService(ctx.Db, NullLogger<RetencaoService>.Instance);
        var (eventos, auditoria) = await svc.PurgarAsync(365);

        Assert.Equal(2, eventos);
        Assert.Equal(1, auditoria);

        var sobrouEv = await ctx.Db.EventosAcesso.Select(e => e.Tipo).ToListAsync();
        Assert.Equal(new[] { "recente" }, sobrouEv);
        var sobrouAud = await ctx.Db.AuditoriaAdmin.Select(a => a.Acao).ToListAsync();
        Assert.Equal(new[] { "recente" }, sobrouAud);
    }

    // 0 ou negativo significaria "apagar tudo, inclusive hoje". Config errada não pode
    // virar perda total de trilha em silêncio.
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Prazo_invalido_lanca_em_vez_de_apagar_tudo(int dias)
    {
        using var ctx = await NovoBancoAsync();
        ctx.Db.EventosAcesso.Add(Evento(DateTime.UtcNow.AddYears(-5), "antigo"));
        await ctx.Db.SaveChangesAsync();

        var svc = new RetencaoService(ctx.Db, NullLogger<RetencaoService>.Instance);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => svc.PurgarAsync(dias));

        // Nada foi apagado.
        Assert.Equal(1, await ctx.Db.EventosAcesso.CountAsync());
    }

    // A trilha das operações LGPD é a prova de que o direito do titular foi atendido, e a
    // LGPD exige que o controlador consiga demonstrá-la. Purgá-la junto com o resto deixaria
    // a eliminação indefensável numa fiscalização — justamente a operação que mais precisa
    // de prova.
    [Fact]
    public async Task Purge_nao_apaga_a_trilha_das_operacoes_lgpd()
    {
        using var ctx = await NovoBancoAsync();
        var antigo = DateTime.UtcNow.AddDays(-400);

        ctx.Db.AuditoriaAdmin.AddRange(
            Auditoria(antigo, "lgpd-anonimizar"),
            Auditoria(antigo, "lgpd-export"),
            Auditoria(antigo, "import"),
            Auditoria(antigo, "backup"));
        await ctx.Db.SaveChangesAsync();

        var svc = new RetencaoService(ctx.Db, NullLogger<RetencaoService>.Instance);
        var (_, auditoria) = await svc.PurgarAsync(365);

        // Só as duas não-LGPD saem.
        Assert.Equal(2, auditoria);

        var sobrou = await ctx.Db.AuditoriaAdmin.Select(a => a.Acao).OrderBy(a => a).ToListAsync();
        Assert.Equal(new[] { "lgpd-anonimizar", "lgpd-export" }, sobrou);
    }

    [Fact]
    public async Task Base_vazia_devolve_zero_sem_erro()
    {
        using var ctx = await NovoBancoAsync();
        var svc = new RetencaoService(ctx.Db, NullLogger<RetencaoService>.Instance);
        var (eventos, auditoria) = await svc.PurgarAsync(365);
        Assert.Equal(0, eventos);
        Assert.Equal(0, auditoria);
    }

    // Antes das 03:00 o alvo é hoje; a partir das 03:00 é amanhã. Com intervalo fixo de
    // 24h o horário derivaria a cada restart do contêiner.
    [Fact]
    public void AteProximaHora_antes_do_alvo_aponta_para_hoje()
    {
        var agora = new DateTime(2026, 10, 20, 1, 30, 0, DateTimeKind.Utc);
        Assert.Equal(TimeSpan.FromMinutes(90), RetencaoService.AteProximaHora(agora, 3));
    }

    [Fact]
    public void AteProximaHora_depois_do_alvo_aponta_para_amanha()
    {
        var agora = new DateTime(2026, 10, 20, 4, 0, 0, DateTimeKind.Utc);
        Assert.Equal(TimeSpan.FromHours(23), RetencaoService.AteProximaHora(agora, 3));
    }

    [Fact]
    public void AteProximaHora_exatamente_no_alvo_aponta_para_amanha()
    {
        // No instante exato o ciclo anterior já rodou; esperar 0 faria o purge repetir
        // em loop apertado durante aquele segundo.
        var agora = new DateTime(2026, 10, 20, 3, 0, 0, DateTimeKind.Utc);
        Assert.Equal(TimeSpan.FromHours(24), RetencaoService.AteProximaHora(agora, 3));
    }

    [Fact]
    public void AteProximaHora_atravessa_virada_de_mes()
    {
        var agora = new DateTime(2026, 10, 31, 23, 0, 0, DateTimeKind.Utc);
        var d = RetencaoService.AteProximaHora(agora, 3);
        Assert.Equal(TimeSpan.FromHours(4), d);
        Assert.Equal(new DateTime(2026, 11, 1, 3, 0, 0, DateTimeKind.Utc), agora + d);
    }

    // ----- sal do pseudônimo (estabilidade entre reinícios) ----------------

    // Se o sal mudar, as linhas já anonimizadas deixam de agrupar com as novas e o
    // agregado por pessoa se fragmenta em silêncio. Persistir o sal é o que evita isso.
    [Fact]
    public void Sal_persistido_e_estavel_entre_instancias()
    {
        var dir = Path.Combine(Path.GetTempPath(), "he-sal-" + Guid.NewGuid().ToString("N"));
        try
        {
            var cfg = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { ["DataProtection:Path"] = dir }).Build();

            var primeiro = new SalLgpd(cfg, NullLogger<SalLgpd>.Instance).Valor;
            var segundo = new SalLgpd(cfg, NullLogger<SalLgpd>.Instance).Valor;

            Assert.Equal(primeiro, segundo);
            Assert.True(primeiro.Length >= 32, "sal curto demais para resistir a força bruta");
            Assert.True(File.Exists(Path.Combine(dir, "lgpd-sal.bin")));
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    // Regenerar o sal destruiria em silêncio o segredo que originou todos os pseudônimos já
    // gravados, fragmentando os agregados sem recuperação possível. Tem que falhar alto.
    [Fact]
    public void Sal_existente_corrompido_falha_em_vez_de_ser_sobrescrito()
    {
        var dir = Path.Combine(Path.GetTempPath(), "he-sal-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var caminho = Path.Combine(dir, "lgpd-sal.bin");
        File.WriteAllText(caminho, "curto");
        try
        {
            var cfg = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { ["DataProtection:Path"] = dir }).Build();

            var ex = Assert.Throws<InvalidOperationException>(
                () => _ = new SalLgpd(cfg, NullLogger<SalLgpd>.Instance).Valor);
            Assert.Contains("NÃO foi substituído", ex.Message);
            // O arquivo original continua lá para ser restaurado de backup.
            Assert.Equal("curto", File.ReadAllText(caminho));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void Sal_configurado_vence_o_arquivo()
    {
        var cfg = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Lgpd:HashSalt"] = "sal-explicito-do-operador-com-tamanho-ok",
                ["DataProtection:Path"] = Path.Combine(Path.GetTempPath(), "nao-deve-ser-usado"),
            }).Build();

        Assert.Equal("sal-explicito-do-operador-com-tamanho-ok",
            new SalLgpd(cfg, NullLogger<SalLgpd>.Instance).Valor);
    }

    // ----- helpers ---------------------------------------------------------

    private static EventoAcesso Evento(DateTime utc, string tipo) => new()
    {
        Utc = utc, SamAccountName = "alguem", DisplayName = "Alguem", Tipo = tipo,
        Pagina = "/", Recorte = "",
    };

    private static AuditoriaAdmin Auditoria(DateTime utc, string acao) => new()
    {
        Utc = utc, SamAccountName = "admin", Acao = acao, Detalhe = "",
    };

    private static async Task<Contexto> NovoBancoAsync()
    {
        var dir = Path.Combine(Path.GetTempPath(), "he-ret-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var ob = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite("Data Source=" + Path.Combine(dir, "ret.db") + ";Foreign Keys=True");
        var db = new AppDbContext(ob.Options);
        await db.Database.EnsureCreatedAsync();
        return new Contexto(db, dir);
    }

    private sealed class Contexto(AppDbContext db, string dir) : IDisposable
    {
        public AppDbContext Db { get; } = db;

        public void Dispose()
        {
            Db.Dispose();
            try { Directory.Delete(dir, recursive: true); } catch (IOException) { }
        }
    }
}
