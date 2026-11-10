using He.App.Domain;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace He.App.Data;

/// Re-normaliza no startup as colunas persistidas `Norm*` gravadas com a regra antiga de
/// Texto.Norm (que só dividia por ' '). As comparações usam Texto.Norm novo; sem isto, um
/// valor gravado com NBSP/tab nunca casaria com a comparação fresca.
///
/// Idempotente: valor já normalizado não é reescrito, então rodar de novo não altera nada.
/// As colunas são descobertas no catálogo do SQLite (qualquer coluna `Norm*`, presente ou
/// futura), e não por lista fixa, para não deixar nenhuma de fora.
public static class SchemaNormalizacao
{
    private const int ErroDeRestricao = 19; // SQLITE_CONSTRAINT: colisão com índice único

    public static async Task<int> GarantirAsync(AppDbContext db, ILogger logger, CancellationToken ct = default)
    {
        var colunas = await db.Database.SqlQueryRaw<string>(
                "SELECT m.name || '.' || p.name AS Value FROM sqlite_master m " +
                "JOIN pragma_table_info(m.name) p ON 1 = 1 " +
                "WHERE m.type = 'table' AND p.name LIKE 'Norm%' ORDER BY m.name, p.name")
            .ToListAsync(ct);

        var reescritas = 0;
        foreach (var alvo in colunas)
        {
            var separador = alvo.IndexOf('.');
            reescritas += await NormalizarColunaAsync(db, alvo[..separador], alvo[(separador + 1)..], logger, ct);
        }
        return reescritas;
    }

    private static async Task<int> NormalizarColunaAsync(AppDbContext db, string tabela, string coluna,
        ILogger logger, CancellationToken ct)
    {
        // Identificadores vêm do catálogo do próprio SQLite, nunca de entrada do usuário.
        var consulta = $"SELECT DISTINCT \"{coluna}\" AS Value FROM \"{tabela}\"";
        var valores = await db.Database.SqlQueryRaw<string>(consulta).ToListAsync(ct);

        var reescritas = 0;
        foreach (var antigo in valores)
        {
            var novo = Texto.Norm(antigo);
            if (novo == antigo) continue;
            reescritas += await ReescreverAsync(db, tabela, coluna, antigo, novo, logger, ct);
        }
        return reescritas;
    }

    private static async Task<int> ReescreverAsync(AppDbContext db, string tabela, string coluna,
        string antigo, string novo, ILogger logger, CancellationToken ct)
    {
        var sql = $"UPDATE \"{tabela}\" SET \"{coluna}\" = {{0}} WHERE \"{coluna}\" = {{1}}";
        try
        {
            return await db.Database.ExecuteSqlRawAsync(sql, new object[] { novo, antigo }, ct);
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == ErroDeRestricao)
        {
            // Duas grafias distintas viram a mesma após normalizar e colidem com índice único.
            // Não dá para escolher qual vale sem decisão humana: o valor fica como está e o
            // aviso registra a coluna (o valor em si é dado pessoal, não vai para o log).
            logger.LogWarning(ex,
                "Renormalização de {Tabela}.{Coluna} não aplicada a um valor: colisão com índice único.",
                tabela, coluna);
            return 0;
        }
    }
}
