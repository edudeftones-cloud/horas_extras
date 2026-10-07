using System;
using System.Linq;
using System.Threading.Tasks;
using He.App.Data;
using He.App.Domain;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

public class HeStoreTests : IAsyncLifetime
{
    private SqliteConnection _conn = null!;
    private AppDbContext _db = null!;
    private HeStore _s = null!;

    public async Task InitializeAsync()
    {
        _conn = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
        await _conn.OpenAsync();
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).Options;
        _db = new AppDbContext(opts);
        await _db.Database.EnsureCreatedAsync();
        _s = new HeStore(_db);
    }
    public async Task DisposeAsync() { await _db.DisposeAsync(); await _conn.DisposeAsync(); }

    [Fact]
    public async Task Ativa_e_unica_e_refresh_preserva_id()
    {
        var d1 = new CompetenciaDados { Nome="Set/2026", PeriodoInicio=new DateOnly(2026,8,20), PeriodoFim=new DateOnly(2026,9,19),
            Secoes = { new SecaoDados{ Descricao="S1", Supervisor="A", Gerencia="B", Diretoria="C" } },
            Lancamentos = { new LancamentoDados{ Chapa="021975", Nome="N1", Funcao="F", Secao="S1", Data=new DateOnly(2026,8,20), Minutos=30 } } };
        await _s.SubstituirCompetenciaAsync(d1, "u1");
        var id1 = (await _s.AtivaAsync())!.Id;

        var d2 = new CompetenciaDados { Nome="Set/2026", PeriodoInicio=new DateOnly(2026,8,20), PeriodoFim=new DateOnly(2026,9,19),
            Secoes = { new SecaoDados{ Descricao="S1", Supervisor="A", Gerencia="B", Diretoria="C" } },
            Lancamentos = { new LancamentoDados{ Chapa="033310", Nome="N2", Funcao="F", Secao="S1", Data=new DateOnly(2026,8,21), Minutos=60 } } };
        await _s.SubstituirCompetenciaAsync(d2, "u2");   // mesmo Nome+Inicio → refresh preserva Id

        var ativa = (await _s.AtivaAsync())!;
        Assert.Equal(id1, ativa.Id);                       // Id preservado (auditoria intacta)
        Assert.Single(await _s.LancamentosDa(ativa.Id).ToListAsync());
    }

    [Fact]
    public async Task Vinculo_por_sid_e_relink_por_norm()
    {
        await _s.VincularAsync("S-1-5-x", "eduardo", "Eduardo G", "EDUARDO G", "admin");
        Assert.NotNull(await _s.PorSidAsync("S-1-5-x"));
        Assert.NotNull(await _s.PorNormNomeAsync("EDUARDO G"));
        await _s.DesvincularAsync("S-1-5-x", "admin");
        Assert.Null(await _s.PorSidAsync("S-1-5-x"));
    }

    [Fact]
    public async Task Substituir_desativa_anterior_e_mantem_unica_ativa()
    {
        await _s.SubstituirCompetenciaAsync(Nova("Set/2026", new DateOnly(2026, 8, 20), new DateOnly(2026, 9, 19), "021975"), "u1");
        var idA = (await _s.AtivaAsync())!.Id;

        await _s.SubstituirCompetenciaAsync(Nova("Out/2026", new DateOnly(2026, 9, 20), new DateOnly(2026, 10, 19), "033310"), "u2");

        var ativa = (await _s.AtivaAsync())!;
        Assert.NotEqual(idA, ativa.Id);
        Assert.False((await _s.PorIdAsync(idA))!.Ativa);
        Assert.True(ativa.Ativa);
        Assert.Equal(1, await _db.Competencias.CountAsync(c => c.Ativa));
    }

    [Fact]
    public async Task Fk_restrict_impede_excluir_competencia_com_eventos()
    {
        await _s.SubstituirCompetenciaAsync(Nova("Out/2026", new DateOnly(2026, 9, 20), new DateOnly(2026, 10, 19), "033310"), "u1");
        var id = (await _s.AtivaAsync())!.Id;
        await _s.GravarEventoAsync(new EventoAcesso { Utc = DateTime.UtcNow, SamAccountName = "edu", DisplayName = "Edu", Tipo = "open", CompetenciaId = id });

        // dependent untracked: EF não anula a FK (comportamento ClientSetNull de relacionamento
        // opcional com Restrict) — o DELETE vai ao banco e esbarra no RESTRICT real.
        _db.ChangeTracker.Clear();
        var alvo = await _db.Competencias.AsNoTracking().SingleAsync(c => c.Id == id);
        _db.Competencias.Remove(alvo);
        await Assert.ThrowsAsync<DbUpdateException>(() => _db.SaveChangesAsync());

        Assert.NotNull(await _db.Competencias.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id));
        Assert.Equal(1, await _db.EventosAcesso.AsNoTracking().CountAsync(e => e.CompetenciaId == id));
    }

    [Fact]
    public async Task Refresh_reativa_antiga_com_outra_ativa_sem_excecao()
    {
        await _s.SubstituirCompetenciaAsync(Nova("Set/2026", new DateOnly(2026, 8, 20), new DateOnly(2026, 9, 19), "021975"), "u1");
        var idA = (await _s.AtivaAsync())!.Id;

        await _s.SubstituirCompetenciaAsync(Nova("Out/2026", new DateOnly(2026, 9, 20), new DateOnly(2026, 10, 19), "033310"), "u2");
        var idB = (await _s.AtivaAsync())!.Id;
        Assert.False((await _s.PorIdAsync(idA))!.Ativa);

        await _s.SubstituirCompetenciaAsync(Nova("Set/2026", new DateOnly(2026, 8, 20), new DateOnly(2026, 9, 19), "044455"), "u3");

        var ativa = (await _s.AtivaAsync())!;
        Assert.Equal(idA, ativa.Id);
        Assert.True(ativa.Ativa);
        Assert.False((await _s.PorIdAsync(idB))!.Ativa);
        Assert.Equal(1, await _db.Competencias.CountAsync(c => c.Ativa));
    }

    [Fact]
    public async Task EventosLoginDesde_conta_so_tentativas_sem_sucesso()
    {
        var corte = DateTime.UtcNow.AddMinutes(-10);
        await _s.GravarEventoAsync(new EventoAcesso { Utc = corte.AddMinutes(1), SamAccountName = "edu", DisplayName = "Edu", Tipo = "tentativa", Pagina = "login" });
        // Login bem-sucedido NÃO é tentativa (spec §9): não pode inflar a coluna "tentativas".
        await _s.GravarEventoAsync(new EventoAcesso { Utc = corte.AddMinutes(2), SamAccountName = "edu", DisplayName = "Edu", Tipo = "login", Pagina = "login" });
        await _s.GravarEventoAsync(new EventoAcesso { Utc = corte.AddMinutes(3), SamAccountName = "ana", DisplayName = "Ana", Tipo = "open" });

        var res = await _s.EventosLoginDesdeAsync(corte);

        var ev = Assert.Single(res);
        Assert.Equal("tentativa", ev.Tipo);
        Assert.Equal("edu", ev.SamAccountName);
    }

    [Fact]
    public async Task ResolverAsync_com_null_delega_para_AtivaAsync()
    {
        await _s.SubstituirCompetenciaAsync(Nova("Set/2026", new DateOnly(2026, 8, 20), new DateOnly(2026, 9, 19), "021975"), "u1");
        var ativa = await _s.AtivaAsync();
        Assert.NotNull(ativa);

        var resultado = await _s.ResolverAsync(null);

        Assert.NotNull(resultado);
        Assert.Equal(ativa.Id, resultado.Id);
        Assert.Equal(ativa.Nome, resultado.Nome);
    }

    [Fact]
    public async Task ResolverAsync_com_id_delega_para_PorIdAsync()
    {
        await _s.SubstituirCompetenciaAsync(Nova("Set/2026", new DateOnly(2026, 8, 20), new DateOnly(2026, 9, 19), "021975"), "u1");
        var ativa = await _s.AtivaAsync();
        Assert.NotNull(ativa);
        var id = ativa.Id;

        var resultado = await _s.ResolverAsync(id);

        Assert.NotNull(resultado);
        Assert.Equal(id, resultado.Id);
        Assert.Equal(ativa.Nome, resultado.Nome);
    }

    private static CompetenciaDados Nova(string nome, DateOnly ini, DateOnly fim, string chapa)
    {
        return new CompetenciaDados
        {
            Nome = nome, PeriodoInicio = ini, PeriodoFim = fim,
            Secoes = { new SecaoDados { Descricao = "S1", Supervisor = "A", Gerencia = "B", Diretoria = "C" } },
            Lancamentos = { new LancamentoDados { Chapa = chapa, Nome = "N", Funcao = "F", Secao = "S1", Data = ini, Minutos = 30 } },
        };
    }
}
