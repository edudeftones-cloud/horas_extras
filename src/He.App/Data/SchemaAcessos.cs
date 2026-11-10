using Microsoft.EntityFrameworkCore;

namespace He.App.Data;

/// Tabelas de acesso por titular/hierarquia e acessos manuais. Bancos novos já nascem com
/// elas via EnsureCreated; bancos existentes (produção) recebem aqui, de forma idempotente.
public static class SchemaAcessos
{
    public static Task GarantirAsync(AppDbContext db) => db.Database.ExecuteSqlRawAsync(Ddl);

    private const string Ddl = """
        CREATE TABLE IF NOT EXISTS "SecoesBase" (
            "Id" INTEGER NOT NULL CONSTRAINT "PK_SecoesBase" PRIMARY KEY AUTOINCREMENT,
            "Codigo" TEXT NOT NULL,
            "Descricao" TEXT NOT NULL,
            "NormDescricao" TEXT NOT NULL,
            "Nivel" TEXT NOT NULL
        );
        CREATE UNIQUE INDEX IF NOT EXISTS "IX_SecoesBase_Codigo" ON "SecoesBase" ("Codigo");
        CREATE TABLE IF NOT EXISTS "Titulares" (
            "Id" INTEGER NOT NULL CONSTRAINT "PK_Titulares" PRIMARY KEY AUTOINCREMENT,
            "Chapa" TEXT NOT NULL,
            "Nome" TEXT NOT NULL,
            "NormNome" TEXT NOT NULL,
            "CodigoSecao" TEXT NOT NULL,
            "DescricaoSecao" TEXT NOT NULL,
            "Funcao" TEXT NOT NULL,
            "Situacao" TEXT NOT NULL,
            "Excluido" INTEGER NOT NULL
        );
        CREATE INDEX IF NOT EXISTS "IX_Titulares_NormNome" ON "Titulares" ("NormNome");
        CREATE TABLE IF NOT EXISTS "AcessosManuais" (
            "Id" INTEGER NOT NULL CONSTRAINT "PK_AcessosManuais" PRIMARY KEY AUTOINCREMENT,
            "Nome" TEXT NOT NULL,
            "NormNome" TEXT NOT NULL,
            "Secoes" TEXT NOT NULL,
            "IncluiSubordinadas" INTEGER NOT NULL,
            "Motivo" TEXT NOT NULL,
            "ValidoAte" TEXT NULL,
            "CriadoEm" TEXT NOT NULL,
            "CriadoPor" TEXT NOT NULL
        );
        CREATE INDEX IF NOT EXISTS "IX_AcessosManuais_NormNome" ON "AcessosManuais" ("NormNome");
        CREATE TABLE IF NOT EXISTS "TitularesExcluidosManual" (
            "Id" INTEGER NOT NULL CONSTRAINT "PK_TitularesExcluidosManual" PRIMARY KEY AUTOINCREMENT,
            "ChaveChapa" TEXT NOT NULL,
            "NormNome" TEXT NOT NULL,
            "ExcluidoEm" TEXT NOT NULL,
            "Por" TEXT NOT NULL
        );
        CREATE INDEX IF NOT EXISTS "IX_TitularesExcluidosManual_ChaveChapa" ON "TitularesExcluidosManual" ("ChaveChapa");
        CREATE TABLE IF NOT EXISTS "BaseGestorImportacoes" (
            "Id" INTEGER NOT NULL CONSTRAINT "PK_BaseGestorImportacoes" PRIMARY KEY AUTOINCREMENT,
            "ImportadaEm" TEXT NOT NULL,
            "Usuario" TEXT NOT NULL,
            "Arquivo" TEXT NOT NULL,
            "Secoes" INTEGER NOT NULL,
            "Titulares" INTEGER NOT NULL
        );
        UPDATE "Titulares" SET "Situacao" = 'Desligado', "Excluido" = 1 WHERE "Situacao" NOT IN ('Ativo','Afastado','Desligado','') AND (UPPER("Situacao") LIKE '%DEMIT%' OR UPPER("Situacao") LIKE '%DEMISS%' OR UPPER("Situacao") LIKE '%DESLIG%' OR UPPER("Situacao") LIKE '%RESCI%' OR UPPER("Situacao") LIKE '%EXONER%');
        UPDATE "Titulares" SET "Situacao" = 'Ativo' WHERE "Situacao" NOT IN ('Ativo','Afastado','Desligado','') AND UPPER(TRIM("Situacao")) LIKE 'ATIVO%';
        UPDATE "Titulares" SET "Situacao" = 'Afastado' WHERE "Situacao" NOT IN ('Ativo','Afastado','Desligado','');
        """;
}
