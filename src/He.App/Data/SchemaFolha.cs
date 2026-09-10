using Microsoft.EntityFrameworkCore;

namespace He.App.Data;

/// Garante as tabelas da folha (Evolução Mensal) em bancos criados antes desta feature.
/// O projeto usa EnsureCreated (sem migrations); este patch é idempotente e roda no startup.
public static class SchemaFolha
{
    public static async Task GarantirAsync(AppDbContext db)
    {
        var existentes = await db.Database
            .SqlQueryRaw<string>(
                "SELECT name AS Value FROM sqlite_master WHERE type='table' AND name IN ('FolhaCompetencias','FolhaLancamentos')")
            .ToListAsync();
        if (existentes.Count == 2) return;

        await db.Database.ExecuteSqlRawAsync(Ddl);
    }

    private const string Ddl = """
        CREATE TABLE IF NOT EXISTS "FolhaCompetencias" (
            "Id" INTEGER NOT NULL CONSTRAINT "PK_FolhaCompetencias" PRIMARY KEY AUTOINCREMENT,
            "Nome" TEXT NOT NULL,
            "Ano" INTEGER NOT NULL,
            "Mes" INTEGER NOT NULL,
            "ImportadaEm" TEXT NOT NULL,
            "UsuarioImportacao" TEXT NOT NULL
        );
        CREATE TABLE IF NOT EXISTS "FolhaLancamentos" (
            "Id" INTEGER NOT NULL CONSTRAINT "PK_FolhaLancamentos" PRIMARY KEY AUTOINCREMENT,
            "FolhaCompetenciaId" INTEGER NOT NULL,
            "Chapa" TEXT NOT NULL,
            "Nome" TEXT NOT NULL,
            "Funcao" TEXT NOT NULL,
            "Secao" TEXT NOT NULL,
            "NormSecao" TEXT NOT NULL,
            "Supervisor" TEXT NOT NULL,
            "NormSupervisor" TEXT NOT NULL,
            "Gerencia" TEXT NOT NULL,
            "NormGerencia" TEXT NOT NULL,
            "Diretoria" TEXT NOT NULL,
            "NormDiretoria" TEXT NOT NULL,
            "Evento" TEXT NOT NULL,
            "Horas" TEXT NOT NULL,
            "Valor" TEXT NOT NULL,
            CONSTRAINT "FK_FolhaLancamentos_FolhaCompetencias_FolhaCompetenciaId" FOREIGN KEY ("FolhaCompetenciaId") REFERENCES "FolhaCompetencias" ("Id") ON DELETE CASCADE
        );
        CREATE UNIQUE INDEX IF NOT EXISTS "IX_FolhaCompetencias_Ano_Mes" ON "FolhaCompetencias" ("Ano", "Mes");
        CREATE INDEX IF NOT EXISTS "IX_FolhaLancamentos_FolhaCompetenciaId_Chapa" ON "FolhaLancamentos" ("FolhaCompetenciaId", "Chapa");
        CREATE INDEX IF NOT EXISTS "IX_FolhaLancamentos_FolhaCompetenciaId_NormSecao" ON "FolhaLancamentos" ("FolhaCompetenciaId", "NormSecao");
        """;
}
