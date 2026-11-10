using System.Data.Common;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace He.App.Data;

/// Aplica os pragmas do SQLite em CADA conexão física do pool (não apenas no boot).
/// O Microsoft.Data.Sqlite não aceita `Journal Mode`/`Busy Timeout`/`Synchronous` como
/// keywords de connection string, então o EF Core executa estes PRAGMAs ao abrir cada conexão.
public sealed class PragmaConnectionInterceptor : DbConnectionInterceptor
{
    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        Aplicar(connection);
        base.ConnectionOpened(connection, eventData);
    }

    public override Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        Aplicar(connection);
        return base.ConnectionOpenedAsync(connection, eventData, cancellationToken);
    }

    private static void Aplicar(DbConnection connection)
    {
        if (connection is not SqliteConnection sqlite) return;
        using var cmd = sqlite.CreateCommand();
        // busy_timeout ANTES de journal_mode=WAL: a 1ª transição p/ WAL pode disputar
        // lock com outra conexão; sem o timeout setado antes, ela falha com SQLITE_BUSY.
        cmd.CommandText = """
            PRAGMA busy_timeout=5000;
            PRAGMA journal_mode=WAL;
            PRAGMA synchronous=NORMAL;
            PRAGMA foreign_keys=ON;
            PRAGMA secure_delete=ON;
            """;
        cmd.ExecuteNonQuery();
    }
}
