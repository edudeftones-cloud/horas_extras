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
}
