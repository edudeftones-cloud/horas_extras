# Divergências de Jornadas + Upload Unificado — Plano de implementação

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Integrar o Painel de Divergências de Jornadas ao He.App — importar a planilha RELATÓRIO DIVERGÊNCIAS DE JORNADAS.xlsx, exibir na nova aba "Divergências" (tab p5) com KPIs, gráficos ECharts e tabela, e unificar o upload das 3 planilhas num único fluxo com auto-detecção.

**Architecture:** Segue exatamente os padrões existentes: modelo EF flat (como `FolhaModelos.cs`), importador estático com `ImportResult` (como `FolhaImportador.cs`), service layer (como `FolhaImportacaoService.cs`), schema DDL idempotente (como `SchemaFolha.cs`), endpoint minimal API com escopo auditor/gestor (como `PainelEndpoints.cs`), e frontend IIFE self-contained (como `evolucao.js`).

**Tech Stack:** ASP.NET Core (.NET 10) minimal API, EF Core + SQLite, ClosedXML, xUnit + `WebApplicationFactory`, HTML/CSS/JS estático + ECharts self-hosted.

## Global Constraints

- `CompetenciaId` na `DivergenciaCompetencia` é **NOT NULL** (obrigatório).
- Ordem dos campos no payload compacto é contrato da API — não reordenar sem versionar:
  `people[chapa]` = `[nome, idxSecao, idxFuncao, idxSupervisao, idxGerencia, turno, horario]` (0-6),
  `rows` = `[indTipo, chapa, data, valor]` (0-3).
- Os 5 tipos de divergência são fixos: `0=extras, 1=intra, 2=dias7, 3=inter, 4=batidas`.
- Os endpoints existentes (`/api/admin/import`, `/api/admin/folha/import`) continuam intactos.
- Escopo de permissões: auditor vê tudo, gestor vê só seções da sua área via `EscopoService`.
- Cada KPI exibe tooltip com contexto legal CLT (art. 59, 71, 67, 66 + batidas).
- Build/test: `dotnet build HePainel.sln --nologo` / `dotnet test HePainel.sln --nologo`.

## File Map

| Ação | Arquivo | Responsabilidade |
|------|---------|-----------------|
| Create | `src/He.App/Domain/DivergenciaModelos.cs` | DTOs de importação + entidades EF |
| Create | `src/He.App/Domain/DivergenciaImportador.cs` | Parse da planilha RELATÓRIO DIVERGÊNCIAS |
| Create | `src/He.App/Domain/PlanilhaDetector.cs` | Auto-detecção do tipo de planilha por cabeçalhos |
| Create | `src/He.App/Data/SchemaDivergencia.cs` | DDL idempotente das tabelas de divergência |
| Create | `src/He.App/Services/DivergenciaImportacaoService.cs` | Orquestra importação + gravação |
| Create | `src/He.App/wwwroot/divergencias.js` | IIFE da aba Divergências (window.DIV) |
| Create | `tests/He.App.Tests/Domain/DivergenciaImportadorTests.cs` | Testes do importador |
| Create | `tests/He.App.Tests/Domain/PlanilhaDetectorTests.cs` | Testes do detector |
| Modify | `src/He.App/Data/AppDbContext.cs` | Registrar DbSets de divergência |
| Modify | `src/He.App/Data/HeStore.cs` | Métodos de leitura/gravação de divergências |
| Modify | `src/He.App/Api/AdminEndpoints.cs` | Endpoints de import individual + unificado |
| Modify | `src/He.App/Api/PainelEndpoints.cs` | Endpoint GET /api/divergencias |
| Modify | `src/He.App/Program.cs` | DI + startup do schema |
| Modify | `src/He.App/wwwroot/painel.html` | Tab p5 + section + script tag |
| Modify | `src/He.App/wwwroot/painel.js` | go('p5'), lerUrl, pintarIdentidade |
| Modify | `src/He.App/wwwroot/painel.css` | .seg, .matrix, .kpi com --k custom |
| Modify | `src/He.App/wwwroot/admin/import.html` | Card de upload unificado + divergências |
| Modify | `src/He.App/wwwroot/admin/import.js` | Lógica do upload unificado + divergências |
| Modify | `tests/He.App.Tests/XlsxBuilder.cs` | Helper ComDivergencias() |
| Modify | `tests/He.App.Tests/Api/AdminApiTests.cs` | Testes do endpoint de import |
| Modify | `tests/He.App.Tests/Api/PainelApiTests.cs` | Testes do endpoint /api/divergencias |

---

### Task 1: Modelo de dados + Schema + Store

**Files:**
- Create: `src/He.App/Domain/DivergenciaModelos.cs`
- Create: `src/He.App/Data/SchemaDivergencia.cs`
- Modify: `src/He.App/Data/AppDbContext.cs:10-17`
- Modify: `src/He.App/Data/HeStore.cs`
- Modify: `src/He.App/Program.cs:156-159`

**Interfaces:**
- Produces: `DivergenciaDados`, `DivergenciaLancamentoDados`, `DivergenciaImportResult` (DTOs), `DivergenciaCompetencia`, `DivergenciaLancamento` (EF entities)
- Produces: `HeStore.SubstituirDivergenciaAsync(DivergenciaDados d, int competenciaId, string usuario) → Task<int>`
- Produces: `HeStore.DivergenciaAtiva() → Task<DivergenciaCompetencia?>`
- Produces: `HeStore.DivergenciaLancamentosDe(int divCompId) → IQueryable<DivergenciaLancamento>`
- Produces: `HeStore.ListarDivergenciaCompetenciasAsync() → Task<List<DivergenciaCompetencia>>`
- Produces: `HeStore.ExcluirDivergenciaCompetenciaAsync(int id, string usuario) → Task<bool>`
- Produces: `SchemaDivergencia.GarantirAsync(AppDbContext db) → Task`

- [ ] **Step 1: Create `DivergenciaModelos.cs`**

Create `src/He.App/Domain/DivergenciaModelos.cs` following the exact pattern of `FolhaModelos.cs`:

```csharp
namespace He.App.Domain;

public sealed class DivergenciaLancamentoDados
{
    public string Chapa { get; set; } = "";
    public string Nome { get; set; } = "";
    public string Secao { get; set; } = "";
    public string Funcao { get; set; } = "";
    public string Horario { get; set; } = "";
    public string Turno { get; set; } = "";
    public string Intervalo { get; set; } = "";
    public string Supervisao { get; set; } = "";
    public string Gerencia { get; set; } = "";
    public string DiaSemana { get; set; } = "";
    public DateOnly Data { get; set; }
    public string? Batida1 { get; set; }
    public string? Batida2 { get; set; }
    public string? Batida3 { get; set; }
    public string? Batida4 { get; set; }
    public string? HTrab { get; set; }
    public string? ExtraAcima2h { get; set; }
    public string? Intrajornada { get; set; }
    public string? Interjornada { get; set; }
    public string? Dias7SemFolga { get; set; }
    public int? BatidasIncluidas { get; set; }
}

public sealed class DivergenciaDados
{
    public string Nome { get; set; } = "";
    public DateOnly PeriodoInicio { get; set; }
    public DateOnly PeriodoFim { get; set; }
    public List<DivergenciaLancamentoDados> Lancamentos { get; set; } = new();
}

public sealed class DivergenciaImportResult
{
    public DivergenciaDados Dados { get; set; } = new();
    public List<string> Erros { get; set; } = new();
    public List<string> Avisos { get; set; } = new();
    public bool Abortar { get; set; }
}

public sealed class DivergenciaCompetencia
{
    public int Id { get; set; }
    public string Nome { get; set; } = "";
    public DateOnly PeriodoInicio { get; set; }
    public DateOnly PeriodoFim { get; set; }
    public DateTime ImportadaEm { get; set; }
    public string UsuarioImportacao { get; set; } = "";
    public int CompetenciaId { get; set; }
}

public sealed class DivergenciaLancamento
{
    public int Id { get; set; }
    public int DivergenciaCompetenciaId { get; set; }
    public string Chapa { get; set; } = "";
    public string Nome { get; set; } = "";
    public string Secao { get; set; } = "";
    public string NormSecao { get; set; } = "";
    public string Funcao { get; set; } = "";
    public string Horario { get; set; } = "";
    public string Turno { get; set; } = "";
    public string Intervalo { get; set; } = "";
    public string Supervisao { get; set; } = "";
    public string NormSupervisao { get; set; } = "";
    public string Gerencia { get; set; } = "";
    public string NormGerencia { get; set; } = "";
    public string DiaSemana { get; set; } = "";
    public DateOnly Data { get; set; }
    public string? Batida1 { get; set; }
    public string? Batida2 { get; set; }
    public string? Batida3 { get; set; }
    public string? Batida4 { get; set; }
    public string? HTrab { get; set; }
    public string? ExtraAcima2h { get; set; }
    public string? Intrajornada { get; set; }
    public string? Interjornada { get; set; }
    public string? Dias7SemFolga { get; set; }
    public int? BatidasIncluidas { get; set; }
}
```

- [ ] **Step 2: Create `SchemaDivergencia.cs`**

Create `src/He.App/Data/SchemaDivergencia.cs` following the exact pattern of `SchemaFolha.cs`:

```csharp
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
```

- [ ] **Step 3: Register DbSets in `AppDbContext.cs`**

Add after line 17 (`public DbSet<FolhaLancamento> FolhaLancamentos => Set<FolhaLancamento>();`):

```csharp
    public DbSet<DivergenciaCompetencia> DivergenciaCompetencias => Set<DivergenciaCompetencia>();
    public DbSet<DivergenciaLancamento> DivergenciaLancamentos => Set<DivergenciaLancamento>();
```

Add in `OnModelCreating`, after the `FolhaLancamento` configuration (after line 51):

```csharp
        b.Entity<DivergenciaCompetencia>().Property(x => x.Nome).HasMaxLength(80).IsRequired();
        b.Entity<DivergenciaCompetencia>().HasIndex(x => x.CompetenciaId);
        b.Entity<DivergenciaCompetencia>().HasOne<Competencia>().WithMany().HasForeignKey(x => x.CompetenciaId)
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<DivergenciaLancamento>().Property(x => x.Chapa).HasMaxLength(20);
        b.Entity<DivergenciaLancamento>().HasIndex(x => new { x.DivergenciaCompetenciaId, x.NormSecao });
        b.Entity<DivergenciaLancamento>().HasOne<DivergenciaCompetencia>().WithMany().HasForeignKey(x => x.DivergenciaCompetenciaId)
            .OnDelete(DeleteBehavior.Cascade);
```

- [ ] **Step 4: Add HeStore methods for divergências**

Add at the end of `HeStore.cs` (before the closing `}`):

```csharp
    public Task<DivergenciaCompetencia?> DivergenciaDaCompetenciaAsync(int competenciaId)
        => db.DivergenciaCompetencias.FirstOrDefaultAsync(d => d.CompetenciaId == competenciaId);

    public IQueryable<DivergenciaLancamento> DivergenciaLancamentosDe(int divCompId)
        => db.DivergenciaLancamentos.Where(l => l.DivergenciaCompetenciaId == divCompId);

    public Task<List<DivergenciaCompetencia>> ListarDivergenciaCompetenciasAsync()
        => db.DivergenciaCompetencias.OrderByDescending(d => d.PeriodoInicio).ToListAsync();

    public async Task<int> SubstituirDivergenciaAsync(DivergenciaDados d, int competenciaId, string usuario)
    {
        await using var tx = await db.Database.BeginTransactionAsync();

        var ex = await db.DivergenciaCompetencias.FirstOrDefaultAsync(c => c.CompetenciaId == competenciaId);
        int id;
        if (ex == null)
        {
            var nova = new DivergenciaCompetencia
            {
                Nome = d.Nome, PeriodoInicio = d.PeriodoInicio, PeriodoFim = d.PeriodoFim,
                ImportadaEm = DateTime.UtcNow, UsuarioImportacao = usuario,
                CompetenciaId = competenciaId,
            };
            db.DivergenciaCompetencias.Add(nova);
            await db.SaveChangesAsync();
            id = nova.Id;
        }
        else
        {
            id = ex.Id;
            ex.Nome = d.Nome;
            ex.PeriodoInicio = d.PeriodoInicio;
            ex.PeriodoFim = d.PeriodoFim;
            ex.ImportadaEm = DateTime.UtcNow;
            ex.UsuarioImportacao = usuario;
            db.DivergenciaLancamentos.RemoveRange(db.DivergenciaLancamentos.Where(l => l.DivergenciaCompetenciaId == id));
            await db.SaveChangesAsync();
        }

        foreach (var l in d.Lancamentos)
            db.DivergenciaLancamentos.Add(new DivergenciaLancamento
            {
                DivergenciaCompetenciaId = id,
                Chapa = l.Chapa, Nome = l.Nome, Secao = l.Secao, NormSecao = Texto.Norm(l.Secao),
                Funcao = l.Funcao, Horario = l.Horario, Turno = l.Turno, Intervalo = l.Intervalo,
                Supervisao = l.Supervisao, NormSupervisao = Texto.Norm(l.Supervisao),
                Gerencia = l.Gerencia, NormGerencia = Texto.Norm(l.Gerencia),
                DiaSemana = l.DiaSemana, Data = l.Data,
                Batida1 = l.Batida1, Batida2 = l.Batida2, Batida3 = l.Batida3, Batida4 = l.Batida4,
                HTrab = l.HTrab, ExtraAcima2h = l.ExtraAcima2h, Intrajornada = l.Intrajornada,
                Interjornada = l.Interjornada, Dias7SemFolga = l.Dias7SemFolga,
                BatidasIncluidas = l.BatidasIncluidas,
            });
        db.AuditoriaAdmin.Add(new AuditoriaAdmin
        {
            Utc = DateTime.UtcNow, SamAccountName = usuario, Acao = "importar-divergencia",
            Detalhe = $"divCompetenciaId={id}; competenciaId={competenciaId}; lancamentos={d.Lancamentos.Count}",
        });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return id;
    }

    public async Task<bool> ExcluirDivergenciaCompetenciaAsync(int id, string usuario)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var comp = await db.DivergenciaCompetencias.FindAsync(id);
        if (comp is null) return false;

        db.DivergenciaLancamentos.RemoveRange(db.DivergenciaLancamentos.Where(l => l.DivergenciaCompetenciaId == id));
        db.DivergenciaCompetencias.Remove(comp);
        await db.SaveChangesAsync();

        db.AuditoriaAdmin.Add(new AuditoriaAdmin
        {
            Utc = DateTime.UtcNow, SamAccountName = usuario, Acao = "excluir-divergencia",
            Detalhe = $"divCompetenciaId={id}; nome={comp.Nome}",
        });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return true;
    }
```

- [ ] **Step 5: Wire up schema in `Program.cs`**

In `Program.cs`, after line 158 (`await SchemaFolha.GarantirAsync(db);`), add:

```csharp
    await SchemaDivergencia.GarantirAsync(db);
```

- [ ] **Step 6: Run build to verify compilation**

Run: `dotnet build HePainel.sln --nologo`
Expected: Build succeeded with 0 errors.

- [ ] **Step 7: Run existing tests to confirm no regressions**

Run: `dotnet test HePainel.sln --nologo`
Expected: All existing tests pass.

- [ ] **Step 8: Commit**

```bash
git add src/He.App/Domain/DivergenciaModelos.cs src/He.App/Data/SchemaDivergencia.cs src/He.App/Data/AppDbContext.cs src/He.App/Data/HeStore.cs src/He.App/Program.cs
git commit -m "feat(divergencias): modelo de dados, schema e store"
```

---

### Task 2: Importador de divergências

**Files:**
- Create: `src/He.App/Domain/DivergenciaImportador.cs`
- Create: `tests/He.App.Tests/Domain/DivergenciaImportadorTests.cs`
- Modify: `tests/He.App.Tests/XlsxBuilder.cs`

**Interfaces:**
- Consumes: `DivergenciaImportResult`, `DivergenciaDados`, `DivergenciaLancamentoDados` (from Task 1)
- Consumes: `Texto.Norm(string)` (existing)
- Produces: `DivergenciaImportador.Importar(Stream xlsx) → DivergenciaImportResult`

- [ ] **Step 1: Add `ComDivergencias()` helper to `XlsxBuilder.cs`**

Add a new method after `ComBaseGestor` (line 66):

```csharp
    public XlsxBuilder ComDivergencias(string[] cabecalho, params object?[][] linhas)
    {
        var ws = _wb.AddWorksheet("GERAL");
        for (int c = 0; c < cabecalho.Length; c++) ws.Cell(1, c + 1).Value = cabecalho[c];
        int r = 2;
        foreach (var l in linhas)
        {
            for (int c = 0; c < l.Length; c++)
            {
                var v = l[c];
                if (v is null) continue;
                if (v is string s) ws.Cell(r, c + 1).Value = s;
                else if (v is double d) ws.Cell(r, c + 1).Value = d;
                else if (v is int i) ws.Cell(r, c + 1).Value = i;
                else if (v is decimal m) ws.Cell(r, c + 1).Value = (double)m;
            }
            r++;
        }
        return this;
    }
```

- [ ] **Step 2: Write failing tests in `DivergenciaImportadorTests.cs`**

Create `tests/He.App.Tests/Domain/DivergenciaImportadorTests.cs`:

```csharp
using He.App.Domain;

namespace He.App.Tests.Domain;

public class DivergenciaImportadorTests
{
    private static string[] CabecalhoPadrao => new[]
    {
        "CHAPA", "NOME", "SECAO", "FUNCAO", "PERIODO", "HORÁRIO", "TURNO",
        "INTERVALO", "SUPERVISÃO", "GERÊNCIA", "DIA_SEMANA", "DATA",
        "BATIDA1", "BATIDA2", "BATIDA3", "BATIDA4", "HTRAB",
        "EXTRA EXECUTADAS (ACIMA DE 2HRS)", "INTRAJORNADA", "INTERJORNADA",
        "IGUAL OU SUPERIOR A 7 DIAS CONSECUTIVOS TRAB - SEM FOLGA", "BATIDAS INCLUIDAS",
    };

    [Fact]
    public void ImportaLancamentosComTodosOsTiposDeDivergencia()
    {
        using var ms = new XlsxBuilder().ComDivergencias(CabecalhoPadrao,
            new object?[] { "024488", "ADANIRA FONSECA BRAGA", "SEAGC - SEÇÃO A", "ENFERMEIRO",
                "20/08/2026 à 19/09/2026", "19:00|23:00|01:00|07:00", "NOTURNO",
                "02:00", "ALEX SUPERVISOR", "ALLINE GERENTE", "Quarta-Feira", "17/09/2026",
                "19:05", "23:02", null, null, "08:00",
                "09:39", "00:15", null, null, 2 }
        ).Gerar();

        var res = DivergenciaImportador.Importar(ms);

        Assert.False(res.Abortar);
        Assert.Empty(res.Erros);
        Assert.Equal("Setembro/2026", res.Dados.Nome);
        Assert.Equal(new DateOnly(2026, 8, 20), res.Dados.PeriodoInicio);
        Assert.Equal(new DateOnly(2026, 9, 19), res.Dados.PeriodoFim);
        Assert.Single(res.Dados.Lancamentos);

        var l = res.Dados.Lancamentos[0];
        Assert.Equal("024488", l.Chapa);
        Assert.Equal("ADANIRA FONSECA BRAGA", l.Nome);
        Assert.Equal("SEAGC - SEÇÃO A", l.Secao);
        Assert.Equal("NOTURNO", l.Turno);
        Assert.Equal("09:39", l.ExtraAcima2h);
        Assert.Equal("00:15", l.Intrajornada);
        Assert.Null(l.Interjornada);
        Assert.Null(l.Dias7SemFolga);
        Assert.Equal(2, l.BatidasIncluidas);
    }

    [Fact]
    public void AbortaQuandoAbaGeralAusente()
    {
        using var ms = new XlsxBuilder().ComMapa(("SEC", "SUP", "GER", "DIR")).Gerar();

        var res = DivergenciaImportador.Importar(ms);

        Assert.True(res.Abortar);
        Assert.Contains(res.Erros, e => e.Contains("GERAL") || e.Contains("cabeçalho"));
    }

    [Fact]
    public void AbortaQuandoPeriodoInvalido()
    {
        using var ms = new XlsxBuilder().ComDivergencias(CabecalhoPadrao,
            new object?[] { "001", "NOME", "SEC", "FUN",
                "FORMATO INVALIDO", "08:00|12:00", "DIURNO",
                "01:00", "SUP", "GER", "Segunda-Feira", "01/09/2026",
                null, null, null, null, "08:00",
                null, null, null, null, null }
        ).Gerar();

        var res = DivergenciaImportador.Importar(ms);

        Assert.True(res.Abortar);
        Assert.Contains(res.Erros, e => e.Contains("período") || e.Contains("Periodo"));
    }
}
```

- [ ] **Step 3: Run tests to verify they fail**

Run: `dotnet test HePainel.sln --nologo --filter "FullyQualifiedName~DivergenciaImportador"`
Expected: All 3 tests FAIL (class `DivergenciaImportador` not found).

- [ ] **Step 4: Create `DivergenciaImportador.cs`**

Create `src/He.App/Domain/DivergenciaImportador.cs`:

```csharp
using System.Globalization;
using System.Text.RegularExpressions;
using ClosedXML.Excel;

namespace He.App.Domain;

public static class DivergenciaImportador
{
    private sealed class MapaColunas
    {
        public int LinhaCabecalho;
        public int Chapa = -1, Nome = -1, Secao = -1, Funcao = -1, Periodo = -1;
        public int Horario = -1, Turno = -1, Intervalo = -1;
        public int Supervisao = -1, Gerencia = -1;
        public int DiaSemana = -1, Data = -1;
        public int Batida1 = -1, Batida2 = -1, Batida3 = -1, Batida4 = -1;
        public int HTrab = -1;
        public int Extra2h = -1, Intra = -1, Inter = -1, Dias7 = -1, Batidas = -1;
    }

    private static readonly string[] FormatosData =
    {
        "dd/MM/yyyy", "d/M/yyyy", "dd/MM/yyyy HH:mm", "dd/MM/yyyy HH:mm:ss",
    };

    private static readonly string[] MesesPtBr =
    {
        "Janeiro", "Fevereiro", "Março", "Abril", "Maio", "Junho",
        "Julho", "Agosto", "Setembro", "Outubro", "Novembro", "Dezembro",
    };

    public static DivergenciaImportResult Importar(Stream xlsx)
    {
        var res = new DivergenciaImportResult();
        using var wb = new XLWorkbook(xlsx);

        var (ws, mapa) = LocalizarAba(wb);
        if (ws == null || mapa == null)
        {
            res.Erros.Add("Aba com cabeçalhos de divergência não encontrada (GERAL com CHAPA + EXTRA EXECUTADAS + INTRAJORNADA).");
            res.Abortar = true;
            return res;
        }

        string? periodoRaw = null;
        foreach (var linha in ws.RowsUsed().Skip(mapa.LinhaCabecalho))
        {
            if (mapa.Periodo > 0 && periodoRaw == null)
            {
                var p = TextoDe(linha.Cell(mapa.Periodo));
                if (p.Length > 0) periodoRaw = p;
            }

            var chapa = TextoDe(linha.Cell(mapa.Chapa));
            var nome = TextoDe(linha.Cell(mapa.Nome));
            var secao = mapa.Secao > 0 ? TextoDe(linha.Cell(mapa.Secao)) : "";
            if (chapa == "" && nome == "" && secao == "") continue;
            if (Texto.Norm(chapa) == "TOTAL" || Texto.Norm(nome) == "TOTAL") continue;

            if (!LerData(linha.Cell(mapa.Data), out var data))
            {
                res.Erros.Add($"Linha {linha.RowNumber()}: data inválida.");
                continue;
            }

            var extra2h = mapa.Extra2h > 0 ? NullSeVazio(TextoDe(linha.Cell(mapa.Extra2h))) : null;
            var intra = mapa.Intra > 0 ? NullSeVazio(TextoDe(linha.Cell(mapa.Intra))) : null;
            var inter = mapa.Inter > 0 ? NullSeVazio(TextoDe(linha.Cell(mapa.Inter))) : null;
            var dias7 = mapa.Dias7 > 0 ? NullSeVazio(TextoDe(linha.Cell(mapa.Dias7))) : null;
            int? batidas = mapa.Batidas > 0 ? IntOuNull(linha.Cell(mapa.Batidas)) : null;

            res.Dados.Lancamentos.Add(new DivergenciaLancamentoDados
            {
                Chapa = chapa,
                Nome = nome,
                Secao = secao,
                Funcao = mapa.Funcao > 0 ? TextoDe(linha.Cell(mapa.Funcao)) : "",
                Horario = mapa.Horario > 0 ? TextoDe(linha.Cell(mapa.Horario)) : "",
                Turno = mapa.Turno > 0 ? TextoDe(linha.Cell(mapa.Turno)) : "",
                Intervalo = mapa.Intervalo > 0 ? TextoDe(linha.Cell(mapa.Intervalo)) : "",
                Supervisao = mapa.Supervisao > 0 ? TextoDe(linha.Cell(mapa.Supervisao)) : "",
                Gerencia = mapa.Gerencia > 0 ? TextoDe(linha.Cell(mapa.Gerencia)) : "",
                DiaSemana = mapa.DiaSemana > 0 ? TextoDe(linha.Cell(mapa.DiaSemana)) : "",
                Data = data,
                Batida1 = mapa.Batida1 > 0 ? NullSeVazio(TextoDe(linha.Cell(mapa.Batida1))) : null,
                Batida2 = mapa.Batida2 > 0 ? NullSeVazio(TextoDe(linha.Cell(mapa.Batida2))) : null,
                Batida3 = mapa.Batida3 > 0 ? NullSeVazio(TextoDe(linha.Cell(mapa.Batida3))) : null,
                Batida4 = mapa.Batida4 > 0 ? NullSeVazio(TextoDe(linha.Cell(mapa.Batida4))) : null,
                HTrab = mapa.HTrab > 0 ? NullSeVazio(TextoDe(linha.Cell(mapa.HTrab))) : null,
                ExtraAcima2h = extra2h,
                Intrajornada = intra,
                Interjornada = inter,
                Dias7SemFolga = dias7,
                BatidasIncluidas = batidas,
            });
        }

        if (!ParsePeriodo(periodoRaw, out var inicio, out var fim, out var nomeMes))
        {
            res.Erros.Add($"Período não determinado (coluna PERIODO ausente ou formato inesperado: '{periodoRaw ?? ""}').");
            res.Abortar = true;
            return res;
        }
        res.Dados.Nome = nomeMes;
        res.Dados.PeriodoInicio = inicio;
        res.Dados.PeriodoFim = fim;

        if (res.Dados.Lancamentos.Count == 0)
            res.Erros.Add("Nenhum lançamento válido encontrado na planilha de divergências.");

        return res;
    }

    private static (IXLWorksheet? ws, MapaColunas? mapa) LocalizarAba(XLWorkbook wb)
    {
        foreach (var ws in wb.Worksheets)
        {
            var n = Texto.Norm(ws.Name);
            if (n != "GERAL" && !n.Contains("GERAL")) continue;
            var mapa = MapearCabecalho(ws);
            if (mapa != null) return (ws, mapa);
        }
        foreach (var ws in wb.Worksheets)
        {
            var mapa = MapearCabecalho(ws);
            if (mapa != null) return (ws, mapa);
        }
        return (null, null);
    }

    private static MapaColunas? MapearCabecalho(IXLWorksheet ws)
    {
        foreach (var r in ws.RowsUsed().Take(5))
        {
            var m = new MapaColunas { LinhaCabecalho = r.RowNumber() };
            foreach (var c in r.CellsUsed())
            {
                var n = Texto.Norm(TextoDe(c));
                if (n == "") continue;
                if (m.Chapa < 0 && n == "CHAPA") m.Chapa = c.Address.ColumnNumber;
                else if (m.Nome < 0 && n == "NOME") m.Nome = c.Address.ColumnNumber;
                else if (m.Secao < 0 && n.StartsWith("SECAO")) m.Secao = c.Address.ColumnNumber;
                else if (m.Funcao < 0 && n.StartsWith("FUNCAO")) m.Funcao = c.Address.ColumnNumber;
                else if (m.Periodo < 0 && n == "PERIODO") m.Periodo = c.Address.ColumnNumber;
                else if (m.Horario < 0 && n.StartsWith("HORARIO")) m.Horario = c.Address.ColumnNumber;
                else if (m.Turno < 0 && n == "TURNO") m.Turno = c.Address.ColumnNumber;
                else if (m.Intervalo < 0 && n == "INTERVALO") m.Intervalo = c.Address.ColumnNumber;
                else if (m.Supervisao < 0 && n.Contains("SUPERVISAO")) m.Supervisao = c.Address.ColumnNumber;
                else if (m.Gerencia < 0 && n.Contains("GERENCIA")) m.Gerencia = c.Address.ColumnNumber;
                else if (m.DiaSemana < 0 && n.Contains("DIA_SEMANA")) m.DiaSemana = c.Address.ColumnNumber;
                else if (m.Data < 0 && n == "DATA") m.Data = c.Address.ColumnNumber;
                else if (m.Batida1 < 0 && n == "BATIDA1") m.Batida1 = c.Address.ColumnNumber;
                else if (m.Batida2 < 0 && n == "BATIDA2") m.Batida2 = c.Address.ColumnNumber;
                else if (m.Batida3 < 0 && n == "BATIDA3") m.Batida3 = c.Address.ColumnNumber;
                else if (m.Batida4 < 0 && n == "BATIDA4") m.Batida4 = c.Address.ColumnNumber;
                else if (m.HTrab < 0 && n == "HTRAB") m.HTrab = c.Address.ColumnNumber;
                else if (m.Extra2h < 0 && n.Contains("EXTRA EXECUTADAS")) m.Extra2h = c.Address.ColumnNumber;
                else if (m.Intra < 0 && n == "INTRAJORNADA") m.Intra = c.Address.ColumnNumber;
                else if (m.Inter < 0 && n == "INTERJORNADA") m.Inter = c.Address.ColumnNumber;
                else if (m.Dias7 < 0 && n.Contains("7 DIAS")) m.Dias7 = c.Address.ColumnNumber;
                else if (m.Batidas < 0 && n.Contains("BATIDAS INCLUIDAS")) m.Batidas = c.Address.ColumnNumber;
            }
            if (m.Chapa > 0 && m.Data > 0 && (m.Extra2h > 0 || m.Intra > 0))
                return m;
        }
        return null;
    }

    internal static bool ParsePeriodo(string? raw, out DateOnly inicio, out DateOnly fim, out string nomeMes)
    {
        inicio = default; fim = default; nomeMes = "";
        if (string.IsNullOrWhiteSpace(raw)) return false;
        var match = Regex.Match(raw, @"(\d{1,2})/(\d{1,2})/(\d{4})\s*[àa]\s*(\d{1,2})/(\d{1,2})/(\d{4})");
        if (!match.Success) return false;
        try
        {
            inicio = new DateOnly(int.Parse(match.Groups[3].Value), int.Parse(match.Groups[2].Value), int.Parse(match.Groups[1].Value));
            fim = new DateOnly(int.Parse(match.Groups[6].Value), int.Parse(match.Groups[5].Value), int.Parse(match.Groups[4].Value));
            var mesFim = fim.Month;
            nomeMes = (mesFim >= 1 && mesFim <= 12 ? MesesPtBr[mesFim - 1] : mesFim.ToString()) + "/" + fim.Year;
            return true;
        }
        catch { return false; }
    }

    private static bool LerData(IXLCell c, out DateOnly data)
    {
        data = default;
        if (c.IsEmpty()) return false;
        try
        {
            switch (c.DataType)
            {
                case XLDataType.DateTime:
                    data = DateOnly.FromDateTime(c.GetDateTime());
                    return true;
                case XLDataType.Number:
                    var v = c.GetDouble();
                    if (v >= 1 && v < 80_000) { data = DateOnly.FromDateTime(DateTime.FromOADate(v)); return true; }
                    return false;
                case XLDataType.Text:
                    var s = c.GetString().Trim();
                    if (DateTime.TryParseExact(s, FormatosData, CultureInfo.GetCultureInfo("pt-BR"),
                            DateTimeStyles.None, out var dt))
                    { data = DateOnly.FromDateTime(dt); return true; }
                    return false;
                default: return false;
            }
        }
        catch { return false; }
    }

    private static int? IntOuNull(IXLCell c)
    {
        if (c.IsEmpty()) return null;
        try
        {
            if (c.DataType == XLDataType.Number) { var v = (int)Math.Round(c.GetDouble()); return v == 0 ? null : v; }
            if (c.DataType == XLDataType.Text && int.TryParse(c.GetString().Trim(), out var i)) return i == 0 ? null : i;
            return null;
        }
        catch { return null; }
    }

    private static string? NullSeVazio(string s) => s.Length == 0 ? null : s;

    private static string TextoDe(IXLCell c)
    {
        if (c.IsEmpty()) return "";
        try
        {
            return c.DataType switch
            {
                XLDataType.Text => c.GetString().Trim(),
                XLDataType.Number => c.GetDouble().ToString("0.###", CultureInfo.InvariantCulture),
                XLDataType.DateTime => c.GetDateTime().ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
                XLDataType.TimeSpan => c.GetTimeSpan().ToString(@"h\:mm", CultureInfo.InvariantCulture),
                _ => c.GetString().Trim(),
            };
        }
        catch { return ""; }
    }
}
```

- [ ] **Step 5: Run tests to verify they pass**

Run: `dotnet test HePainel.sln --nologo --filter "FullyQualifiedName~DivergenciaImportador"`
Expected: All 3 tests PASS.

- [ ] **Step 6: Run full test suite for regressions**

Run: `dotnet test HePainel.sln --nologo`
Expected: All tests pass.

- [ ] **Step 7: Commit**

```bash
git add src/He.App/Domain/DivergenciaImportador.cs tests/He.App.Tests/Domain/DivergenciaImportadorTests.cs tests/He.App.Tests/XlsxBuilder.cs
git commit -m "feat(divergencias): importador de planilha de divergências"
```

---

### Task 3: PlanilhaDetector (auto-detecção)

**Files:**
- Create: `src/He.App/Domain/PlanilhaDetector.cs`
- Create: `tests/He.App.Tests/Domain/PlanilhaDetectorTests.cs`

**Interfaces:**
- Consumes: `Texto.Norm(string)` (existing)
- Produces: `TipoPlanilha` enum (`Extras`, `Folha`, `Divergencias`, `Desconhecido`)
- Produces: `PlanilhaDetector.Detectar(Stream xlsx) → TipoPlanilha`

- [ ] **Step 1: Write failing tests in `PlanilhaDetectorTests.cs`**

Create `tests/He.App.Tests/Domain/PlanilhaDetectorTests.cs`:

```csharp
using He.App.Domain;

namespace He.App.Tests.Domain;

public class PlanilhaDetectorTests
{
    [Fact]
    public void DetectaExtras()
    {
        using var ms = new XlsxBuilder()
            .ComMapa(("SEC A", "SUP", "GER", "DIR"))
            .ComExtras(("001", "NOME", "FUN", "SEC A", "SUP", "GER", "DIR", "01/09/2026", "2.30"))
            .Gerar();

        Assert.Equal(TipoPlanilha.Extras, PlanilhaDetector.Detectar(ms));
    }

    [Fact]
    public void DetectaFolha()
    {
        string[] cab = { "CHAPA", "NOME", "Desc. Evento", "Ref. Evento", "Valor Evento Total" };
        using var ms = new XlsxBuilder().ComFolha(cab,
            new object?[] { "001", "NOME", "HORA EXTRA 60%", 10, 200.0 }
        ).Gerar();

        Assert.Equal(TipoPlanilha.Folha, PlanilhaDetector.Detectar(ms));
    }

    [Fact]
    public void DetectaDivergencias()
    {
        string[] cab = { "CHAPA", "NOME", "SECAO", "DATA", "EXTRA EXECUTADAS (ACIMA DE 2HRS)", "INTRAJORNADA", "INTERJORNADA" };
        using var ms = new XlsxBuilder().ComDivergencias(cab,
            new object?[] { "001", "NOME", "SEC", "01/09/2026", "03:00", null, null }
        ).Gerar();

        Assert.Equal(TipoPlanilha.Divergencias, PlanilhaDetector.Detectar(ms));
    }

    [Fact]
    public void RetornaDesconhecidoParaArquivoGenerico()
    {
        using var ms = new XlsxBuilder().ComFolha(new[] { "COL1", "COL2" },
            new object?[] { "a", "b" }
        ).Gerar();

        Assert.Equal(TipoPlanilha.Desconhecido, PlanilhaDetector.Detectar(ms));
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test HePainel.sln --nologo --filter "FullyQualifiedName~PlanilhaDetector"`
Expected: FAIL (type `PlanilhaDetector` not found).

- [ ] **Step 3: Create `PlanilhaDetector.cs`**

Create `src/He.App/Domain/PlanilhaDetector.cs`:

```csharp
using ClosedXML.Excel;

namespace He.App.Domain;

public enum TipoPlanilha { Extras, Folha, Divergencias, Desconhecido }

public static class PlanilhaDetector
{
    public static TipoPlanilha Detectar(Stream xlsx)
    {
        xlsx.Position = 0;
        using var wb = new XLWorkbook(xlsx);

        if (wb.TryGetWorksheet("GESTORES POR SEÇÃO", out _) && wb.TryGetWorksheet("EXTRAS", out _))
            return TipoPlanilha.Extras;

        bool temDescEvento = false, temValorEvento = false;
        bool temExtra = false, temIntra = false, temInter = false;

        foreach (var ws in wb.Worksheets)
        {
            foreach (var r in ws.RowsUsed().Take(5))
            {
                foreach (var c in r.CellsUsed())
                {
                    var n = Texto.Norm(c.GetFormattedString());
                    if (n.StartsWith("DESC") && n.Contains("EVENTO")) temDescEvento = true;
                    if (n.Contains("VALOR") && n.Contains("EVENTO")) temValorEvento = true;
                    if (n.Contains("EXTRA EXECUTADAS")) temExtra = true;
                    if (n == "INTRAJORNADA") temIntra = true;
                    if (n == "INTERJORNADA") temInter = true;
                }
            }
        }

        if (temExtra && temIntra && temInter) return TipoPlanilha.Divergencias;
        if (temDescEvento && temValorEvento) return TipoPlanilha.Folha;
        if (temExtra && (temIntra || temInter)) return TipoPlanilha.Divergencias;

        return TipoPlanilha.Desconhecido;
    }
}
```

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test HePainel.sln --nologo --filter "FullyQualifiedName~PlanilhaDetector"`
Expected: All 4 tests PASS.

- [ ] **Step 5: Commit**

```bash
git add src/He.App/Domain/PlanilhaDetector.cs tests/He.App.Tests/Domain/PlanilhaDetectorTests.cs
git commit -m "feat(divergencias): auto-detecção de tipo de planilha"
```

---

### Task 4: Service layer + endpoints de importação (individual + unificado)

**Files:**
- Create: `src/He.App/Services/DivergenciaImportacaoService.cs`
- Modify: `src/He.App/Api/AdminEndpoints.cs`
- Modify: `src/He.App/Program.cs:99-101`
- Modify: `tests/He.App.Tests/Api/AdminApiTests.cs`

**Interfaces:**
- Consumes: `DivergenciaImportador.Importar(Stream)` (Task 2)
- Consumes: `PlanilhaDetector.Detectar(Stream)` (Task 3)
- Consumes: `HeStore.SubstituirDivergenciaAsync(...)`, `HeStore.AtivaAsync()` (Task 1)
- Consumes: `ImportacaoService.ImportarAsync(...)`, `FolhaImportacaoService.ImportarAsync(...)` (existing)
- Produces: `DivergenciaImportacaoService.ImportarAsync(Stream, int competenciaId, string usuario) → Task<DivergenciaImportacaoResultadoDto>`
- Produces: `POST /api/admin/divergencias/import` — individual divergências import
- Produces: `POST /api/admin/import-unificado` — unified import (1-3 files)
- Produces: `GET /api/admin/divergencias/competencias` — list divergência competências
- Produces: `DELETE /api/admin/divergencias/competencias/{id}` — delete divergência competência

- [ ] **Step 1: Create `DivergenciaImportacaoService.cs`**

Create `src/He.App/Services/DivergenciaImportacaoService.cs`:

```csharp
using He.App.Data;
using He.App.Domain;

namespace He.App.Services;

public sealed class DivergenciaImportacaoResultadoDto
{
    public bool Sucesso { get; set; }
    public int DivergenciaCompetenciaId { get; set; }
    public string Competencia { get; set; } = "";
    public int Lancamentos { get; set; }
    public int Colaboradores { get; set; }
    public List<string> Erros { get; set; } = new();
    public List<string> Avisos { get; set; } = new();
    public string? Erro { get; set; }
}

public sealed class DivergenciaImportacaoService(HeStore store)
{
    public async Task<DivergenciaImportacaoResultadoDto> ImportarAsync(Stream arquivo, int competenciaId, string usuario)
    {
        var res = new DivergenciaImportacaoResultadoDto();

        DivergenciaImportResult importado;
        try
        {
            importado = DivergenciaImportador.Importar(arquivo);
        }
        catch
        {
            res.Erro = "Arquivo inválido ou corrompido.";
            return res;
        }

        res.Erros = importado.Erros;
        res.Avisos = importado.Avisos;
        if (importado.Abortar)
        {
            res.Erro = "Estrutura da planilha inválida.";
            return res;
        }

        try
        {
            res.DivergenciaCompetenciaId = await store.SubstituirDivergenciaAsync(importado.Dados, competenciaId, usuario);
        }
        catch
        {
            res.Erro = "Não foi possível gravar a competência de divergências.";
            return res;
        }

        res.Competencia = importado.Dados.Nome;
        res.Lancamentos = importado.Dados.Lancamentos.Count;
        res.Colaboradores = importado.Dados.Lancamentos
            .Select(l => l.Chapa).Where(c => c.Length > 0).Distinct(StringComparer.Ordinal).Count();
        res.Sucesso = true;
        return res;
    }
}
```

- [ ] **Step 2: Register service in `Program.cs`**

After line 100 (`builder.Services.AddScoped<FolhaImportacaoService>();`), add:

```csharp
builder.Services.AddScoped<DivergenciaImportacaoService>();
```

- [ ] **Step 3: Add divergências import endpoints to `AdminEndpoints.cs`**

Add inside the `Map` method, after the folha delete endpoint (after line 276), and before the `/api/admin/evolucao` route:

```csharp
        admin.MapPost("/divergencias/import", async (HttpContext ctx, IAntiforgery af,
                DivergenciaImportacaoService imp, HeStore store, ICurrentUser cu) =>
        {
            try { await af.ValidateRequestAsync(ctx); }
            catch (AntiforgeryValidationException)
            {
                return Results.Json(new { erro = "Token antiforgery ausente ou inválido." }, statusCode: 400);
            }

            IFormCollection form;
            try { form = await ctx.Request.ReadFormAsync(); }
            catch { return Results.Json(new { erro = "Multipart/form-data inválido." }, statusCode: 400); }

            var arquivo = form.Files.GetFile("arquivo");
            if (arquivo is null || arquivo.Length == 0)
                return Results.Json(new { erro = "Anexe o arquivo .xlsx no campo 'arquivo'." }, statusCode: 400);

            var ativa = await store.AtivaAsync();
            if (ativa is null)
                return Results.Json(new { erro = "Nenhuma competência ativa. Importe primeiro a planilha de extras." }, statusCode: 400);

            using var stream = arquivo.OpenReadStream();
            var res = await imp.ImportarAsync(stream, ativa.Id, cu.Sam);

            if (!res.Sucesso)
                return Results.Json(new { erro = res.Erro ?? "Falha na importação.", erros = res.Erros }, statusCode: 400);

            return Results.Ok(new
            {
                divergenciaCompetenciaId = res.DivergenciaCompetenciaId,
                competencia = res.Competencia,
                lancamentos = res.Lancamentos,
                colaboradores = res.Colaboradores,
                erros = res.Erros,
                avisos = res.Avisos,
            });
        });

        admin.MapGet("/divergencias/competencias", async (HttpContext ctx, HeStore store) =>
        {
            ctx.Response.Headers.CacheControl = "no-store";
            var lista = await store.ListarDivergenciaCompetenciasAsync();
            return Results.Ok(lista.Select(c => new { c.Id, c.Nome, c.PeriodoInicio, c.PeriodoFim, c.ImportadaEm, c.CompetenciaId }));
        });

        admin.MapDelete("/divergencias/competencias/{id:int}", async (int id, HttpContext ctx, IAntiforgery af,
                HeStore store, ICurrentUser cu) =>
        {
            try { await af.ValidateRequestAsync(ctx); }
            catch (AntiforgeryValidationException)
            {
                return Results.Json(new { erro = "Token antiforgery ausente ou inválido." }, statusCode: 400);
            }
            var ok = await store.ExcluirDivergenciaCompetenciaAsync(id, cu.Sam);
            return ok ? Results.NoContent() : Results.NotFound();
        });

        admin.MapPost("/import-unificado", async (HttpContext ctx, IAntiforgery af,
                ImportacaoService impExtras, FolhaImportacaoService impFolha,
                DivergenciaImportacaoService impDiv, HeStore store, ICurrentUser cu) =>
        {
            try { await af.ValidateRequestAsync(ctx); }
            catch (AntiforgeryValidationException)
            {
                return Results.Json(new { erro = "Token antiforgery ausente ou inválido." }, statusCode: 400);
            }

            IFormCollection form;
            try { form = await ctx.Request.ReadFormAsync(); }
            catch { return Results.Json(new { erro = "Multipart/form-data inválido." }, statusCode: 400); }

            var nome = form["nome"].ToString().Trim();
            var inicio = form["inicio"].ToString();
            var fim = form["fim"].ToString();
            var competencia = form["competencia"].ToString();

            var arquivos = form.Files.GetFiles("arquivos");
            if (arquivos.Count == 0)
                return Results.Json(new { erro = "Nenhum arquivo enviado." }, statusCode: 400);
            if (arquivos.Count > 3)
                return Results.Json(new { erro = "Máximo de 3 arquivos permitidos." }, statusCode: 400);

            var resultados = new List<object>();
            var tiposEncontrados = new HashSet<TipoPlanilha>();

            foreach (var arq in arquivos)
            {
                using var ms = new MemoryStream();
                await arq.CopyToAsync(ms);
                ms.Position = 0;

                TipoPlanilha tipo;
                try { tipo = PlanilhaDetector.Detectar(ms); ms.Position = 0; }
                catch { resultados.Add(new { arquivo = arq.FileName, tipo = "Erro", erro = "Arquivo corrompido." }); continue; }

                if (tipo == TipoPlanilha.Desconhecido)
                {
                    resultados.Add(new { arquivo = arq.FileName, tipo = "Desconhecido", erro = "Tipo não reconhecido." });
                    continue;
                }

                if (tiposEncontrados.Contains(tipo))
                {
                    resultados.Add(new { arquivo = arq.FileName, tipo = tipo.ToString(), erro = $"Tipo duplicado ({tipo})." });
                    continue;
                }
                tiposEncontrados.Add(tipo);

                switch (tipo)
                {
                    case TipoPlanilha.Extras:
                        if (nome.Length == 0)
                        {
                            resultados.Add(new { arquivo = arq.FileName, tipo = "Extras", erro = "Campo 'nome' é obrigatório para planilha de extras." });
                            break;
                        }
                        if (!TentarData(inicio, out var ini) || !TentarData(fim, out var f))
                        {
                            resultados.Add(new { arquivo = arq.FileName, tipo = "Extras", erro = "Datas 'inicio'/'fim' inválidas." });
                            break;
                        }
                        var rExtras = await impExtras.ImportarAsync(ms, nome, ini, f, cu.Sam);
                        resultados.Add(new { arquivo = arq.FileName, tipo = "Extras", sucesso = rExtras.Sucesso, lancamentos = rExtras.Lancamentos, secoes = rExtras.Secoes, erros = rExtras.Erros, avisos = rExtras.Avisos, erro = rExtras.Erro });
                        break;

                    case TipoPlanilha.Folha:
                        var rFolha = await impFolha.ImportarAsync(ms, string.IsNullOrWhiteSpace(competencia) ? null : competencia, cu.Sam);
                        resultados.Add(new { arquivo = arq.FileName, tipo = "Folha", sucesso = rFolha.Sucesso, lancamentos = rFolha.Lancamentos, colaboradores = rFolha.Colaboradores, erros = rFolha.Erros, avisos = rFolha.Avisos, erro = rFolha.Erro });
                        break;

                    case TipoPlanilha.Divergencias:
                        var ativa = await store.AtivaAsync();
                        if (ativa is null)
                        {
                            resultados.Add(new { arquivo = arq.FileName, tipo = "Divergências", erro = "Importe extras primeiro (necessária competência ativa)." });
                            break;
                        }
                        var rDiv = await impDiv.ImportarAsync(ms, ativa.Id, cu.Sam);
                        resultados.Add(new { arquivo = arq.FileName, tipo = "Divergências", sucesso = rDiv.Sucesso, lancamentos = rDiv.Lancamentos, colaboradores = rDiv.Colaboradores, erros = rDiv.Erros, avisos = rDiv.Avisos, erro = rDiv.Erro });
                        break;
                }
            }

            return Results.Ok(new { resultados });
        });
```

The `TentarData` method already exists in `AdminEndpoints.cs` (line 425-432) — it is `private static` and accessible from within the same class.

- [ ] **Step 4: Build and run tests**

Run: `dotnet build HePainel.sln --nologo`
Run: `dotnet test HePainel.sln --nologo`
Expected: Build succeeds, all existing tests pass.

- [ ] **Step 5: Commit**

```bash
git add src/He.App/Services/DivergenciaImportacaoService.cs src/He.App/Api/AdminEndpoints.cs src/He.App/Program.cs
git commit -m "feat(divergencias): service layer + endpoints de importação individual e unificado"
```

---

### Task 5: Endpoint GET /api/divergencias

**Files:**
- Modify: `src/He.App/Api/PainelEndpoints.cs`

**Interfaces:**
- Consumes: `HeStore.AtivaAsync()`, `HeStore.DivergenciaDaCompetenciaAsync(int)`, `HeStore.DivergenciaLancamentosDe(int)` (Task 1)
- Consumes: `HeStore.SecoesDa(int)`, `HeStore.PorSidAsync(string)` (existing)
- Consumes: `EscopoService.SecoesDe(...)`, `Texto.Norm(string)` (existing)
- Produces: `GET /api/divergencias?competenciaId=X` — compact payload with people, rows, secs, gers, sups, funs

- [ ] **Step 1: Add the endpoint in `PainelEndpoints.cs`**

Add inside the `Map` method, after the `/api/evolucao` redirect (after line 142, before the `/api/audit` endpoint):

```csharp
        app.MapGet("/api/divergencias", async (int? competenciaId, ICurrentUser cu, HeStore store,
                IAuthorizationService authz, HttpContext ctx) =>
            {
                ctx.Response.Headers.CacheControl = "no-store";

                var ativa = competenciaId is null
                    ? await store.AtivaAsync()
                    : await store.PorIdAsync(competenciaId.Value);
                if (ativa is null)
                    return Results.Json(new { motivo = "semCompetencia" }, statusCode: 404);

                var divComp = await store.DivergenciaDaCompetenciaAsync(ativa.Id);
                if (divComp is null)
                    return Results.Json(new { motivo = "semDivergencias" }, statusCode: 404);

                var ehAuditor = (await authz.AuthorizeAsync(ctx.User, "Auditor")).Succeeded;
                var vinculo = ehAuditor ? null : await store.PorSidAsync(cu.Sid);
                if (!ehAuditor && vinculo is null)
                    return Results.Json(new { motivo = "semVinculo" }, statusCode: 403);

                var todas = await store.SecoesDa(ativa.Id).ToListAsync();
                var dados = todas.Select(SecaoDadosDe).ToList();

                HashSet<string> normVisiveis;
                string? rotulo = null;
                if (ehAuditor)
                {
                    normVisiveis = dados.Select(s => s.NormDescricao).ToHashSet(StringComparer.Ordinal);
                }
                else
                {
                    normVisiveis = EscopoService.SecoesDe(dados, vinculo!.NormNome);
                    rotulo = RotuloDe(dados, vinculo.NormNome);
                }

                var lancs = await store.DivergenciaLancamentosDe(divComp.Id).ToListAsync();
                if (!ehAuditor)
                    lancs = lancs.Where(l => normVisiveis.Contains(l.NormSecao)).ToList();

                return MontarDivergenciaPayload(divComp, lancs, rotulo, ehAuditor, normVisiveis);
            });
```

- [ ] **Step 2: Add `MontarDivergenciaPayload` helper method**

Add as a private static method in `PainelEndpoints.cs`, after `MontarPayload` (after line 260):

```csharp
    private static object MontarDivergenciaPayload(DivergenciaCompetencia comp, List<DivergenciaLancamento> lancs,
        string? rotulo, bool ehAuditor, HashSet<string> secoes)
    {
        var secList = lancs.Select(l => l.Secao).Where(s => s.Length > 0).Distinct(StringComparer.Ordinal).Order().ToList();
        var gerList = lancs.Select(l => l.Gerencia).Where(s => s.Length > 0).Distinct(StringComparer.Ordinal).Order().ToList();
        var supList = lancs.Select(l => l.Supervisao).Where(s => s.Length > 0).Distinct(StringComparer.Ordinal).Order().ToList();
        var funList = lancs.Select(l => l.Funcao).Where(s => s.Length > 0).Distinct(StringComparer.Ordinal).Order().ToList();

        var secIdx = secList.Select((s, i) => (s, i)).ToDictionary(x => x.s, x => x.i, StringComparer.Ordinal);
        var gerIdx = gerList.Select((s, i) => (s, i)).ToDictionary(x => x.s, x => x.i, StringComparer.Ordinal);
        var supIdx = supList.Select((s, i) => (s, i)).ToDictionary(x => x.s, x => x.i, StringComparer.Ordinal);
        var funIdx = funList.Select((s, i) => (s, i)).ToDictionary(x => x.s, x => x.i, StringComparer.Ordinal);

        var people = new Dictionary<string, object[]>();
        foreach (var g in lancs.GroupBy(l => l.Chapa, StringComparer.Ordinal))
        {
            var primeiro = g.First();
            people[g.Key] = new object[]
            {
                primeiro.Nome,
                secIdx.GetValueOrDefault(primeiro.Secao, -1),
                funIdx.GetValueOrDefault(primeiro.Funcao, -1),
                supIdx.GetValueOrDefault(primeiro.Supervisao, -1),
                gerIdx.GetValueOrDefault(primeiro.Gerencia, -1),
                primeiro.Turno,
                primeiro.Horario,
            };
        }

        var rows = new List<object[]>();
        foreach (var l in lancs.OrderBy(l => l.Chapa, StringComparer.Ordinal).ThenBy(l => l.Data))
        {
            if (l.ExtraAcima2h is { Length: > 0 })
                rows.Add(new object[] { 0, l.Chapa, l.Data.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), l.ExtraAcima2h });
            if (l.Intrajornada is { Length: > 0 })
                rows.Add(new object[] { 1, l.Chapa, l.Data.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), l.Intrajornada });
            if (l.Dias7SemFolga is { Length: > 0 })
                rows.Add(new object[] { 2, l.Chapa, l.Data.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), l.Dias7SemFolga });
            if (l.Interjornada is { Length: > 0 })
                rows.Add(new object[] { 3, l.Chapa, l.Data.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), l.Interjornada });
            if (l.BatidasIncluidas is > 0)
                rows.Add(new object[] { 4, l.Chapa, l.Data.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), l.BatidasIncluidas.Value.ToString() });
        }

        return new
        {
            competencia = new { comp.Nome, comp.PeriodoInicio, comp.PeriodoFim },
            scope = new { rotulo, secoes = secoes.Order().ToList(), ehAuditor },
            secs = secList,
            gers = gerList,
            sups = supList,
            funs = funList,
            people,
            rows,
        };
    }
```

- [ ] **Step 3: Build and test**

Run: `dotnet build HePainel.sln --nologo`
Run: `dotnet test HePainel.sln --nologo`
Expected: Build succeeds, all tests pass.

- [ ] **Step 4: Commit**

```bash
git add src/He.App/Api/PainelEndpoints.cs
git commit -m "feat(divergencias): endpoint GET /api/divergencias com escopo auditor/gestor"
```

---

### Task 6: Frontend — HTML skeleton + CSS + painel.js wiring

**Files:**
- Modify: `src/He.App/wwwroot/painel.html`
- Modify: `src/He.App/wwwroot/painel.js`
- Modify: `src/He.App/wwwroot/painel.css`

**Interfaces:**
- Consumes: `window.DIV = { abrir() }` (produced by Task 7)
- Produces: tab p5 visible to auditor/gestor, `go('p5')` calls `window.DIV.abrir()`

- [ ] **Step 1: Add tab button and section to `painel.html`**

In `painel.html`, add the tab button after the Evolução Mensal button (after line 32, the `tab-p4` line):

```html
    <button id="tab-p5" data-pg="p5" role="tab" aria-selected="false" aria-controls="p5" hidden>Divergências</button>
```

Add the script tag before `painel.js` (after line 235, the `evolucao.js` script):

```html
<script src="divergencias.js" defer></script>
```

Add section p5 after section p4's closing `</section>` (after line 186):

```html
  <!-- PÁGINA 5 — Divergências de Jornadas; visível a auditores e gestores -->
  <section class="page" id="p5" role="tabpanel" aria-labelledby="tab-p5">
    <div class="card mb-4">
      <div class="seg-bar">
        <span class="seg-label">Turno</span>
        <div class="seg" role="group" aria-label="Filtro de turno">
          <button type="button" aria-pressed="true" data-v="">Todos</button>
          <button type="button" aria-pressed="false" data-v="DIURNO">Diurno</button>
          <button type="button" aria-pressed="false" data-v="NOTURNO">Noturno</button>
        </div>
      </div>
    </div>

    <div class="kpis kpis-5" id="divKpis"></div>

    <div class="card mb-4" id="divGerCard">
      <h3>Por gerência</h3>
      <div class="hint">Clique para filtrar por gerência</div>
      <div class="rows" id="divGer"></div>
    </div>

    <div class="grid2">
      <div class="card"><h3>Evolução diária</h3><div class="hint">Ocorrências por dia do período</div><div class="evo-chart" id="divChartDia" role="img" aria-label="Gráfico de evolução diária de divergências"></div></div>
      <div class="card"><h3>Dia da semana</h3><div class="hint">Distribuição por dia da semana</div><div class="evo-chart" id="divChartDow" role="img" aria-label="Gráfico de divergências por dia da semana"></div></div>
    </div>

    <div class="card mb-4" id="divSupCard">
      <h3>Por supervisão</h3>
      <div class="hint">Top 12 supervisões</div>
      <div class="rows" id="divSup"></div>
    </div>

    <div class="card mb-4">
      <h3>Gerência × Divergência</h3>
      <div class="hint">Clique no cabeçalho de uma coluna para ordenar</div>
      <div class="scrollx" tabindex="0" role="region" aria-label="Matriz gerência por tipo de divergência">
        <table class="matrix" id="divMatrix"></table>
      </div>
    </div>

    <div class="card">
      <div class="tbar">
        <input id="divQ" type="search" placeholder="Buscar por nome, chapa, gerência…" aria-label="Buscar colaborador" autocomplete="off">
        <span class="tcount" id="divTcount"></span>
      </div>
      <div class="scrollx" tabindex="0" role="region" aria-label="Colaboradores com divergências">
        <table>
          <caption class="sr-only">Colaboradores com divergências de jornada</caption>
          <thead><tr>
            <th scope="col" data-dk="n"><button type="button">Colaborador</button></th>
            <th scope="col" data-dk="g"><button type="button">Gerência</button></th>
            <th class="num" scope="col" data-dk="e"><button type="button">Extras&gt;2h</button></th>
            <th class="num" scope="col" data-dk="i"><button type="button">Intra</button></th>
            <th class="num" scope="col" data-dk="r"><button type="button">Inter</button></th>
            <th class="num" scope="col" data-dk="d"><button type="button">7dias</button></th>
            <th class="num" scope="col" data-dk="b"><button type="button">Batidas</button></th>
            <th class="num" scope="col" data-dk="t" aria-sort="descending"><button type="button">Total</button></th>
          </tr></thead>
          <tbody id="divTb"></tbody>
        </table>
      </div>
      <div class="pager"><span id="divPinfo"></span><button id="divPrev" type="button">‹ Anterior</button><button id="divNext" type="button">Próxima ›</button></div>
    </div>

    <div class="card hidden mb-4" id="divDetCard">
      <h3 id="divDetTitle">Detalhamento</h3>
      <div class="hint" id="divDetHint"></div>
      <div class="scrollx" tabindex="0" role="region" aria-label="Datas das divergências do colaborador">
        <table>
          <caption class="sr-only">Datas das divergências do colaborador selecionado</caption>
          <thead><tr>
            <th scope="col">Data</th>
            <th scope="col">Dia</th>
            <th scope="col">Tipo</th>
            <th scope="col">Valor</th>
          </tr></thead>
          <tbody id="divDetTb"></tbody>
        </table>
      </div>
    </div>
  </section>
```

- [ ] **Step 2: Wire up `painel.js`**

In `painel.js`, in the `pintarIdentidade` function (around line 54-56), after the `tab-p4` visibility block, add:

```js
  if (me.papel === 'auditor' || me.papel === 'gestor') {
    const tp5 = $('tab-p5');
    if (tp5) tp5.hidden = false;
  }
```

In the `go` function (around line 494), add after the `p4` check:

```js
  if (id === 'p5' && window.DIV) window.DIV.abrir();
```

In the `lerUrl` function (around line 542), extend the tab check:

```js
  if (a === 'p2' || a === 'p3' || a === 'p4' || a === 'p5') aba = a;
```

- [ ] **Step 3: Add CSS for `.seg`, `.matrix`, `.kpis-5`, and KPI color variants**

Append to `painel.css`:

```css
/* ---------- Segmented button (Turno filter) ---------- */
.seg-bar{display:flex;align-items:center;gap:var(--sp-3)}
.seg-label{font-size:var(--fs-label);font-weight:700;letter-spacing:.08em;text-transform:uppercase;color:var(--ink-3)}
.seg{display:inline-flex;border:1px solid var(--line);border-radius:var(--r-md);overflow:hidden}
.seg button{font:inherit;font-size:var(--fs-sm);font-weight:600;color:var(--teal);background:var(--surface);border:none;padding:8px 16px;cursor:pointer;min-height:36px;border-right:1px solid var(--line)}
.seg button:last-child{border-right:none}
.seg button:hover{background:var(--bar-soft)}
.seg button[aria-pressed="true"]{background:var(--teal);color:#fff}

/* ---------- KPIs 5-col grid ---------- */
.kpis-5{grid-template-columns:repeat(5,1fr)}
@media(max-width:980px){.kpis-5{grid-template-columns:repeat(3,1fr)}}
@media(max-width:560px){.kpis-5{grid-template-columns:1fr}}
.kpi[data-k]{cursor:pointer}
.kpi[data-k]::before{background:var(--k,var(--teal))}
.kpi[data-k]:hover{box-shadow:var(--e2)}
.kpi[data-k][aria-pressed="true"]{outline:2px solid var(--k,var(--teal));outline-offset:-2px}
.kpi .tip{font-size:.62rem;color:var(--ink-3);margin-top:2px;font-style:italic}

/* ---------- Matrix table (Gerência × Divergência) ---------- */
.matrix{border-collapse:collapse;width:100%}
.matrix th,.matrix td{padding:var(--sp-2) var(--sp-3);font-size:var(--fs-sm);border:1px solid var(--line-2);text-align:right;white-space:nowrap}
.matrix th{text-align:left;font-weight:700;font-size:.66rem;letter-spacing:.08em;text-transform:uppercase;color:var(--ink-3);cursor:pointer}
.matrix th:first-child{text-align:left;min-width:160px}
.matrix td:first-child{text-align:left;font-weight:500}
.matrix td.heat{background:color-mix(in oklch,var(--teal) calc(var(--h,0)*100%),var(--surface));color:var(--ink)}
.matrix tr:hover td{background:var(--surface-2)}
.matrix tr.matrix-click{cursor:pointer}
.matrix tfoot td{font-weight:700;border-top:2px solid var(--line)}
```

- [ ] **Step 4: Commit**

```bash
git add src/He.App/wwwroot/painel.html src/He.App/wwwroot/painel.js src/He.App/wwwroot/painel.css
git commit -m "feat(divergencias): HTML skeleton, tab wiring, CSS para seg/matrix/kpis"
```

---

### Task 7: Frontend — divergencias.js

**Files:**
- Create: `src/He.App/wwwroot/divergencias.js`

**Interfaces:**
- Consumes: `GET /api/divergencias?competenciaId=X` (Task 5)
- Consumes: Global `$()`, `esc()`, `fmtHM()`, `api()`, `go()` from `painel.js` — **NO**: `divergencias.js` is a self-contained IIFE like `evolucao.js` with its own `$()`, `api()`, etc.
- Produces: `window.DIV = { abrir() }`

- [ ] **Step 1: Create `divergencias.js`**

Create `src/He.App/wwwroot/divergencias.js`. This is the largest file in the plan. Follow the exact IIFE pattern of `evolucao.js`:

```javascript
/* Aba "Divergências de Jornadas" — ocorrências de CLT por tipo.
   Self-contained: define window.DIV consumido por painel.js (go('p5')). */
(function () {
  'use strict';

  const $ = id => document.getElementById(id);
  const esc = s => String(s ?? '').replace(/[&<>"']/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
  const INTL = new Intl.NumberFormat('pt-BR');

  const IND = [
    {k:'extras', nome:'Extras acima de 2h', unid:'ocorrências', cor:'#1e7a3c', tip:'CLT art. 59 — excesso habitual configura risco trabalhista'},
    {k:'intra',  nome:'Intrajornada',       unid:'ocorrências', cor:'#3b82c4', tip:'CLT art. 71 — intervalo mínimo de 1h para jornada >6h'},
    {k:'dias7',  nome:'7+ dias sem folga',  unid:'ocorrências', cor:'#1f4e79', tip:'CLT art. 67 — repouso semanal remunerado obrigatório'},
    {k:'inter',  nome:'Interjornada',       unid:'ocorrências', cor:'#7cb342', tip:'CLT art. 66 — mínimo 11h entre jornadas'},
    {k:'batidas',nome:'Batidas incluídas',  unid:'qtd batidas', cor:'#c9a000', tip:'Registro manual — requer verificação de conformidade'},
  ];

  async function api(url) {
    const r = await fetch(url, { credentials: 'same-origin' });
    if (r.status === 401) { location.href = 'login.html'; throw new Error('401'); }
    if (r.status === 403) { location.href = 'sem-acesso.html'; throw new Error('403'); }
    if (r.status === 404) return null;
    if (!r.ok) throw new Error(r.status);
    return r.json();
  }

  let D = null;
  let turno = '';
  let tipoSel = -1;
  let gerFiltro = '';
  let supFiltro = '';
  let colSel = '';
  let sortK = 't', sortAsc = false, pg = 0;
  const PER = 30;
  let carregando = false;
  const charts = {};

  function cssVar(n) { return getComputedStyle(document.documentElement).getPropertyValue(n).trim(); }
  function tema() {
    return {
      ink: cssVar('--ink') || '#13313A',
      ink3: cssVar('--ink-3') || '#5A7178',
      line: cssVar('--line') || '#DCE6E8',
      teal: cssVar('--bar') || '#0F6A7A',
    };
  }

  function chart(id) {
    const el = $(id);
    if (!el) return null;
    if (!charts[id]) charts[id] = echarts.init(el, null, { renderer: 'canvas' });
    return charts[id];
  }

  async function carregar() {
    if (carregando) return;
    carregando = true;
    try { D = await api('/api/divergencias'); } catch { D = null; }
    finally { carregando = false; }
    if (!D) {
      $('divKpis').innerHTML = '<div class="empty" style="grid-column:1/-1">Nenhuma divergência importada. A Auditoria pode importar em <a class="link" href="admin/import.html">Administração</a>.</div>';
      return;
    }
    render();
  }

  function rows() {
    if (!D) return [];
    let r = D.rows;
    if (turno) r = r.filter(x => {
      const p = D.people[x[1]];
      return p && p[5] === turno;
    });
    if (tipoSel >= 0) r = r.filter(x => x[0] === tipoSel);
    if (gerFiltro) r = r.filter(x => {
      const p = D.people[x[1]];
      return p && D.gers[p[4]] === gerFiltro;
    });
    if (supFiltro) r = r.filter(x => {
      const p = D.people[x[1]];
      return p && D.sups[p[3]] === supFiltro;
    });
    return r;
  }

  function render() {
    renderKpis();
    renderGer();
    renderCharts();
    renderSup();
    renderMatrix();
    renderTabela();
    renderDetalhe();
  }

  function renderKpis() {
    const todos = rows().length === (D ? D.rows : []).length ? D.rows : null;
    const base = turno ? D.rows.filter(x => { const p = D.people[x[1]]; return p && p[5] === turno; }) : D.rows;
    const el = $('divKpis');
    el.innerHTML = IND.map((ind, i) => {
      const cnt = base.filter(x => x[0] === i).length;
      const on = tipoSel === i;
      return '<div class="kpi" data-k="' + i + '" role="button" tabindex="0" aria-pressed="' + on + '" style="--k:' + ind.cor + '">' +
        '<div class="lbl">' + esc(ind.nome) + '</div>' +
        '<div class="val mono">' + INTL.format(cnt) + '</div>' +
        '<div class="sub">' + esc(ind.unid) + '</div>' +
        '<div class="tip" title="' + esc(ind.tip) + '">' + esc(ind.tip) + '</div>' +
        '</div>';
    }).join('');
    el.querySelectorAll('.kpi[data-k]').forEach(b => {
      b.addEventListener('click', () => {
        const idx = Number(b.dataset.k);
        tipoSel = tipoSel === idx ? -1 : idx;
        gerFiltro = ''; supFiltro = ''; colSel = ''; pg = 0;
        render();
      });
    });
  }

  function renderGer() {
    const r = rows();
    const m = new Map();
    r.forEach(x => {
      const p = D.people[x[1]];
      if (!p) return;
      const g = D.gers[p[4]] || '';
      if (g) m.set(g, (m.get(g) || 0) + 1);
    });
    const arr = [...m.entries()].sort((a, b) => b[1] - a[1]);
    const el = $('divGer');
    el.innerHTML = '';
    if (!arr.length) { el.innerHTML = '<div class="empty">Sem dados.</div>'; return; }
    const max = arr[0][1];
    arr.forEach(([k, v]) => {
      const b = document.createElement('button');
      b.type = 'button';
      b.className = 'brow' + (gerFiltro === k ? ' hot' : '');
      b.innerHTML = '<span class="nm" title="' + esc(k) + '">' + esc(k) + '</span>' +
        '<span class="tk"><i style="width:' + (v / max * 100).toFixed(1) + '%"></i></span>' +
        '<span class="hv mono">' + INTL.format(v) + '</span>';
      b.addEventListener('click', () => {
        gerFiltro = gerFiltro === k ? '' : k;
        supFiltro = ''; colSel = ''; pg = 0;
        render();
      });
      el.appendChild(b);
    });
  }

  function renderCharts() {
    if (typeof echarts === 'undefined') return;
    const t = tema();
    const r = rows();
    const cor = tipoSel >= 0 ? IND[tipoSel].cor : t.teal;

    // Evolução diária
    const porDia = new Map();
    r.forEach(x => { const d = x[2]; porDia.set(d, (porDia.get(d) || 0) + 1); });
    const dias = [...porDia.entries()].sort((a, b) => {
      const [da, ma] = a[0].split('/'), [db, mb] = b[0].split('/');
      return (ma + da).localeCompare(mb + db);
    });
    chart('divChartDia')?.setOption({
      color: [cor],
      textStyle: { fontFamily: "Archivo, 'Segoe UI', system-ui, sans-serif", color: t.ink },
      grid: { left: 8, right: 12, top: 16, bottom: 8, containLabel: true },
      tooltip: { trigger: 'axis' },
      xAxis: { type: 'category', data: dias.map(d => d[0]), axisLine: { lineStyle: { color: t.line } }, axisLabel: { fontSize: 10, rotate: 45 } },
      yAxis: { type: 'value', splitLine: { lineStyle: { color: t.line } } },
      series: [{ type: 'bar', data: dias.map(d => d[1]), itemStyle: { color: cor, borderRadius: [3, 3, 0, 0] } }],
    }, true);

    // Dia da semana
    const DOW_ORD = ['Segunda', 'Terça', 'Quarta', 'Quinta', 'Sexta', 'Sábado', 'Domingo'];
    const porDow = new Map();
    r.forEach(x => {
      const p = D.people[x[1]];
      if (!p) return;
      const lancs = D.rows.filter(z => z[1] === x[1] && z[2] === x[2]);
      if (lancs.length === 0) return;
    });
    // Rebuild from scratch using the lancamento-level DiaSemana if available
    // Since we don't have DiaSemana in rows, parse from date
    r.forEach(x => {
      const [dd, mm] = x[2].split('/');
      const comp = D.competencia;
      const y = comp ? String(comp.periodoInicio).slice(0, 4) : '2026';
      const dt = new Date(+y, +mm - 1, +dd);
      const dow = ['Domingo', 'Segunda', 'Terça', 'Quarta', 'Quinta', 'Sexta', 'Sábado'][dt.getDay()];
      porDow.set(dow, (porDow.get(dow) || 0) + 1);
    });
    const dowData = DOW_ORD.map(d => [d, porDow.get(d) || 0]);
    chart('divChartDow')?.setOption({
      color: [cor],
      textStyle: { fontFamily: "Archivo, 'Segoe UI', system-ui, sans-serif", color: t.ink },
      grid: { left: 8, right: 12, top: 16, bottom: 8, containLabel: true },
      tooltip: { trigger: 'axis' },
      xAxis: { type: 'category', data: dowData.map(d => d[0]), axisLine: { lineStyle: { color: t.line } } },
      yAxis: { type: 'value', splitLine: { lineStyle: { color: t.line } } },
      series: [{ type: 'bar', data: dowData.map(d => d[1]), itemStyle: { color: cor, borderRadius: [3, 3, 0, 0] } }],
    }, true);
  }

  function renderSup() {
    const r = rows();
    const m = new Map();
    r.forEach(x => {
      const p = D.people[x[1]];
      if (!p) return;
      const s = D.sups[p[3]] || '';
      if (s) m.set(s, (m.get(s) || 0) + 1);
    });
    const arr = [...m.entries()].sort((a, b) => b[1] - a[1]).slice(0, 12);
    const el = $('divSup');
    el.innerHTML = '';
    if (!arr.length) { el.innerHTML = '<div class="empty">Sem dados.</div>'; return; }
    const max = arr[0][1];
    arr.forEach(([k, v]) => {
      const b = document.createElement('button');
      b.type = 'button';
      b.className = 'brow' + (supFiltro === k ? ' hot' : '');
      b.innerHTML = '<span class="nm" title="' + esc(k) + '">' + esc(k) + '</span>' +
        '<span class="tk"><i style="width:' + (v / max * 100).toFixed(1) + '%"></i></span>' +
        '<span class="hv mono">' + INTL.format(v) + '</span>';
      b.addEventListener('click', () => {
        supFiltro = supFiltro === k ? '' : k;
        colSel = ''; pg = 0;
        render();
      });
      el.appendChild(b);
    });
  }

  function renderMatrix() {
    const r = turno ? D.rows.filter(x => { const p = D.people[x[1]]; return p && p[5] === turno; }) : D.rows;
    const m = new Map();
    r.forEach(x => {
      const p = D.people[x[1]];
      if (!p) return;
      const g = D.gers[p[4]] || '(sem gerência)';
      if (!m.has(g)) m.set(g, [0, 0, 0, 0, 0]);
      m.get(g)[x[0]]++;
    });
    const arr = [...m.entries()].map(([g, c]) => ({ g, c, t: c.reduce((a, b) => a + b, 0) }));
    arr.sort((a, b) => b.t - a.t);
    const maxT = arr.length ? Math.max(...arr.map(x => x.t)) : 1;

    const el = $('divMatrix');
    el.innerHTML =
      '<thead><tr><th>Gerência</th>' + IND.map(i => '<th>' + esc(i.nome) + '</th>').join('') + '<th>Total</th></tr></thead>' +
      '<tbody>' + arr.map(x => '<tr class="matrix-click" data-g="' + esc(x.g) + '">' +
        '<td>' + esc(x.g) + '</td>' +
        x.c.map((v, i) => '<td class="num heat" style="--h:' + (v / (maxT || 1)).toFixed(3) + '">' + INTL.format(v) + '</td>').join('') +
        '<td class="num mono"><strong>' + INTL.format(x.t) + '</strong></td>' +
      '</tr>').join('') + '</tbody>' +
      '<tfoot><tr><td>Total</td>' +
        IND.map((_, i) => '<td class="num">' + INTL.format(arr.reduce((a, x) => a + x.c[i], 0)) + '</td>').join('') +
        '<td class="num mono"><strong>' + INTL.format(arr.reduce((a, x) => a + x.t, 0)) + '</strong></td></tr></tfoot>';

    el.querySelectorAll('.matrix-click').forEach(tr => tr.addEventListener('click', () => {
      gerFiltro = tr.dataset.g || '';
      supFiltro = ''; colSel = ''; pg = 0;
      render();
    }));
  }

  function renderTabela() {
    const r = rows();
    const agg = new Map();
    r.forEach(x => {
      const chapa = x[1];
      if (!agg.has(chapa)) agg.set(chapa, [0, 0, 0, 0, 0]);
      agg.get(chapa)[x[0]]++;
    });
    let list = [...agg.entries()].map(([chapa, c]) => {
      const p = D.people[chapa];
      return {
        chapa,
        n: p ? p[0] : chapa,
        sec: p ? D.secs[p[1]] || '' : '',
        fun: p ? D.funs[p[2]] || '' : '',
        turno: p ? p[5] || '' : '',
        g: p ? D.gers[p[4]] || '' : '',
        s: p ? D.sups[p[3]] || '' : '',
        e: c[0], i: c[1], d: c[2], r: c[3], b: c[4],
        t: c.reduce((a, b) => a + b, 0),
      };
    });
    const q = ($('divQ')?.value || '').trim().toLowerCase();
    if (q) list = list.filter(x => (x.n + ' ' + x.chapa + ' ' + x.g + ' ' + x.s + ' ' + x.sec).toLowerCase().includes(q));
    list.sort((a, b) => {
      const A = a[sortK], B = b[sortK];
      return (typeof A === 'string' ? A.localeCompare(B) : A - B) * (sortAsc ? 1 : -1);
    });
    const pages = Math.max(1, Math.ceil(list.length / PER));
    pg = Math.min(pg, pages - 1);
    const slice = list.slice(pg * PER, pg * PER + PER);

    $('divTb').innerHTML = slice.map(x => '<tr class="row-click" data-c="' + esc(x.chapa) + '">' +
      '<td><strong>' + esc(x.n) + '</strong><br><span class="cell-sub">Chapa ' + esc(x.chapa) + ' · ' + esc(x.fun) + ' · ' + esc(x.sec) + (x.turno ? ' · ' + esc(x.turno) : '') + '</span></td>' +
      '<td>' + esc(x.g) + '<br><span class="cell-sub">' + esc(x.s) + '</span></td>' +
      '<td class="num mono">' + (x.e || '') + '</td>' +
      '<td class="num mono">' + (x.i || '') + '</td>' +
      '<td class="num mono">' + (x.r || '') + '</td>' +
      '<td class="num mono">' + (x.d || '') + '</td>' +
      '<td class="num mono">' + (x.b || '') + '</td>' +
      '<td class="num mono"><strong>' + INTL.format(x.t) + '</strong></td>' +
    '</tr>').join('') || '<tr><td colspan="8" class="empty">Nenhum colaborador encontrado.</td></tr>';

    $('divTcount').textContent = INTL.format(list.length) + ' colaboradores';
    $('divPinfo').textContent = 'Página ' + (pg + 1) + ' de ' + pages;
    $('divPrev').disabled = pg === 0;
    $('divNext').disabled = pg >= pages - 1;
  }

  function renderDetalhe() {
    const card = $('divDetCard');
    if (!colSel) { card.classList.add('hidden'); return; }
    card.classList.remove('hidden');
    const p = D.people[colSel];
    $('divDetTitle').textContent = 'Detalhamento — ' + (p ? p[0] : colSel);
    $('divDetHint').textContent = p
      ? 'Chapa ' + colSel + ' · ' + (D.secs[p[1]] || '') + ' · Turno ' + (p[5] || '—')
      : '';
    const r = (turno ? D.rows.filter(x => { const pp = D.people[x[1]]; return pp && pp[5] === turno; }) : D.rows)
      .filter(x => x[1] === colSel);
    $('divDetTb').innerHTML = r.map(x =>
      '<tr><td class="mono">' + esc(x[2]) + '</td>' +
      '<td>' + esc(IND[x[0]]?.nome || '?') + '</td>' +
      '<td>' + esc(x[3]) + '</td></tr>'
    ).join('') || '<tr><td colspan="3" class="empty">Sem ocorrências.</td></tr>';
  }

  // Event listeners
  document.addEventListener('click', e => {
    const seg = e.target.closest('#p5 .seg button');
    if (seg) {
      turno = seg.dataset.v;
      seg.parentNode.querySelectorAll('button').forEach(b => b.setAttribute('aria-pressed', String(b === seg)));
      tipoSel = -1; gerFiltro = ''; supFiltro = ''; colSel = ''; pg = 0;
      render();
      return;
    }
    const tr = e.target.closest('#divTb tr[data-c]');
    if (tr) {
      colSel = tr.dataset.c;
      renderDetalhe();
      $('divDetCard').scrollIntoView({ behavior: 'smooth', block: 'start' });
      return;
    }
  });

  $('divQ')?.addEventListener('input', () => { pg = 0; renderTabela(); });
  $('divPrev')?.addEventListener('click', () => { pg--; renderTabela(); });
  $('divNext')?.addEventListener('click', () => { pg++; renderTabela(); });

  // Sort
  document.querySelectorAll('th[data-dk] button').forEach(btn => btn.addEventListener('click', () => {
    const th = btn.closest('th');
    const k = th.dataset.dk;
    if (sortK === k) sortAsc = !sortAsc; else { sortK = k; sortAsc = k === 'n' || k === 'g'; }
    pg = 0;
    renderTabela();
  }));

  let resizeTimer = null;
  window.addEventListener('resize', () => {
    clearTimeout(resizeTimer);
    resizeTimer = setTimeout(() => Object.values(charts).forEach(c => c.resize()), 150);
  });

  window.DIV = {
    abrir() {
      if (!D) carregar();
      else Object.values(charts).forEach(c => c.resize());
    },
  };
})();
```

- [ ] **Step 2: Test manually in the browser**

Start the dev server: `dotnet run --project src/He.App`
Navigate to `http://localhost:5000/painel.html?aba=p5`
Expected: Tab "Divergências" is visible (for auditor/gestor), shows "Nenhuma divergência importada" if no data, or renders KPIs/charts/table if data was imported.

- [ ] **Step 3: Commit**

```bash
git add src/He.App/wwwroot/divergencias.js
git commit -m "feat(divergencias): frontend JS da aba Divergências (IIFE, KPIs, charts, tabela)"
```

---

### Task 8: Admin import UI — upload unificado + divergências

**Files:**
- Modify: `src/He.App/wwwroot/admin/import.html`
- Modify: `src/He.App/wwwroot/admin/import.js`

**Interfaces:**
- Consumes: `POST /api/admin/divergencias/import` (Task 4)
- Consumes: `POST /api/admin/import-unificado` (Task 4)
- Consumes: `GET /api/admin/divergencias/competencias` (Task 4)
- Consumes: `DELETE /api/admin/divergencias/competencias/{id}` (Task 4)

- [ ] **Step 1: Add divergências section to `import.html`**

After the folha card closing `</div>` (after line 125), add:

```html
  <div class="card" style="margin-top:var(--sp-5)">
    <h3>Divergências de Jornadas</h3>
    <div class="hint">Importe o RELATÓRIO DIVERGÊNCIAS DE JORNADAS.xlsx. A divergência é vinculada à competência ativa. Reimportar substitui os dados.</div>
    <form id="frmDiv" class="form" novalidate>
      <div class="frm-grid">
        <div class="field full">
          <label for="divArquivo">Planilha de divergências (.xlsx)</label>
          <input id="divArquivo" name="arquivo" type="file" accept=".xlsx" required>
        </div>
      </div>
      <div class="frm-actions">
        <span class="hint-form">A divergência alimenta a aba "Divergências" do painel.</span>
        <button id="btnDiv" class="btn primary" type="submit">Importar divergências</button>
      </div>
    </form>
    <div id="divRes" class="result" hidden></div>

    <div class="scrollx" style="margin-top:var(--sp-4)">
      <table class="adm-table">
        <caption class="sr-only">Competências de divergências</caption>
        <thead><tr>
          <th scope="col">Período</th>
          <th scope="col">Importada em</th>
          <th scope="col">Ações</th>
        </tr></thead>
        <tbody id="divTbAdmin"></tbody>
      </table>
    </div>
    <div id="divVazio" class="cards-empty" hidden></div>
  </div>
```

- [ ] **Step 2: Add divergências logic to `import.js`**

Append at the end of `import.js` (before the final `iniciar` call — replace the last line):

Replace the last line of `import.js`:
```js
  iniciar('import').then(carregarCompetencias).then(carregarFolha).catch(() => {});
```
with:
```js
  /* ---------- Divergências ---------- */
  const frmDiv = $('frmDiv'), btnDiv = $('btnDiv'), divRes = $('divRes');

  function renderDivRes(r) {
    divRes.innerHTML =
      '<div class="sgrid">' +
        '<div class="stat good"><div class="lbl">Competência</div><div class="val">' + esc(r.competencia) + '</div></div>' +
        '<div class="stat good"><div class="lbl">Lançamentos</div><div class="val">' + (r.lancamentos || 0).toLocaleString('pt-BR') + '</div></div>' +
        '<div class="stat good"><div class="lbl">Colaboradores</div><div class="val">' + (r.colaboradores || 0).toLocaleString('pt-BR') + '</div></div>' +
        '<div class="stat' + ((r.avisos || []).length ? ' warn' : '') + '"><div class="lbl">Avisos</div><div class="val">' + (r.avisos || []).length.toLocaleString('pt-BR') + '</div></div>' +
      '</div>' +
      '<div class="bgrid">' +
        '<div class="blist"><h4>Resultado</h4><div class="off">Divergências importadas. Veja a aba <a class="link" href="../painel.html?aba=p5">Divergências</a>.</div></div>' +
        '<div class="blist"><h4>Avisos</h4>' + itens(r.avisos, 'warn') + '</div>' +
      '</div>';
    divRes.hidden = false;
    divRes.scrollIntoView({ behavior: 'smooth', block: 'start' });
  }

  async function carregarDiv() {
    try {
      const lista = await api('/api/admin/divergencias/competencias');
      $('divVazio').hidden = lista.length > 0;
      $('divVazio').innerHTML = lista.length ? '' : '<b>Nenhuma divergência importada.</b>';
      $('divTbAdmin').innerHTML = lista.map(c =>
        '<tr>' +
          '<td><span class="pessoa">' + esc(c.nome) + '</span><br><span class="cell-sub mono">' + fmtData(c.periodoInicio) + ' a ' + fmtData(c.periodoFim) + '</span></td>' +
          '<td class="mono">' + fmtDataHora(c.importadaEm) + '</td>' +
          '<td><div class="acts"><button type="button" class="btn danger mini" data-excluir-div="' + c.id + '" data-nome="' + esc(c.nome) + '">Excluir</button></div></td>' +
        '</tr>').join('');
    } catch (e) { /* silencioso */ }
  }

  $('divTbAdmin').addEventListener('click', async e => {
    const b = e.target.closest('button[data-excluir-div]');
    if (!b) return;
    if (!confirm('Excluir as divergências "' + b.dataset.nome + '"?')) return;
    b.disabled = true;
    try {
      await api('/api/admin/divergencias/competencias/' + encodeURIComponent(b.dataset.excluirDiv), { method: 'DELETE' });
      toast('Divergências excluídas.', 'ok');
      await carregarDiv();
    } catch (err) {
      aviso(erro, msgDe(err) || 'Não foi possível excluir.', 'err');
      b.disabled = false;
    }
  });

  frmDiv.addEventListener('submit', async ev => {
    ev.preventDefault();
    aviso(erro, '', '');
    const arq = $('divArquivo').files[0];
    if (!arq) { aviso(erro, 'Anexe o arquivo .xlsx de divergências.', 'err'); return; }
    if (!/\.xlsx$/i.test(arq.name)) { aviso(erro, 'O arquivo deve ter extensão .xlsx.', 'err'); return; }

    btnDiv.disabled = true; btnDiv.textContent = 'Importando…';
    const fd = new FormData();
    fd.append('arquivo', arq);
    try {
      const r = await api('/api/admin/divergencias/import', { method: 'POST', body: fd });
      renderDivRes(r);
      toast('Divergências importadas com sucesso.', 'ok');
      await carregarDiv();
    } catch (e) {
      aviso(erro, msgDe(e) || 'Falha na importação de divergências.', 'err');
    } finally {
      btnDiv.disabled = false; btnDiv.textContent = 'Importar divergências';
    }
  });

  iniciar('import').then(carregarCompetencias).then(carregarFolha).then(carregarDiv).catch(() => {});
```

- [ ] **Step 3: Test manually in the browser**

Navigate to `http://localhost:5000/admin/import.html`
Expected: Three import sections visible: Extras, Folha, Divergências. Upload a divergências file and verify result renders.

- [ ] **Step 4: Commit**

```bash
git add src/He.App/wwwroot/admin/import.html src/He.App/wwwroot/admin/import.js
git commit -m "feat(divergencias): UI de importação de divergências no admin"
```

---

### Task 9: Verificação fim-a-fim

**Files:** none (manual testing)

This task walks through the verification checklist from the spec.

- [ ] **Step 1: Upload das 3 planilhas individuais**

1. Go to `admin/import.html`
2. Import the extras spreadsheet (EXTRAS_COM_GESTORES.xlsx) via the existing form
3. Import the folha spreadsheet via the folha form
4. Import the divergências spreadsheet via the new divergências form
5. Verify each reports success with correct counts

- [ ] **Step 2: Verify aba Divergências**

1. Go to `painel.html?aba=p5`
2. Verify 5 KPIs render with correct counts and CLT tooltips
3. Click a KPI to filter by type — charts and table update
4. Click "Diurno" / "Noturno" turno filter — data updates
5. Click a gerência bar — table filters
6. Verify matrix table renders with heat colors and totals
7. Click a collaborator row — detail card expands with dates/types
8. Search by name/chapa — table filters
9. Paginate the table (30 per page)

- [ ] **Step 3: Verify gestor scope**

1. Log in as a gestor (non-auditor)
2. Go to `painel.html?aba=p5`
3. Verify only sections from the gestor's area are visible
4. Verify KPI counts reflect only the gestor's scope

- [ ] **Step 4: Verify auto-detection resilience**

1. Upload a non-XLSX file → expect clear error
2. Upload an empty XLSX → expect "Desconhecido" or error
3. Upload extras file in the divergências form → expect rejection (wrong type)

- [ ] **Step 5: Mark task complete**

All 12 verification items from spec section 6 confirmed.
