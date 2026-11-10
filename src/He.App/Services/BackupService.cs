using He.App.Data;
using He.App.Domain;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace He.App.Services;

/// Snapshot consistente do SQLite via VACUUM INTO (não roda em :memory:) + poda por retenção.
/// Usado pelo endpoint admin sob demanda e pelo backup agendado.
public sealed class BackupService(AppDbContext db, IConfiguration cfg, ILogger<BackupService> log)
{
    private const string SufixoCorrompido = ".corrompido";
    internal const string MensagemFalhaIntegridade = "Backup gerado falhou no integrity_check.";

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
        await GarantirIntegridadeAsync(destino, ct);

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

    /// Roda `PRAGMA integrity_check` numa cópia só-leitura e devolve o primeiro resultado ("ok" = íntegro).
    /// Arquivo que não abre como SQLite lança `SqliteException` (tratada por GarantirIntegridadeAsync).
    /// Conexão fechada e pool limpo antes de devolver: sem isso o rename posterior falha no Windows.
    internal static async Task<string> VerificarIntegridadeAsync(string caminho, CancellationToken ct = default)
    {
        var connStr = new SqliteConnectionStringBuilder
        {
            DataSource = caminho,
            Mode = SqliteOpenMode.ReadOnly,
        }.ToString();

        using var conn = new SqliteConnection(connStr);
        try
        {
            await conn.OpenAsync(ct);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "PRAGMA integrity_check";
            return Convert.ToString(await cmd.ExecuteScalarAsync(ct)) ?? "";
        }
        finally
        {
            conn.Close();
            SqliteConnection.ClearPool(conn);
        }
    }

    /// Cópia reprovada (resultado diferente de "ok" ou erro do SQLite ao lê-la) vira
    /// `<arquivo>.corrompido`: fora do padrão `he_*.db`, então a poda nunca a conta nem a apaga,
    /// e fica disponível para análise. Falha alto para o chamador, com a causa original em InnerException.
    internal static async Task GarantirIntegridadeAsync(string destino, CancellationToken ct = default)
    {
        var causa = await ObterCausaFalhaAsync(destino, ct);
        if (causa is null) return;

        File.Move(destino, destino + SufixoCorrompido, overwrite: true);
        throw new InvalidOperationException(MensagemFalhaIntegridade, causa);
    }

    private static async Task<Exception?> ObterCausaFalhaAsync(string destino, CancellationToken ct)
    {
        try
        {
            var resultado = await VerificarIntegridadeAsync(destino, ct);
            return resultado == "ok" ? null : new InvalidDataException(resultado);
        }
        catch (SqliteException ex)
        {
            return ex;
        }
    }

    /// Apaga snapshots mais antigos que `dias` e devolve quantos removeu.
    public int PodarAntigos(int dias)
    {
        if (dias <= 0 || !Directory.Exists(Dir)) return 0;
        var limite = DateTime.UtcNow.AddDays(-dias);
        var removidos = 0;
        foreach (var f in Directory.EnumerateFiles(Dir, "he_*.db"))
            if (TentarPodar(f, limite)) removidos++;
        return removidos;
    }

    /// Apaga o arquivo se for mais antigo que `limite`. Falha de E/S ou de permissão (arquivo em
    /// uso, por exemplo) não interrompe a poda: vai para o log do servidor e tenta no próximo ciclo.
    internal bool TentarPodar(string arquivo, DateTime limite)
    {
        try
        {
            if (File.GetLastWriteTimeUtc(arquivo) >= limite) return false;
            File.Delete(arquivo);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log.LogWarning(ex, "Poda de backup não removeu {Arquivo} ({Causa})", arquivo, ex.GetType().Name);
            return false;
        }
    }
}
