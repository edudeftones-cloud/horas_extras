using He.App.Data;
using He.App.Domain;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace He.App.Services;

/// Snapshot consistente do SQLite via VACUUM INTO (não roda em :memory:) + poda por retenção.
/// Usado pelo endpoint admin sob demanda e pelo backup agendado.
public sealed class BackupService(AppDbContext db, IConfiguration cfg)
{
    private const string SufixoCorrompido = ".corrompido";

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
        await GarantirIntegridadeAsync(destino);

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

    /// Roda `PRAGMA integrity_check` numa cópia só-leitura. Qualquer falha ao abrir ou ler
    /// (arquivo que não é SQLite, página corrompida) vira texto diferente de "ok", nunca exceção.
    /// Conexão fechada e pool limpo antes de devolver: sem isso o rename posterior falha no Windows.
    internal static async Task<string> VerificarIntegridadeAsync(string caminho)
    {
        var connStr = new SqliteConnectionStringBuilder
        {
            DataSource = caminho,
            Mode = SqliteOpenMode.ReadOnly,
        }.ToString();

        using var conn = new SqliteConnection(connStr);
        try
        {
            await conn.OpenAsync();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "PRAGMA integrity_check";
            return Convert.ToString(await cmd.ExecuteScalarAsync()) ?? "";
        }
        catch (SqliteException ex)
        {
            return ex.Message;
        }
        finally
        {
            conn.Close();
            SqliteConnection.ClearPool(conn);
        }
    }

    /// Cópia reprovada vira `<arquivo>.corrompido`: fora do padrão `he_*.db`, então a poda
    /// nunca a conta nem a apaga, e fica disponível para análise. Falha alto para o chamador.
    private static async Task GarantirIntegridadeAsync(string destino)
    {
        var resultado = await VerificarIntegridadeAsync(destino);
        if (resultado == "ok") return;

        File.Move(destino, destino + SufixoCorrompido, overwrite: true);
        throw new InvalidOperationException("Backup gerado falhou no integrity_check.",
            new InvalidDataException(resultado));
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
