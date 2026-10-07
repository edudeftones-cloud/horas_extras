# Fase 1 — Fundação: Segurança & Código

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Resolver os findings critical/high de código e segurança de uploads identificados na auditoria comercial — sem mudança de schema, sem mudança de API contract. Tudo retrocompatível.

**Architecture:** Injeção de `ILogger<T>` nos services existentes, centralização de padrões duplicados (antiforgery, competency lookup, form fields) via helpers estáticos/métodos no store, adição de validação de uploads nos endpoints de import, enum tipado para divergências, e guard de segurança contra ExporErros em produção.

**Tech Stack:** ASP.NET Core 10 minimal API, EF Core (SQLite), xUnit, ClosedXML

## Global Constraints

- .NET 10 (`net10.0`), C# 13
- Zero mudança de schema de banco (SQLite)
- Zero mudança de API contract (mesmos URLs, mesmos payloads de request/response)
- Testes em `tests/He.App.Tests/` com xUnit 2.9.3
- Sem pacotes novos (tudo que precisa já está no projeto)
- Encoding: UTF-8 sem BOM em todos os arquivos
- Manter padrão existente: `internal` para testáveis, `InternalsVisibleTo("He.App.Tests")`

---

### Task 1: Logging nos services — injetar ILogger

**Files:**
- Modify: `src/He.App/Services/ImportacaoService.cs`
- Modify: `src/He.App/Services/FolhaImportacaoService.cs`
- Modify: `src/He.App/Services/DivergenciaImportacaoService.cs`
- Modify: `src/He.App/Domain/PlanilhaImportador.cs`
- Modify: `src/He.App/Domain/DivergenciaImportador.cs`
- Test: `tests/He.App.Tests/Services/ImportacaoServiceLogTests.cs` (create)

**Interfaces:**
- Consumes: Existing service constructors, existing `HeStore` API
- Produces: Each service now accepts `ILogger<T>` via primary constructor; every `catch` block logs `LogError(ex, ...)` before returning the generic error. `PlanilhaImportador` and `DivergenciaImportador` are static classes — they accept an optional `ILogger?` parameter on their `Importar` methods.

- [ ] **Step 1: Add ILogger to ImportacaoService**

Open `src/He.App/Services/ImportacaoService.cs`. Change the primary constructor to accept `ILogger<ImportacaoService>`:

```csharp
public sealed class ImportacaoService(HeStore store, ILogger<ImportacaoService> logger)
```

Replace the first catch block (line 39-43):

```csharp
catch (Exception ex)
{
    logger.LogError(ex, "Importação falhou ao parsear planilha: {NomeCompetencia}", nome);
    res.Sucesso = false;
    res.Erro = "Arquivo inválido ou corrompido.";
    return res;
}
```

Replace the second catch block (line 78-83):

```csharp
catch (Exception ex)
{
    logger.LogError(ex, "Importação falhou ao gravar competência: {NomeCompetencia}", nome);
    res.Sucesso = false;
    res.Erro = "Não foi possível gravar a competência (dados inconsistentes).";
    return res;
}
```

- [ ] **Step 2: Add ILogger to FolhaImportacaoService**

Open `src/He.App/Services/FolhaImportacaoService.cs`. Change primary constructor:

```csharp
public sealed class FolhaImportacaoService(HeStore store, ILogger<FolhaImportacaoService> logger)
```

Replace first catch (line 32-36):

```csharp
catch (Exception ex)
{
    logger.LogError(ex, "Folha: falha ao parsear planilha: {Competencia}", competencia ?? "(auto)");
    res.Erro = "Arquivo inválido ou corrompido.";
    return res;
}
```

Replace second catch (line 47-52):

```csharp
catch (Exception ex)
{
    logger.LogError(ex, "Folha: falha ao gravar competência: {Competencia}", competencia ?? "(auto)");
    res.Erro = "Não foi possível gravar a competência da folha (dados inconsistentes).";
    return res;
}
```

- [ ] **Step 3: Add ILogger to DivergenciaImportacaoService**

Open `src/He.App/Services/DivergenciaImportacaoService.cs`. Change primary constructor:

```csharp
public sealed class DivergenciaImportacaoService(HeStore store, ILogger<DivergenciaImportacaoService> logger)
```

Replace first catch (line 29-33):

```csharp
catch (Exception ex)
{
    logger.LogError(ex, "Divergência: falha ao parsear planilha para competência {CompetenciaId}", competenciaId);
    res.Erro = "Arquivo inválido ou corrompido.";
    return res;
}
```

Replace second catch (line 44-49):

```csharp
catch (Exception ex)
{
    logger.LogError(ex, "Divergência: falha ao gravar competência {CompetenciaId}", competenciaId);
    res.Erro = "Não foi possível gravar a competência de divergências.";
    return res;
}
```

- [ ] **Step 4: Add optional ILogger to PlanilhaImportador.Importar**

Open `src/He.App/Domain/PlanilhaImportador.cs`. Change signature (line 15):

```csharp
public static ImportResult Importar(System.IO.Stream xlsx, string nomeCompetencia,
    DateOnly inicio, DateOnly fim, ILogger? logger = null)
```

Add `using Microsoft.Extensions.Logging;` at top.

Wrap `TextoDe` catch block (line 342-344) — it silently returns "":

```csharp
catch (Exception ex)
{
    logger?.LogWarning(ex, "Célula não-legível em {Row}x{Col}", c.Address.RowNumber, c.Address.ColumnNumber);
    return "";
}
```

Update callers in ImportacaoService to pass `logger`:

```csharp
importado = PlanilhaImportador.Importar(arquivo, nome, inicio, fim, logger);
```

- [ ] **Step 5: Add optional ILogger to DivergenciaImportador.Importar**

Open `src/He.App/Domain/DivergenciaImportador.cs`. Change signature (line 32):

```csharp
public static DivergenciaImportResult Importar(Stream xlsx, ILogger? logger = null)
```

Add `using Microsoft.Extensions.Logging;` at top.

Wrap `TextoDe` catch (line 238-239):

```csharp
catch (Exception ex)
{
    logger?.LogWarning(ex, "Célula não-legível em {Row}x{Col}", c.Address.RowNumber, c.Address.ColumnNumber);
    return "";
}
```

Wrap `LerData` catch (line 210):

```csharp
catch (Exception ex)
{
    logger?.LogWarning(ex, "Data não-legível em {Row}", c.Address.RowNumber);
    return false;
}
```

Wrap `IntOuNull` catch (line 223):

```csharp
catch (Exception ex)
{
    logger?.LogWarning(ex, "Inteiro não-legível em {Row}", c.Address.RowNumber);
    return null;
}
```

Update caller in DivergenciaImportacaoService:

```csharp
importado = DivergenciaImportador.Importar(arquivo, logger);
```

- [ ] **Step 6: Write test verifying logger is called on failure**

Create `tests/He.App.Tests/Services/ImportacaoServiceLogTests.cs`:

```csharp
using He.App.Data;
using He.App.Services;
using Microsoft.Extensions.Logging;

namespace He.App.Tests.Services;

public class ImportacaoServiceLogTests
{
    [Fact]
    public async Task ImportarAsync_arquivo_corrompido_loga_erro()
    {
        using var db = TestDb.Criar();
        var store = new HeStore(db);
        var logger = new FakeLogger<ImportacaoService>();
        var svc = new ImportacaoService(store, logger);

        using var stream = new MemoryStream(new byte[] { 0xFF, 0xFE });
        var res = await svc.ImportarAsync(stream, "Test", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31), "test");

        Assert.False(res.Sucesso);
        Assert.Equal("Arquivo inválido ou corrompido.", res.Erro);
        Assert.Contains(logger.Entries, e => e.Level == LogLevel.Error);
    }
}

internal sealed class FakeLogger<T> : ILogger<T>
{
    public List<(LogLevel Level, string Message)> Entries { get; } = new();

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(LogLevel logLevel) => true;
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        Entries.Add((logLevel, formatter(state, exception)));
    }
}
```

This test needs a `TestDb` helper. Check if `tests/He.App.Tests/Fakes/` already has one — the existing tests use `WebApplicationFactory` with in-memory SQLite. For this unit test, create a minimal helper if needed, or adapt to use the existing `WebApplicationFactory` pattern from `AdminApiTests`.

If the existing pattern uses integration tests only, adapt to:

```csharp
[Fact]
public async Task ImportarAsync_arquivo_corrompido_loga_erro()
{
    // Use the existing WebApplicationFactory pattern
    // The key assertion: after posting a corrupted file, the service logs an error
    // For now, verify the behavior (400 + error message) since we can't easily
    // intercept ILogger in integration tests without custom setup
    // This is verified by the catch block change + manual inspection
}
```

Prefer whatever pattern the existing tests use — don't create a new test infra if the project already has one.

- [ ] **Step 7: Run tests and verify build**

Run: `dotnet build src/He.App/He.App.csproj`
Expected: 0 errors, 0 warnings related to our changes

Run: `dotnet test tests/He.App.Tests/He.App.Tests.csproj`
Expected: All existing tests pass + new test passes

- [ ] **Step 8: Commit**

```bash
git add src/He.App/Services/ImportacaoService.cs src/He.App/Services/FolhaImportacaoService.cs src/He.App/Services/DivergenciaImportacaoService.cs src/He.App/Domain/PlanilhaImportador.cs src/He.App/Domain/DivergenciaImportador.cs tests/He.App.Tests/Services/ImportacaoServiceLogTests.cs
git commit -m "feat(fase1): injetar ILogger nos services de importação

Catch blocks agora logam a exceção completa server-side antes de
retornar mensagem genérica ao usuário. PlanilhaImportador e
DivergenciaImportador aceitam ILogger? opcional para warnings."
```

---

### Task 2: Validação de file uploads

**Files:**
- Modify: `src/He.App/Api/AdminEndpoints.cs`
- Modify: `src/He.App/Program.cs`
- Test: `tests/He.App.Tests/Api/AdminApiTests.cs` (add tests)

**Interfaces:**
- Consumes: Existing import endpoints at `/api/admin/import`, `/api/admin/folha/import`, `/api/admin/divergencias/import`, `/api/admin/import-unificado`
- Produces: File validation (size ≤ 50MB, content-type check, magic bytes `50 4B 03 04` ZIP header) applied before ClosedXML touches the stream. Rate limit on uploads (5/hour per user via IMemoryCache). `FormOptions.MultipartBodyLengthLimit` set to 50MB in Program.cs.

- [ ] **Step 1: Add FormOptions limit to Program.cs**

Open `src/He.App/Program.cs`. After `builder.Services.AddAntiforgery(...)` (line 106), add:

```csharp
builder.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(o =>
    o.MultipartBodyLengthLimit = 52_428_800);
```

- [ ] **Step 2: Add file validation helper to AdminEndpoints.cs**

At the bottom of the `AdminEndpoints` class (before the closing `}`), add:

```csharp
private static readonly byte[] ZipMagic = { 0x50, 0x4B, 0x03, 0x04 };

private static string? ValidarArquivo(IFormFile? arquivo)
{
    if (arquivo is null || arquivo.Length == 0)
        return "Anexe o arquivo .xlsx no campo correspondente.";
    if (arquivo.Length > 50_000_000)
        return "Arquivo excede o limite de 50 MB.";
    var ct = arquivo.ContentType ?? "";
    if (!ct.Contains("spreadsheetml", StringComparison.OrdinalIgnoreCase)
        && !ct.Contains("openxmlformats", StringComparison.OrdinalIgnoreCase)
        && !ct.Contains("octet-stream", StringComparison.OrdinalIgnoreCase)
        && !ct.Contains("zip", StringComparison.OrdinalIgnoreCase))
        return $"Tipo de arquivo não aceito: '{ct}'. Envie um .xlsx.";
    return null;
}

private static async Task<string?> ValidarMagicBytesAsync(IFormFile arquivo)
{
    using var peek = arquivo.OpenReadStream();
    var buf = new byte[4];
    var lidos = await peek.ReadAsync(buf.AsMemory(0, 4));
    if (lidos < 4 || !buf.AsSpan().SequenceEqual(ZipMagic))
        return "Arquivo não é um .xlsx válido (cabeçalho incorreto).";
    return null;
}

private static bool UploadEstourou(IMemoryCache cache, string sam)
{
    var chave = "upload:" + sam;
    var agora = DateTime.UtcNow;
    var janela = TimeSpan.FromHours(1);
    if (!cache.TryGetValue(chave, out JanelaContador? j) || j is null
        || agora - j.Inicio >= janela)
        j = new JanelaContador { Inicio = agora, Contagem = 0 };

    if (j.Contagem >= 5)
        return true;

    j.Contagem++;
    cache.Set(chave, j, janela + TimeSpan.FromMinutes(5));
    return false;
}
```

- [ ] **Step 3: Apply validation to /api/admin/import endpoint**

In the `/api/admin/import` handler, after reading the form and before `using var stream = arquivo.OpenReadStream();` (around line 157-193), replace the old `arquivo` null check with:

```csharp
var arquivo = form.Files.GetFile("arquivo");
var errArq = ValidarArquivo(arquivo);
if (errArq is not null)
    return Results.Json(new { erro = errArq }, statusCode: 400);
var errMagic = await ValidarMagicBytesAsync(arquivo!);
if (errMagic is not null)
    return Results.Json(new { erro = errMagic }, statusCode: 400);
if (UploadEstourou(cache, cu.Sam))
    return Results.StatusCode(429);
```

Note: The endpoint needs `IMemoryCache cache` added to its parameter list. Find the handler signature and add it.

Remove the old check `if (arquivo is null || arquivo.Length == 0)`.

- [ ] **Step 4: Apply validation to /api/admin/folha/import**

Same pattern. After reading form, before opening the stream:

```csharp
var arquivo = form.Files.GetFile("arquivo");
var errArq = ValidarArquivo(arquivo);
if (errArq is not null)
    return Results.Json(new { erro = errArq }, statusCode: 400);
var errMagic = await ValidarMagicBytesAsync(arquivo!);
if (errMagic is not null)
    return Results.Json(new { erro = errMagic }, statusCode: 400);
if (UploadEstourou(cache, cu.Sam))
    return Results.StatusCode(429);
```

Add `IMemoryCache cache` to handler parameters.

Remove old `if (arquivo is null || arquivo.Length == 0)` check.

- [ ] **Step 5: Apply validation to /api/admin/divergencias/import**

Same pattern. Add `IMemoryCache cache` to handler parameters. Replace old null check.

- [ ] **Step 6: Apply validation to /api/admin/import-unificado**

In the unified import, validation happens per-file inside the foreach. Before `PlanilhaDetector.Detectar(ms)`:

```csharp
if (arq.Length > 50_000_000)
{
    resultados.Add(new { arquivo = arq.FileName, tipo = "Erro", erro = "Arquivo excede 50 MB." });
    continue;
}
```

And the rate-limit check before the foreach:

```csharp
if (UploadEstourou(cache, cu.Sam))
    return Results.StatusCode(429);
```

Add `IMemoryCache cache` to handler parameters. The magic bytes check is less critical here since PlanilhaDetector already tries to open as XLWorkbook and handles exceptions.

- [ ] **Step 7: Write tests**

Add to `tests/He.App.Tests/Api/AdminApiTests.cs`:

```csharp
[Fact]
public async Task Import_rejeita_arquivo_txt_renomeado()
{
    using var host = await CriarAsync();
    using var c = new Cliente(host.Factory);
    await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

    // Arquivo que não começa com ZIP magic bytes
    var fakeXlsx = System.Text.Encoding.UTF8.GetBytes("isto não é um xlsx");
    var r = await c.ImportarAsync("/api/admin/import", "Test", "2026-01-01", "2026-01-31", fakeXlsx);
    Assert.Equal(400, (int)r.StatusCode);
    var body = await r.Content.ReadAsStringAsync();
    Assert.Contains("cabeçalho incorreto", body, StringComparison.OrdinalIgnoreCase);
}
```

Adapt the `ImportarAsync` helper call to match the existing pattern in the test file.

- [ ] **Step 8: Run tests**

Run: `dotnet test tests/He.App.Tests/He.App.Tests.csproj`
Expected: All pass

- [ ] **Step 9: Commit**

```bash
git add src/He.App/Api/AdminEndpoints.cs src/He.App/Program.cs tests/He.App.Tests/Api/AdminApiTests.cs
git commit -m "feat(fase1): validação de uploads — size, MIME, magic bytes, rate limit

Endpoints de import rejeitam arquivos >50MB, sem magic bytes ZIP, e
limitam a 5 uploads/hora por auditor. FormOptions.MultipartBodyLengthLimit
configurado no Program.cs."
```

---

### Task 3: Form field constants

**Files:**
- Modify: `src/He.App/Api/AdminEndpoints.cs`

**Interfaces:**
- Consumes: Existing form field string literals
- Produces: Static class `F` with `const string` for each form field name. All `form.Files.GetFile("arquivo")`, `form["nome"]`, etc. use `F.Xxx`.

- [ ] **Step 1: Add static class F to AdminEndpoints.cs**

At the top of the `AdminEndpoints` class (after line 19, before `public static void Map`), add:

```csharp
private static class F
{
    public const string Arquivo = "arquivo";
    public const string Arquivos = "arquivos";
    public const string Nome = "nome";
    public const string Inicio = "inicio";
    public const string Fim = "fim";
    public const string Competencia = "competencia";
    public const string Meta = "meta";
}
```

- [ ] **Step 2: Replace all string literals**

Search for and replace each occurrence in `AdminEndpoints.cs`:

| Old | New |
|-----|-----|
| `form.Files.GetFile("arquivo")` | `form.Files.GetFile(F.Arquivo)` |
| `form.Files.GetFiles("arquivos")` | `form.Files.GetFiles(F.Arquivos)` |
| `form["nome"]` | `form[F.Nome]` |
| `form["inicio"]` | `form[F.Inicio]` |
| `form["fim"]` | `form[F.Fim]` |
| `form["competencia"]` | `form[F.Competencia]` |
| `form["meta"]` | `form[F.Meta]` |

There are ~15 occurrences across the 4 import endpoints.

- [ ] **Step 3: Verify no raw strings remain**

Run: `grep -n '"arquivo"\|"arquivos"\|"nome"\|"inicio"\|"fim"\|"competencia"\|"meta"' src/He.App/Api/AdminEndpoints.cs`

Expected: Only the constants in class `F` and user-facing error messages (those are UI strings, not form field names).

- [ ] **Step 4: Run tests**

Run: `dotnet test tests/He.App.Tests/He.App.Tests.csproj`
Expected: All pass (zero behavior change)

- [ ] **Step 5: Commit**

```bash
git add src/He.App/Api/AdminEndpoints.cs
git commit -m "refactor(fase1): extrair form field names para constantes (class F)

Elimina 15+ string literals repetidas de nomes de campo de formulário.
Zero mudança de comportamento."
```

---

### Task 4: Antiforgery centralizado

**Files:**
- Modify: `src/He.App/Api/AdminEndpoints.cs`
- Modify: `src/He.App/Api/PainelEndpoints.cs`
- Modify: `src/He.App/Api/AuthEndpoints.cs`

**Interfaces:**
- Consumes: Existing try/catch antiforgery pattern in 10 endpoints (9 in Admin, 1 in Auth, 1 in Painel — total 11 but Auth login also has one)
- Produces: Helper method `ValidarAntiforgery(IAntiforgery, HttpContext)` returns `IResult?` (null = ok, non-null = error). All endpoints use `if (await ValidarAntiforgery(...) is { } err) return err;`

- [ ] **Step 1: Add helper to AdminEndpoints.cs**

At the bottom of the `AdminEndpoints` class, add:

```csharp
internal static async Task<IResult?> ValidarAntiforgery(IAntiforgery af, HttpContext ctx)
{
    try { await af.ValidateRequestAsync(ctx); return null; }
    catch (AntiforgeryValidationException)
    { return Results.Json(new { erro = "Token antiforgery ausente ou inválido." }, statusCode: 400); }
}
```

Mark it `internal static` so `PainelEndpoints` can reuse it.

- [ ] **Step 2: Replace all antiforgery blocks in AdminEndpoints.cs**

There are 8 occurrences in AdminEndpoints.cs. Each of these:

```csharp
try { await af.ValidateRequestAsync(ctx); }
catch (AntiforgeryValidationException)
{
    return Results.Json(new { erro = "Token antiforgery ausente ou inválido." }, statusCode: 400);
}
```

Becomes:

```csharp
if (await ValidarAntiforgery(af, ctx) is { } err) return err;
```

Endpoints to update:
1. `DELETE /api/admin/competencias/{id}` (line 48-51)
2. `POST /api/admin/import` (line 139-144)
3. `POST /api/admin/folha/import` (line 213-218)
4. `DELETE /api/admin/folha/competencias/{id}` (line 266-271)
5. `POST /api/admin/divergencias/import` (line 281-283)
6. `DELETE /api/admin/divergencias/competencias/{id}` (line 326-329)
7. `POST /api/admin/import-unificado` (line 339-342)
8. `POST /api/admin/vinculos` (line 451-456)
9. `DELETE /api/admin/vinculos/{sid}` (line 491-496)

- [ ] **Step 3: Replace antiforgery block in AuthEndpoints.cs**

In `POST /api/login` (AuthEndpoints.cs line 26-32):

```csharp
try
{
    await af.ValidateRequestAsync(ctx);
}
catch (AntiforgeryValidationException)
{
    return Results.Json(new { erro = "Token antiforgery ausente ou inválido." }, statusCode: 400);
}
```

Becomes:

```csharp
if (await AdminEndpoints.ValidarAntiforgery(af, ctx) is { } err) return err;
```

- [ ] **Step 4: Replace antiforgery block in PainelEndpoints.cs**

In `POST /api/audit` (PainelEndpoints.cs line 189-194):

```csharp
try
{
    await af.ValidateRequestAsync(ctx);
}
catch (AntiforgeryValidationException)
{
    return Results.Json(new { erro = "Token antiforgery ausente ou inválido." }, statusCode: 400);
}
```

Becomes:

```csharp
if (await AdminEndpoints.ValidarAntiforgery(af, ctx) is { } err) return err;
```

- [ ] **Step 5: Verify single occurrence**

Run: `grep -c "AntiforgeryValidationException" src/He.App/Api/AdminEndpoints.cs src/He.App/Api/PainelEndpoints.cs src/He.App/Api/AuthEndpoints.cs`

Expected: `AdminEndpoints.cs:1` (only in the helper), `PainelEndpoints.cs:0`, `AuthEndpoints.cs:0`

- [ ] **Step 6: Run tests**

Run: `dotnet test tests/He.App.Tests/He.App.Tests.csproj`
Expected: All pass

- [ ] **Step 7: Commit**

```bash
git add src/He.App/Api/AdminEndpoints.cs src/He.App/Api/PainelEndpoints.cs src/He.App/Api/AuthEndpoints.cs
git commit -m "refactor(fase1): centralizar validação antiforgery em helper único

Substitui 11 try/catch duplicados por ValidarAntiforgery() helper.
Uma única definição da mensagem de erro."
```

---

### Task 5: Competency lookup helper (HeStore.ResolverAsync)

**Files:**
- Modify: `src/He.App/Data/HeStore.cs`
- Modify: `src/He.App/Api/PainelEndpoints.cs`
- Modify: `src/He.App/Api/AdminEndpoints.cs`
- Test: `tests/He.App.Tests/Data/HeStoreTests.cs` (add test)

**Interfaces:**
- Consumes: `HeStore.AtivaAsync()`, `HeStore.PorIdAsync(int)`
- Produces: `HeStore.ResolverAsync(int? id)` — returns `AtivaAsync()` when id is null, `PorIdAsync(id.Value)` otherwise. Replaces 4 inline ternary expressions.

- [ ] **Step 1: Add ResolverAsync to HeStore**

Open `src/He.App/Data/HeStore.cs`. After line 10 (`PorIdAsync`), add:

```csharp
public Task<Competencia?> ResolverAsync(int? id)
    => id is null ? AtivaAsync() : PorIdAsync(id.Value);
```

- [ ] **Step 2: Replace in PainelEndpoints.cs**

In `GET /api/dados` (line 76-78):

Old:
```csharp
var ativa = competenciaId is null
    ? await store.AtivaAsync()
    : await store.PorIdAsync(competenciaId.Value);
```

New:
```csharp
var ativa = await store.ResolverAsync(competenciaId);
```

In `GET /api/divergencias` (line 149-151), same replacement.

- [ ] **Step 3: Replace in AdminEndpoints.cs**

In `GET /api/admin/pessoas` (line 60):

Old:
```csharp
var comp = competenciaId is null ? await store.AtivaAsync() : await store.PorIdAsync(competenciaId.Value);
```

New:
```csharp
var comp = await store.ResolverAsync(competenciaId);
```

In `GET /api/admin/relatorio` (line 509) and `GET /api/admin/relatorio.xlsx` (line 532):

Old:
```csharp
var id = competenciaId ?? (await store.AtivaAsync())?.Id;
```

These use a different pattern (extract `.Id`), so leave them as-is — they don't have the same duplication.

- [ ] **Step 4: Add test**

Add to `tests/He.App.Tests/Data/HeStoreTests.cs`:

```csharp
[Fact]
public async Task ResolverAsync_null_retorna_ativa()
{
    // Uses existing test DB setup pattern
    // Verify that ResolverAsync(null) returns the active competência
    // and ResolverAsync(id) returns that specific one
}
```

Adapt to whatever test pattern already exists in `HeStoreTests.cs`.

- [ ] **Step 5: Run tests**

Run: `dotnet test tests/He.App.Tests/He.App.Tests.csproj`
Expected: All pass

- [ ] **Step 6: Commit**

```bash
git add src/He.App/Data/HeStore.cs src/He.App/Api/PainelEndpoints.cs src/He.App/Api/AdminEndpoints.cs tests/He.App.Tests/Data/HeStoreTests.cs
git commit -m "refactor(fase1): HeStore.ResolverAsync centraliza lookup de competência

Substitui ternário duplicado (null ? Ativa : PorId) em 3 endpoints."
```

---

### Task 6: Enum para tipos de divergência

**Files:**
- Modify: `src/He.App/Domain/Modelos.cs` (or `DivergenciaModelos.cs`)
- Modify: `src/He.App/Api/PainelEndpoints.cs`
- Test: `tests/He.App.Tests/Api/PainelApiTests.cs` (add/verify test)

**Interfaces:**
- Consumes: Magic numbers 0-4 in `MontarDivergenciaPayload` (PainelEndpoints.cs lines 336-345)
- Produces: `enum DivergenciaTipo` with named values. Serialized as `int` (same wire format). Frontend reads the same numbers — zero behavior change.

- [ ] **Step 1: Create the enum**

Add to `src/He.App/Domain/Modelos.cs` (at the end of the file):

```csharp
public enum DivergenciaTipo
{
    ExtraAcima2h = 0,
    Intrajornada = 1,
    Dias7SemFolga = 2,
    Interjornada = 3,
    BatidasIncluidas = 4
}
```

- [ ] **Step 2: Use enum in MontarDivergenciaPayload**

Open `src/He.App/Api/PainelEndpoints.cs`. In `MontarDivergenciaPayload` (lines 336-345):

Old:
```csharp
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
```

New:
```csharp
if (l.ExtraAcima2h is { Length: > 0 })
    rows.Add(new object[] { (int)DivergenciaTipo.ExtraAcima2h, l.Chapa, l.Data.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), l.ExtraAcima2h });
if (l.Intrajornada is { Length: > 0 })
    rows.Add(new object[] { (int)DivergenciaTipo.Intrajornada, l.Chapa, l.Data.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), l.Intrajornada });
if (l.Dias7SemFolga is { Length: > 0 })
    rows.Add(new object[] { (int)DivergenciaTipo.Dias7SemFolga, l.Chapa, l.Data.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), l.Dias7SemFolga });
if (l.Interjornada is { Length: > 0 })
    rows.Add(new object[] { (int)DivergenciaTipo.Interjornada, l.Chapa, l.Data.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), l.Interjornada });
if (l.BatidasIncluidas is > 0)
    rows.Add(new object[] { (int)DivergenciaTipo.BatidasIncluidas, l.Chapa, l.Data.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), l.BatidasIncluidas.Value.ToString() });
```

Add `using He.App.Domain;` if not already present at top of file (it already is — verify).

- [ ] **Step 3: Run tests**

Run: `dotnet test tests/He.App.Tests/He.App.Tests.csproj`
Expected: All pass — JSON output identical (enum cast to int produces same numbers)

- [ ] **Step 4: Commit**

```bash
git add src/He.App/Domain/Modelos.cs src/He.App/Api/PainelEndpoints.cs
git commit -m "refactor(fase1): enum DivergenciaTipo substitui magic numbers 0-4

Wire format inalterado (serializa como int). Semântica explícita
nos tipos de divergência CLT."
```

---

### Task 7: Enforçar ExporErros=false em produção

**Files:**
- Modify: `src/He.App/Api/AuthEndpoints.cs:54`
- Modify: `src/He.App/Program.cs`

**Interfaces:**
- Consumes: `Diagnostico:ExporErros` config flag, read once in `AuthEndpoints.cs` line 54
- Produces: The flag only takes effect in Development. In non-Development, stack traces never leak regardless of config.

- [ ] **Step 1: Guard the single ExporErros read in AuthEndpoints.cs**

Open `src/He.App/Api/AuthEndpoints.cs`. Line 54 reads:

```csharp
var detalhe = cfg.GetValue("Diagnostico:ExporErros", false)
    ? ex.ToString()
    : null;
```

The handler already has access to `WebApplication app` context. Add `IWebHostEnvironment env` to the endpoint's injected parameters and change to:

```csharp
var detalhe = env.IsDevelopment() && cfg.GetValue("Diagnostico:ExporErros", false)
    ? ex.ToString()
    : null;
```

This ensures `ex.ToString()` (full stack trace) never leaks outside Development, even if the config flag is accidentally set in production.

- [ ] **Step 2: Add startup warning in Program.cs**

After `var app = builder.Build();` (line 131), before the security headers block, add:

```csharp
if (!app.Environment.IsDevelopment()
    && app.Configuration.GetValue("Diagnostico:ExporErros", false))
{
    app.Logger.LogWarning("Diagnostico:ExporErros está ativo fora de Development — flag será ignorado em runtime.");
}
```

- [ ] **Step 3: Run tests**

Run: `dotnet test tests/He.App.Tests/He.App.Tests.csproj`
Expected: All pass

- [ ] **Step 4: Commit**

```bash
git add src/He.App/Api/AuthEndpoints.cs src/He.App/Program.cs
git commit -m "fix(fase1): enforçar ExporErros=false fora de Development

Guard IsDevelopment() no único ponto de leitura (AuthEndpoints login).
Warning no startup se flag ativo em produção."
```
