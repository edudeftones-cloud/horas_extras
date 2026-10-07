using Microsoft.EntityFrameworkCore;

namespace He.App.Data;

public static class SchemaDivergencia
{
    public static async Task GarantirAsync(AppDbContext db)
    {
        var existentes = await db.Database
            .SqlQueryRaw<string>(
                "SELECT name AS Value FROM sqlite_master WHERE type='table' AND name IN ('DivergenciaCompetencias','DivergenciaLancamentos')")
            .ToListAsync();
        if (existentes.Count == 2) return;

        await db.Database.ExecuteSqlRawAsync(Ddl);
    }

    private const string Ddl = """
        CREATE TABLE IF NOT EXISTS "DivergenciaCompetencias" (
            "Id" INTEGER NOT NULL CONSTRAINT "PK_DivergenciaCompetencias" PRIMARY KEY AUTOINCREMENT,
            "Nome" TEXT NOT NULL,
            "PeriodoInicio" TEXT NOT NULL,
            "PeriodoFim" TEXT NOT NULL,
            "ImportadaEm" TEXT NOT NULL,
            "UsuarioImportacao" TEXT NOT NULL,
            "CompetenciaId" INTEGER NOT NULL,
            CONSTRAINT "FK_DivergenciaCompetencias_Competencias_CompetenciaId" FOREIGN KEY ("CompetenciaId") REFERENCES "Competencias" ("Id") ON DELETE RESTRICT
        );
        CREATE TABLE IF NOT EXISTS "DivergenciaLancamentos" (
            "Id" INTEGER NOT NULL CONSTRAINT "PK_DivergenciaLancamentos" PRIMARY KEY AUTOINCREMENT,
            "DivergenciaCompetenciaId" INTEGER NOT NULL,
            "Chapa" TEXT NOT NULL,
            "Nome" TEXT NOT NULL,
            "Secao" TEXT NOT NULL,
            "NormSecao" TEXT NOT NULL,
            "Funcao" TEXT NOT NULL,
            "Horario" TEXT NOT NULL,
            "Turno" TEXT NOT NULL,
            "Intervalo" TEXT NOT NULL,
            "Supervisao" TEXT NOT NULL,
            "NormSupervisao" TEXT NOT NULL,
            "Gerencia" TEXT NOT NULL,
            "NormGerencia" TEXT NOT NULL,
            "DiaSemana" TEXT NOT NULL,
            "Data" TEXT NOT NULL,
            "Batida1" TEXT,
            "Batida2" TEXT,
            "Batida3" TEXT,
            "Batida4" TEXT,
            "HTrab" TEXT,
            "ExtraAcima2h" TEXT,
            "Intrajornada" TEXT,
            "Interjornada" TEXT,
            "Dias7SemFolga" TEXT,
            "BatidasIncluidas" INTEGER,
            CONSTRAINT "FK_DivergenciaLancamentos_DivergenciaCompetencias" FOREIGN KEY ("DivergenciaCompetenciaId") REFERENCES "DivergenciaCompetencias" ("Id") ON DELETE CASCADE
        );
        CREATE INDEX IF NOT EXISTS "IX_DivergenciaLancamentos_DivCompId" ON "DivergenciaLancamentos" ("DivergenciaCompetenciaId");
        CREATE INDEX IF NOT EXISTS "IX_DivergenciaLancamentos_NormSecao" ON "DivergenciaLancamentos" ("DivergenciaCompetenciaId", "NormSecao");
        CREATE INDEX IF NOT EXISTS "IX_DivergenciaCompetencias_CompetenciaId" ON "DivergenciaCompetencias" ("CompetenciaId");
        """;
}
