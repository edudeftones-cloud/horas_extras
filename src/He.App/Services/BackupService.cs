using He.App.Data;
using He.App.Domain;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace He.App.Services;

/// Snapshot consistente do SQLite via VACUUM INTO (não roda em :memory:) + poda por retenção.
/// Usado pelo endpoint admin sob demanda e pelo backup agendado.
public sealed class BackupService(AppDbContext db, IConfiguration cfg)
{
    public string Dir => cfg["Backup:Dir"] ?? "/data/backups";

    public async Task<string> ExecutarAsync(string usuario, CancellationToken ct = default)
    {
        Directory.CreateDirectory(Dir);

        var origem = new SqliteConnectionStringBuilder(db.Database.GetConnectionString()).DataSource;
        if (string.IsNullOrWhiteSpace(origem) || origem == ":memory:")
            throw new InvalidOperationException("Backup exige banco em arquivo (VACUUM INTO não funciona em :memory:).");

        var destino = Path.Combine(Dir, $"he_{DateTime.UtcNow:yyyyMMdd_HHmmss}_{Guid.NewGuid():N}.db");
        // VACUUM INTO não aceita parâmetro vinculado; o caminho é sanitizado dobrando
        // aspas simples (única injeção possível num literal SQLite entre aspas).
#pragma warning disable EF1002
        await db.Database.ExecuteSqlRawAsync($"VACUUM INTO '{destino.Replace("'", "''")}'", ct);
#pragma warning restore EF1002

        db.AuditoriaAdmin.Add(new AuditoriaAdmin
        {
            Utc = DateTime.UtcNow,
            SamAccountName = usuario,
            Acao = "backup",
            Detalhe = destino,
        });
        await db.SaveChangesAsync(ct);
        return destino;
    }

    /// Apaga snapshots mais antigos que `dias` e devolve quantos removeu.
    public int PodarAntigos(int dias)
    {
        if (dias <= 0 || !Directory.Exists(Dir)) return 0;
        var limite = DateTime.UtcNow.AddDays(-dias);
        var removidos = 0;
        foreach (var f in Directory.EnumerateFiles(Dir, "he_*.db"))
        {
            try
            {
                if (File.GetLastWriteTimeUtc(f) < limite) { File.Delete(f); removidos++; }
            }
            catch { /* arquivo em uso — tenta no próximo ciclo */ }
        }
        return removidos;
    }
}
