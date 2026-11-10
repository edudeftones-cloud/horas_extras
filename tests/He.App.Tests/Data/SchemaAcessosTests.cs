using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using He.App.Data;
using He.App.Domain;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

public class SchemaAcessosTests
{
    // Linhas legadas: a categoria sai do texto bruto, nunca de Excluido (que também marca exclusão manual).
    private static readonly (string Chapa, string Situacao, bool Excluido)[] Legado =
    {
        ("000001", "Licença Mater.", true),
        ("000002", "ATIVO", false),
        ("000003", "Demitido", true),
        ("000004", "demitido", false),
        ("000005", "Férias", false),
        ("000006", "", false),
        ("000007", "Demissão", false),
        ("000008", "Rescisão", false),
    };

    [Fact]
    public async Task Ddl_recategoriza_legado_pelo_texto_bruto_e_e_idempotente()
    {
        await using var conn = new SqliteConnection("Data Source=:memory:");
        await conn.OpenAsync();
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        await using var db = new AppDbContext(opts);

        await SchemaAcessos.GarantirAsync(db);
        foreach (var (chapa, situacao, excluido) in Legado)
        {
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO \"Titulares\" (\"Chapa\", \"Nome\", \"NormNome\", \"CodigoSecao\", \"DescricaoSecao\", \"Funcao\", \"Situacao\", \"Excluido\") VALUES ({chapa}, {chapa}, {chapa}, 'S', 'S', 'F', {situacao}, {excluido})");
        }

        await SchemaAcessos.GarantirAsync(db);
        var primeira = await Ler(db);
        Assert.Equal(
            new[] { ("000001", "Afastado", true), ("000002", "Ativo", false), ("000003", "Desligado", true),
                    ("000004", "Desligado", true), ("000005", "Afastado", false), ("000006", "", false),
                    ("000007", "Desligado", true), ("000008", "Desligado", true) },
            primeira);

        await SchemaAcessos.GarantirAsync(db);
        Assert.Equal(primeira, await Ler(db));
    }

    [Fact]
    public async Task Backfill_transforma_exclusao_legada_em_exclusao_manual_e_sobrevive_a_reimportacao()
    {
        await using var conn = new SqliteConnection("Data Source=:memory:");
        await conn.OpenAsync();
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        await using var db = new AppDbContext(opts);
        await db.Database.EnsureCreatedAsync();

        // Exclusão feita a mão antes do deploy: só existe como Excluido=1, sem linha manual.
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO \"Titulares\" (\"Chapa\", \"Nome\", \"NormNome\", \"CodigoSecao\", \"DescricaoSecao\", \"Funcao\", \"Situacao\", \"Excluido\") VALUES (' 000123', 'LEGADO', 'LEGADO', 'S', 'S', 'F', 'Ativo', 1)");
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO \"Titulares\" (\"Chapa\", \"Nome\", \"NormNome\", \"CodigoSecao\", \"DescricaoSecao\", \"Funcao\", \"Situacao\", \"Excluido\") VALUES ('000777', 'DEMITIDO', 'DEMITIDO', 'S', 'S', 'F', 'Desligado', 1)");

        await SchemaAcessos.GarantirAsync(db);

        var manuais = await db.TitularesExcluidosManual.AsNoTracking().ToListAsync();
        var linha = Assert.Single(manuais);
        Assert.Equal("123", linha.ChaveChapa);
        Assert.Equal("LEGADO", linha.NormNome);
        Assert.Equal("migracao", linha.Por);

        var store = new AcessoStore(db);
        await store.SubstituirBaseAsync(new BaseGestorDados
        {
            Titulares = { new Titular { Chapa = "000123", Nome = "LEGADO", NormNome = "LEGADO", CodigoSecao = "S",
                DescricaoSecao = "S", Funcao = "F", Situacao = "Ativo" } }
        }, "admin", "base.xlsx");
        Assert.True(await db.Titulares.AsNoTracking().Where(t => t.NormNome == "LEGADO").Select(t => t.Excluido).SingleAsync());

        await SchemaAcessos.GarantirAsync(db);
        Assert.Single(await db.TitularesExcluidosManual.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task Backfill_grava_ExcluidoEm_no_mesmo_formato_que_o_C_sharp_grava()
    {
        await using var conn = new SqliteConnection("Data Source=:memory:");
        await conn.OpenAsync();
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        await using var db = new AppDbContext(opts);
        await db.Database.EnsureCreatedAsync();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO \"Titulares\" (\"Chapa\", \"Nome\", \"NormNome\", \"CodigoSecao\", \"DescricaoSecao\", \"Funcao\", \"Situacao\", \"Excluido\") VALUES ('000555', 'NOVO', 'NOVO', 'S', 'S', 'F', 'Ativo', 0)");
        var id = await db.Titulares.Select(t => t.Id).SingleAsync();
        await new AcessoStore(db).ExcluirTitularAsync(id, "admin");

        await db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO \"Titulares\" (\"Chapa\", \"Nome\", \"NormNome\", \"CodigoSecao\", \"DescricaoSecao\", \"Funcao\", \"Situacao\", \"Excluido\") VALUES ('000666', 'LEGADO', 'LEGADO', 'S', 'S', 'F', 'Ativo', 1)");
        await SchemaAcessos.GarantirAsync(db);

        var gravados = await ExcluidoEmBrutoAsync(conn);
        Assert.Equal(2, gravados.Count);
        Assert.All(gravados, v => Assert.Matches(FormatoDataSqlite, v));
    }

    private const string FormatoDataSqlite = @"^\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}\.\d{7}$";

    private static async Task<List<string>> ExcluidoEmBrutoAsync(SqliteConnection conn)
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT \"ExcluidoEm\" FROM \"TitularesExcluidosManual\" ORDER BY \"Id\"";
        var valores = new List<string>();
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) valores.Add(r.GetString(0));
        return valores;
    }

    private static async Task<(string Chapa, string Situacao, bool Excluido)[]> Ler(AppDbContext db)
        => (await db.Titulares.AsNoTracking().OrderBy(t => t.Chapa)
                .Select(t => new { t.Chapa, t.Situacao, t.Excluido }).ToListAsync())
            .Select(t => (t.Chapa, t.Situacao, t.Excluido)).ToArray();
}
