using He.App.Data;
using He.App.Domain;
using He.App.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace He.App.Tests.Services;

public class BackupServiceTests
{
    [Fact]
    public async Task Backup_gera_copia_integra_e_com_mesmas_linhas()
    {
        await using var ctx = await NovoBancoAsync();
        var backupDir = Path.Combine(ctx.Dir, "backups");
        var cfg = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Backup:Dir"] = backupDir })
            .Build();
        await SeedAsync(ctx.Db, 3);

        var destino = await new BackupService(ctx.Db, cfg, NullLogger<BackupService>.Instance).ExecutarAsync("teste");

        Assert.Equal("ok", await BackupService.VerificarIntegridadeAsync(destino));
        Assert.Equal(3, await ContarLancamentosAsync(destino));
    }

    [Fact]
    public async Task Poda_nao_conta_nem_remove_copia_marcada_como_corrompida()
    {
        await using var ctx = await NovoBancoAsync();
        var backupDir = Path.Combine(ctx.Dir, "backups");
        Directory.CreateDirectory(backupDir);
        var corrompido = Path.Combine(backupDir, "he_20200101_000000_x.db.corrompido");
        File.WriteAllText(corrompido, "lixo");
        File.SetLastWriteTimeUtc(corrompido, DateTime.UtcNow.AddYears(-5));
        var cfg = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Backup:Dir"] = backupDir })
            .Build();

        var podados = new BackupService(ctx.Db, cfg, NullLogger<BackupService>.Instance).PodarAntigos(1);

        Assert.Equal(0, podados);
        Assert.True(File.Exists(corrompido));
    }

    [Fact]
    public async Task Copia_que_nao_e_sqlite_vai_para_quarentena_e_falha_alto()
    {
        var dir = Path.Combine(Path.GetTempPath(), "he-backup-lixo-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var original = Path.Combine(dir, "he_x.db");
            File.WriteAllText(original, "lixo");

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(
                () => BackupService.GarantirIntegridadeAsync(original));

            Assert.Equal("Backup gerado falhou no integrity_check.", ex.Message);
            Assert.IsType<SqliteException>(ex.InnerException);
            Assert.False(File.Exists(original));
            Assert.True(File.Exists(original + ".corrompido"));
        }
        finally
        {
            // Pools guardam handles de arquivo: sem limpar, o Directory.Delete falha no Windows.
            SqliteConnection.ClearAllPools();
            Directory.Delete(dir, recursive: true);
        }
    }

    private static async Task SeedAsync(AppDbContext db, int quantidade)
    {
        var competencia = new Competencia
        {
            Nome = "2026-10", PeriodoInicio = new DateOnly(2026, 10, 1),
            PeriodoFim = new DateOnly(2026, 10, 31), ImportadaEm = DateTime.UtcNow,
            Ativa = true, UsuarioImportacao = "teste",
        };
        var secao = new Secao { Descricao = "S", NormDescricao = "s", CompetenciaId = 0 };
        db.Competencias.Add(competencia);
        await db.SaveChangesAsync();
        secao.CompetenciaId = competencia.Id;
        db.Secoes.Add(secao);
        await db.SaveChangesAsync();

        for (var i = 0; i < quantidade; i++)
        {
            db.Lancamentos.Add(new Lancamento
            {
                CompetenciaId = competencia.Id, SecaoId = secao.Id,
                Chapa = $"{i + 1:D6}", Nome = $"Pessoa {i + 1}", Funcao = "Auxiliar",
                Data = new DateOnly(2026, 10, i + 1), Minutos = 60,
            });
        }
        await db.SaveChangesAsync();
    }

    [Fact]
    public void Falha_ao_podar_um_arquivo_vai_para_o_log_e_nao_derruba_a_poda()
    {
        var dir = Path.Combine(Path.GetTempPath(), "he-backup-poda-" + Guid.NewGuid().ToString("N"));
        var preso = Path.Combine(dir, "he_preso.db");
        Directory.CreateDirectory(preso); // diretório com nome de backup: File.Delete não o remove
        try
        {
            var log = new LogCapturado();
            var cfg = new ConfigurationBuilder().Build();

            var removido = new BackupService(null!, cfg, log).TentarPodar(preso, DateTime.UtcNow.AddDays(1));

            Assert.False(removido);
            var aviso = Assert.Single(log.Entradas, e => e.Nivel == LogLevel.Warning);
            Assert.Contains(preso, aviso.Mensagem);
            Assert.True(Directory.Exists(preso));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    private sealed class LogCapturado : ILogger<BackupService>
    {
        public List<(LogLevel Nivel, string Mensagem)> Entradas { get; } = new();

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
            => Entradas.Add((logLevel, formatter(state, exception)));
    }

    private static async Task<long> ContarLancamentosAsync(string caminho)
    {
        await using var conn = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = caminho,
            Mode = SqliteOpenMode.ReadOnly,
        }.ToString());
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM Lancamentos";
        return (long)(await cmd.ExecuteScalarAsync())!;
    }

    private static async Task<Contexto> NovoBancoAsync()
    {
        var dir = Path.Combine(Path.GetTempPath(), "he-backup-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite("Data Source=" + Path.Combine(dir, "origem.db") + ";Foreign Keys=True")
            .Options);
        await db.Database.EnsureCreatedAsync();
        return new Contexto(db, dir);
    }

    private sealed class Contexto(AppDbContext db, string dir) : IAsyncDisposable
    {
        public AppDbContext Db { get; } = db;
        public string Dir { get; } = dir;

        public async ValueTask DisposeAsync()
        {
            await Db.DisposeAsync();
            // Pools guardam handles de arquivo: sem limpar, o Directory.Delete falha no Windows.
            SqliteConnection.ClearAllPools();
            Directory.Delete(Dir, recursive: true);
        }
    }
}
