using System.Linq;
using System.Threading.Tasks;
using He.App.Data;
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
    public async Task Ddl_recategoriza_legado_pelo_texto_bruto_sem_tocar_excluido_e_e_idempotente()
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
                    ("000004", "Desligado", false), ("000005", "Afastado", false), ("000006", "", false),
                    ("000007", "Desligado", false), ("000008", "Desligado", false) },
            primeira);

        await SchemaAcessos.GarantirAsync(db);
        Assert.Equal(primeira, await Ler(db));
    }

    private static async Task<(string Chapa, string Situacao, bool Excluido)[]> Ler(AppDbContext db)
        => (await db.Titulares.AsNoTracking().OrderBy(t => t.Chapa)
                .Select(t => new { t.Chapa, t.Situacao, t.Excluido }).ToListAsync())
            .Select(t => (t.Chapa, t.Situacao, t.Excluido)).ToArray();
}
