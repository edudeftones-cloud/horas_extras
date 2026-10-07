# Importação Unificada — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Replace 3 separate import forms with a single upload that accepts one xlsx containing up to 4 tabs (Gestores, Extras, Folha, Divergências), plus a downloadable template.

**Architecture:** Expand the existing `POST /api/admin/import` endpoint to detect which tabs are present in the uploaded xlsx and run the corresponding importers sequentially (EXTRAS → FOLHA → DIVERGÊNCIAS). Add a `GET /api/admin/template` endpoint that generates an empty xlsx with all 4 tabs, formatted headers, and example data. Simplify the frontend to a single form with a template download link and unified result display. Existing individual endpoints (`/folha/import`, `/divergencias/import`) are kept unchanged for backward compatibility.

**Tech Stack:** ASP.NET Core 10, ClosedXML (already in project), vanilla JS frontend

## Global Constraints

- ClosedXML is the xlsx library — no new NuGet packages
- Response format for `/api/admin/import` changes to unified JSON — existing tests must be updated
- Tab detection uses header-based matching (FolhaImportador, DivergenciaImportador) and tab-name matching (PlanilhaImportador for "GESTORES POR SEÇÃO" + "EXTRAS") — template headers must match the normalized patterns each importer expects
- Import order is always EXTRAS → FOLHA → DIVERGÊNCIAS (DIVERGÊNCIAS depends on an active competência, which EXTRAS creates)
- `nome`/`inicio`/`fim` form fields are validated only when EXTRAS tab is detected
- Individual endpoints (`/folha/import`, `/divergencias/import`) keep their response formats unchanged
- Zero schema changes — no database migration
- All tests must pass via Docker (`dotnet test` inside container)

## File Map

| File | Action | Responsibility |
|---|---|---|
| `src/He.App/Domain/PlanilhaDetector.cs` | Modify | Add `DetectarTodos()` → `HashSet<TipoPlanilha>` |
| `src/He.App/Api/AdminEndpoints.cs` | Modify | Add `GET /template`, rewrite `POST /import` handler |
| `src/He.App/wwwroot/admin/import.html` | Modify | Single form + template download link |
| `src/He.App/wwwroot/admin/import.js` | Rewrite | Single submit handler + unified result renderer |
| `tests/He.App.Tests/Domain/PlanilhaDetectorTests.cs` | Modify | Test `DetectarTodos` |
| `tests/He.App.Tests/Api/AdminApiTests.cs` | Modify | Update existing `/import` tests for unified response + add new tests |
| `tests/He.App.Tests/XlsxBuilder.cs` | Modify | Add `ComFolhaNomeada`/`ComDivergenciasNomeadas` overloads for custom tab names |

---

### Task 1: GET /api/admin/template endpoint

**Files:**
- Modify: `src/He.App/Api/AdminEndpoints.cs` (inside `Map()`, after the `admin` group definition, ~line 56)
- Test: `tests/He.App.Tests/Api/AdminApiTests.cs`

**Interfaces:**
- Consumes: Nothing from other tasks
- Produces: `GET /api/admin/template` endpoint returning xlsx file with 4 tabs. Consumed by Task 3 (frontend download link).

- [ ] **Step 1: Write the failing test**

In `tests/He.App.Tests/Api/AdminApiTests.cs`, add this test:

```csharp
[Fact]
public async Task Template_download_retorna_xlsx_com_4_abas()
{
    using var host = await CriarAsync();
    using var c = new Cliente(host.Factory);
    await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

    using var r = await c.GetAsync("/api/admin/template");
    Assert.Equal(200, (int)r.StatusCode);
    Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        r.Content.Headers.ContentType!.MediaType);
    Assert.Contains("template-horas-extras.xlsx",
        r.Content.Headers.ContentDisposition?.FileName);

    var bytes = await r.Content.ReadAsByteArrayAsync();
    using var ms = new MemoryStream(bytes);
    using var wb = new ClosedXML.Excel.XLWorkbook(ms);

    Assert.True(wb.TryGetWorksheet("GESTORES POR SEÇÃO", out var wsMapa));
    Assert.True(wb.TryGetWorksheet("EXTRAS", out var wsExtras));
    Assert.True(wb.TryGetWorksheet("FOLHA", out var wsFolha));
    Assert.True(wb.TryGetWorksheet("DIVERGÊNCIAS", out var wsDiv));

    // Each tab has header row + 1 example row
    Assert.Equal("CHAPA", He.App.Domain.Texto.Norm(wsMapa.Cell(1, 1).GetFormattedString()).Contains("SECAO") ? "match" : "");
    // More specifically — verify header text of each tab
    Assert.Contains("Seção", wsMapa.Cell(1, 1).GetFormattedString());
    Assert.Contains("Chapa", wsExtras.Cell(1, 1).GetFormattedString());
    Assert.Contains("Chapa", wsFolha.Cell(1, 1).GetFormattedString());
    Assert.Contains("Chapa", wsDiv.Cell(1, 1).GetFormattedString());

    // Example row exists (row 2 is not empty)
    Assert.False(wsExtras.Row(2).IsEmpty());
    Assert.False(wsFolha.Row(2).IsEmpty());
    Assert.False(wsDiv.Row(2).IsEmpty());

    // FOLHA tab has MESCOMP/ANOCOMP pre-filled with current month/year
    var now = DateTime.Now;
    var mesCompCol = -1;
    var anoCompCol = -1;
    foreach (var cell in wsFolha.Row(1).CellsUsed())
    {
        var n = He.App.Domain.Texto.Norm(cell.GetFormattedString());
        if (n == "MESCOMP") mesCompCol = cell.Address.ColumnNumber;
        if (n == "ANOCOMP") anoCompCol = cell.Address.ColumnNumber;
    }
    Assert.True(mesCompCol > 0, "MESCOMP header not found");
    Assert.True(anoCompCol > 0, "ANOCOMP header not found");
    Assert.Equal(now.Month, (int)wsFolha.Cell(2, mesCompCol).GetDouble());
    Assert.Equal(now.Year, (int)wsFolha.Cell(2, anoCompCol).GetDouble());
}
```

- [ ] **Step 2: Run test to verify it fails**

Run (Docker):
```powershell
docker run --rm -v "${PWD}:/src" -w /src mcr.microsoft.com/dotnet/sdk:10.0 dotnet test tests/He.App.Tests --filter "Template_download_retorna_xlsx_com_4_abas" -v n
```
Expected: FAIL — endpoint does not exist yet (404).

- [ ] **Step 3: Implement the template endpoint**

In `src/He.App/Api/AdminEndpoints.cs`, inside the `Map()` method, add this endpoint right after the `admin` group definition (after line 56, before the first `admin.MapDelete`):

```csharp
admin.MapGet("/template", () =>
{
    using var wb = new XLWorkbook();

    // Aba 1: GESTORES POR SEÇÃO
    var wsMapa = wb.AddWorksheet("GESTORES POR SEÇÃO");
    string[] hMapa = { "Seção", "Supervisor", "Gerência", "Diretoria" };
    for (var c = 0; c < hMapa.Length; c++)
    {
        var cell = wsMapa.Cell(1, c + 1);
        cell.Value = hMapa[c];
        cell.Style.Font.Bold = true;
    }
    wsMapa.Cell(2, 1).Value = "SEALM - SERV. ALMOXARIFADO";
    wsMapa.Cell(2, 2).Value = "NOME DO SUPERVISOR";
    wsMapa.Cell(2, 3).Value = "NOME DO GERENTE";
    wsMapa.Cell(2, 4).Value = "NOME DO DIRETOR";
    wsMapa.Row(2).Style.Font.FontColor = XLColor.Gray;

    // Aba 2: EXTRAS
    var wsExtras = wb.AddWorksheet("EXTRAS");
    string[] hExtras = { "Chapa", "Nome", "Função", "Seção", "Supervisor", "Gerência", "Diretoria", "Data", "Duração" };
    for (var c = 0; c < hExtras.Length; c++)
    {
        var cell = wsExtras.Cell(1, c + 1);
        cell.Value = hExtras[c];
        cell.Style.Font.Bold = true;
    }
    wsExtras.Cell(2, 1).Value = "000001";
    wsExtras.Cell(2, 2).Value = "NOME DO COLABORADOR";
    wsExtras.Cell(2, 3).Value = "CARGO";
    wsExtras.Cell(2, 4).Value = "SEALM - SERV. ALMOXARIFADO";
    wsExtras.Cell(2, 5).Value = "NOME DO SUPERVISOR";
    wsExtras.Cell(2, 6).Value = "NOME DO GERENTE";
    wsExtras.Cell(2, 7).Value = "NOME DO DIRETOR";
    wsExtras.Cell(2, 8).Value = "20/09/2026";
    wsExtras.Cell(2, 9).Value = "1:30";
    wsExtras.Row(2).Style.Font.FontColor = XLColor.Gray;

    // Aba 3: FOLHA
    var wsFolha = wb.AddWorksheet("FOLHA");
    string[] hFolha = { "Chapa", "Nome", "Função", "Seção", "Desc. Evento", "Ref. Evento (Horas)", "Valor Evento Total", "MESCOMP", "ANOCOMP" };
    for (var c = 0; c < hFolha.Length; c++)
    {
        var cell = wsFolha.Cell(1, c + 1);
        cell.Value = hFolha[c];
        cell.Style.Font.Bold = true;
    }
    var agora = DateTime.Now;
    wsFolha.Cell(2, 1).Value = "000001";
    wsFolha.Cell(2, 2).Value = "NOME DO COLABORADOR";
    wsFolha.Cell(2, 3).Value = "CARGO";
    wsFolha.Cell(2, 4).Value = "SEÇÃO";
    wsFolha.Cell(2, 5).Value = "HORA EXTRA 60%";
    wsFolha.Cell(2, 6).Value = 10.0;
    wsFolha.Cell(2, 7).Value = 500.00;
    wsFolha.Cell(2, 8).Value = agora.Month;
    wsFolha.Cell(2, 9).Value = agora.Year;
    wsFolha.Row(2).Style.Font.FontColor = XLColor.Gray;

    // Aba 4: DIVERGÊNCIAS
    var wsDiv = wb.AddWorksheet("DIVERGÊNCIAS");
    string[] hDiv = { "Chapa", "Nome", "Seção", "Função", "Horário", "Período",
        "Data", "Dia_Semana", "Batida1", "Batida2", "Batida3", "Batida4",
        "HTrab", "Extra Executadas Acima 2h", "Intrajornada", "Interjornada",
        "7 Dias Sem Folga", "Batidas Incluídas" };
    for (var c = 0; c < hDiv.Length; c++)
    {
        var cell = wsDiv.Cell(1, c + 1);
        cell.Value = hDiv[c];
        cell.Style.Font.Bold = true;
    }
    wsDiv.Cell(2, 1).Value = "000001";
    wsDiv.Cell(2, 2).Value = "NOME DO COLABORADOR";
    wsDiv.Cell(2, 3).Value = "SEÇÃO";
    wsDiv.Cell(2, 4).Value = "CARGO";
    wsDiv.Cell(2, 5).Value = "08:00 - 17:00";
    wsDiv.Cell(2, 6).Value = "20/08/2026 à 19/09/2026";
    wsDiv.Cell(2, 7).Value = "20/08/2026";
    wsDiv.Cell(2, 8).Value = "Quinta";
    wsDiv.Cell(2, 9).Value = "08:00";
    wsDiv.Cell(2, 10).Value = "12:00";
    wsDiv.Cell(2, 11).Value = "13:00";
    wsDiv.Cell(2, 12).Value = "19:30";
    wsDiv.Cell(2, 13).Value = "10:30";
    wsDiv.Cell(2, 14).Value = "02:30";
    wsDiv.Cell(2, 15).Value = "";
    wsDiv.Cell(2, 16).Value = "";
    wsDiv.Cell(2, 17).Value = "";
    wsDiv.Cell(2, 18).Value = 4;
    wsDiv.Row(2).Style.Font.FontColor = XLColor.Gray;

    // Auto-width em todas as abas
    foreach (var ws in wb.Worksheets)
        ws.Columns().AdjustToContents();

    using var ms = new MemoryStream();
    wb.SaveAs(ms);
    return Results.File(ms.ToArray(),
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        "template-horas-extras.xlsx");
});
```

- [ ] **Step 4: Run test to verify it passes**

Run (Docker):
```powershell
docker run --rm -v "${PWD}:/src" -w /src mcr.microsoft.com/dotnet/sdk:10.0 dotnet test tests/He.App.Tests --filter "Template_download_retorna_xlsx_com_4_abas" -v n
```
Expected: PASS

- [ ] **Step 5: Run full test suite to check for regressions**

Run (Docker):
```powershell
docker run --rm -v "${PWD}:/src" -w /src mcr.microsoft.com/dotnet/sdk:10.0 dotnet test tests/He.App.Tests -v n
```
Expected: All tests pass (no regressions).

- [ ] **Step 6: Commit**

```bash
git add src/He.App/Api/AdminEndpoints.cs tests/He.App.Tests/Api/AdminApiTests.cs
git commit -m "feat(import): GET /api/admin/template — download xlsx com 4 abas"
```

---

### Task 2: Unified import — expand POST /api/admin/import

**Files:**
- Modify: `src/He.App/Domain/PlanilhaDetector.cs` (add `DetectarTodos`)
- Modify: `src/He.App/Api/AdminEndpoints.cs` (rewrite `/import` handler, ~lines 143-216)
- Modify: `tests/He.App.Tests/Domain/PlanilhaDetectorTests.cs` (test `DetectarTodos`)
- Modify: `tests/He.App.Tests/Api/AdminApiTests.cs` (update existing tests + add new ones)
- Modify: `tests/He.App.Tests/XlsxBuilder.cs` (no change needed — chain ComMapa+ComExtras+ComFolha+ComDivergencias)

**Interfaces:**
- Consumes: Existing services `ImportacaoService`, `FolhaImportacaoService`, `DivergenciaImportacaoService` — their `ImportarAsync` signatures unchanged. Existing `PlanilhaDetector.Detectar` — unchanged.
- Produces: `PlanilhaDetector.DetectarTodos(Stream xlsx)` → `HashSet<TipoPlanilha>`. Modified `POST /api/admin/import` returning unified JSON response:
```json
{
  "extras": { "sucesso": bool, "competenciaId": int, "secoes": int, "lancamentos": int, "erros": [], "avisos": [], "orfaos": [] } | null,
  "folha": { "sucesso": bool, "competencia": string, "lancamentos": int, "colaboradores": int, "horas": decimal, "valor": decimal, "erros": [], "avisos": [] } | null,
  "divergencias": { "sucesso": bool, "competencia": string, "lancamentos": int, "colaboradores": int, "erros": [], "avisos": [] } | null,
  "abasDetectadas": ["EXTRAS", "FOLHA", "DIVERGÊNCIAS"]
}
```
Consumed by Task 3 (frontend).

- [ ] **Step 1: Write failing test for DetectarTodos**

In `tests/He.App.Tests/Domain/PlanilhaDetectorTests.cs`, add:

```csharp
[Fact]
public void DetectarTodos_retorna_todos_os_tipos_presentes()
{
    var folhaCab = new[] { "CHAPA", "NOME", "DESC. EVENTO", "VALOR EVENTO TOTAL", "MESCOMP", "ANOCOMP" };
    var divCab = new[] { "CHAPA", "NOME", "DATA", "EXTRA EXECUTADAS ACIMA 2H", "INTRAJORNADA", "INTERJORNADA" };

    using var ms = new XlsxBuilder()
        .ComMapa(("SEC A", "SUP", "GER", "DIR"))
        .ComExtras(("001", "NOME", "FUN", "SEC A", "SUP", "GER", "DIR", "01/09/2026", "2:30"))
        .ComFolha(folhaCab, new object?[] { "001", "NOME", "HORA EXTRA 60%", 500.0, 9, 2026 })
        .ComDivergencias(divCab, new object?[] { "001", "NOME", "01/09/2026", "02:30", "", "" })
        .Gerar();

    var tipos = PlanilhaDetector.DetectarTodos(ms);

    Assert.Contains(TipoPlanilha.Extras, tipos);
    Assert.Contains(TipoPlanilha.Folha, tipos);
    Assert.Contains(TipoPlanilha.Divergencias, tipos);
    Assert.DoesNotContain(TipoPlanilha.Desconhecido, tipos);
}

[Fact]
public void DetectarTodos_com_apenas_folha_retorna_so_folha()
{
    var folhaCab = new[] { "CHAPA", "NOME", "DESC. EVENTO", "VALOR EVENTO TOTAL", "MESCOMP", "ANOCOMP" };
    using var ms = new XlsxBuilder()
        .ComFolha(folhaCab, new object?[] { "001", "NOME", "HORA EXTRA 60%", 500.0, 9, 2026 })
        .Gerar();

    var tipos = PlanilhaDetector.DetectarTodos(ms);

    Assert.Contains(TipoPlanilha.Folha, tipos);
    Assert.DoesNotContain(TipoPlanilha.Extras, tipos);
    Assert.DoesNotContain(TipoPlanilha.Divergencias, tipos);
}
```

- [ ] **Step 2: Run test to verify it fails**

Run (Docker):
```powershell
docker run --rm -v "${PWD}:/src" -w /src mcr.microsoft.com/dotnet/sdk:10.0 dotnet test tests/He.App.Tests --filter "DetectarTodos" -v n
```
Expected: FAIL — `DetectarTodos` method does not exist.

- [ ] **Step 3: Implement DetectarTodos**

In `src/He.App/Domain/PlanilhaDetector.cs`, add this method to the `PlanilhaDetector` class:

```csharp
public static HashSet<TipoPlanilha> DetectarTodos(Stream xlsx)
{
    var tipos = new HashSet<TipoPlanilha>();
    xlsx.Position = 0;
    using var wb = new XLWorkbook(xlsx);

    if (wb.TryGetWorksheet("GESTORES POR SEÇÃO", out _) && wb.TryGetWorksheet("EXTRAS", out _))
        tipos.Add(TipoPlanilha.Extras);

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

    if (temExtra && (temIntra || temInter)) tipos.Add(TipoPlanilha.Divergencias);
    if (temDescEvento && temValorEvento) tipos.Add(TipoPlanilha.Folha);

    return tipos;
}
```

- [ ] **Step 4: Run DetectarTodos tests**

Run (Docker):
```powershell
docker run --rm -v "${PWD}:/src" -w /src mcr.microsoft.com/dotnet/sdk:10.0 dotnet test tests/He.App.Tests --filter "DetectarTodos" -v n
```
Expected: PASS

- [ ] **Step 5: Rewrite the `/import` handler**

Replace the existing `admin.MapPost("/import", ...)` block in `src/He.App/Api/AdminEndpoints.cs` (lines 143-216) with:

```csharp
admin.MapPost("/import", async (HttpContext ctx, IAntiforgery af,
        ImportacaoService impExtras, FolhaImportacaoService impFolha,
        DivergenciaImportacaoService impDiv, HeStore store, ICurrentUser cu, IMemoryCache cache) =>
{
    if (await ValidarAntiforgery(af, ctx) is { } err) return err;

    IFormCollection form;
    try { form = await ctx.Request.ReadFormAsync(); }
    catch { return Results.Json(new { erro = "Multipart/form-data inválido." }, statusCode: 400); }

    var arquivo = form.Files.GetFile(F.Arquivo);

    var errArq = ValidarArquivo(arquivo);
    if (errArq is not null)
        return Results.Json(new { erro = errArq }, statusCode: 400);
    var errMagic = await ValidarMagicBytesAsync(arquivo!);
    if (errMagic is not null)
        return Results.Json(new { erro = errMagic }, statusCode: 400);
    if (UploadEstourou(cache, cu.Sam))
        return Results.StatusCode(429);

    using var ms = new MemoryStream();
    await arquivo.OpenReadStream().CopyToAsync(ms);
    ms.Position = 0;

    HashSet<TipoPlanilha> tipos;
    try { tipos = PlanilhaDetector.DetectarTodos(ms); }
    catch { return Results.Json(new { erro = "Arquivo corrompido ou formato inválido." }, statusCode: 400); }

    if (tipos.Count == 0)
        return Results.Json(new { erro = "Nenhuma aba reconhecida. Use o template disponível em GET /api/admin/template." }, statusCode: 400);

    // Ler campos de competência (obrigatórios se EXTRAS presente)
    var nome = form[F.Nome].ToString();
    var inicio = form[F.Inicio].ToString();
    var fim = form[F.Fim].ToString();

    if (string.IsNullOrWhiteSpace(nome) || string.IsNullOrWhiteSpace(inicio) || string.IsNullOrWhiteSpace(fim))
    {
        var meta = form[F.Meta].ToString();
        if (!string.IsNullOrWhiteSpace(meta))
        {
            try
            {
                using var doc = JsonDocument.Parse(meta);
                var r = doc.RootElement;
                if (r.TryGetProperty("nome", out var pn)) nome = pn.GetString();
                if (r.TryGetProperty("inicio", out var pi)) inicio = pi.GetString();
                if (r.TryGetProperty("fim", out var pf)) fim = pf.GetString();
            }
            catch
            {
                return Results.Json(new { erro = "Campo 'meta' com JSON inválido." }, statusCode: 400);
            }
        }
    }

    DateOnly ini = default, f = default;
    nome = nome?.Trim() ?? "";

    if (tipos.Contains(TipoPlanilha.Extras))
    {
        if (nome.Length == 0)
            return Results.Json(new { erro = "Campo 'nome' é obrigatório quando a planilha contém dados de extras." }, statusCode: 400);
        if (!TentarData(inicio, out ini) || !TentarData(fim, out f))
            return Results.Json(new { erro = "Datas 'inicio'/'fim' inválidas (esperado yyyy-MM-dd)." }, statusCode: 400);
        if (f < ini)
            return Results.Json(new { erro = "'fim' deve ser maior ou igual a 'inicio'." }, statusCode: 400);
    }

    object? extrasRes = null, folhaRes = null, divRes = null;
    var abasDetectadas = new List<string>();

    // EXTRAS
    if (tipos.Contains(TipoPlanilha.Extras))
    {
        abasDetectadas.Add("EXTRAS");
        ms.Position = 0;
        var rE = await impExtras.ImportarAsync(ms, nome, ini, f, cu.Sam);
        extrasRes = new
        {
            sucesso = rE.Sucesso,
            competenciaId = rE.CompetenciaId,
            secoes = rE.Secoes,
            lancamentos = rE.Lancamentos,
            erros = rE.Erros,
            avisos = rE.Avisos,
            orfaos = rE.Orfaos,
        };
    }

    // FOLHA
    if (tipos.Contains(TipoPlanilha.Folha))
    {
        abasDetectadas.Add("FOLHA");
        ms.Position = 0;
        var rF = await impFolha.ImportarAsync(ms, null, cu.Sam);
        folhaRes = new
        {
            sucesso = rF.Sucesso,
            competencia = rF.Competencia,
            lancamentos = rF.Lancamentos,
            colaboradores = rF.Colaboradores,
            horas = rF.Horas,
            valor = rF.Valor,
            erros = rF.Erros,
            avisos = rF.Avisos,
        };
    }

    // DIVERGÊNCIAS
    if (tipos.Contains(TipoPlanilha.Divergencias))
    {
        abasDetectadas.Add("DIVERGÊNCIAS");
        var ativa = await store.AtivaAsync();
        if (ativa is null)
        {
            divRes = new
            {
                sucesso = false,
                competencia = (string?)null,
                lancamentos = 0,
                colaboradores = 0,
                erros = new List<string> { "Nenhuma competência ativa. Importe primeiro a planilha de extras." },
                avisos = new List<string>(),
            };
        }
        else
        {
            ms.Position = 0;
            var rD = await impDiv.ImportarAsync(ms, ativa.Id, cu.Sam);
            divRes = new
            {
                sucesso = rD.Sucesso,
                competencia = rD.Competencia,
                lancamentos = rD.Lancamentos,
                colaboradores = rD.Colaboradores,
                erros = rD.Erros,
                avisos = rD.Avisos,
            };
        }
    }

    return Results.Ok(new
    {
        extras = extrasRes,
        folha = folhaRes,
        divergencias = divRes,
        abasDetectadas,
    });
});
```

- [ ] **Step 6: Add `UploadAsync` helper to test Cliente**

In `tests/He.App.Tests/Api/AdminApiTests.cs`, add this method to the `Cliente` class (alongside the existing `ImportarAsync`):

```csharp
public async Task<HttpResponseMessage> UploadAsync(string url, byte[] arquivo,
    string? nome = null, string? inicio = null, string? fim = null,
    string contentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")
{
    await GarantirXsrfAsync();
    using var form = new MultipartFormDataContent();
    if (nome is not null) form.Add(new StringContent(nome), "nome");
    if (inicio is not null) form.Add(new StringContent(inicio), "inicio");
    if (fim is not null) form.Add(new StringContent(fim), "fim");
    var fileContent = new ByteArrayContent(arquivo);
    fileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);
    form.Add(fileContent, "arquivo", "he.xlsx");
    using var req = new HttpRequestMessage(HttpMethod.Post, url) { Content = form };
    Anexar(req);
    req.Headers.Add("X-XSRF-TOKEN", _xsrf!);
    var r = await _http.SendAsync(req);
    Coletar(r);
    return r;
}
```

- [ ] **Step 7: Update existing `/import` tests for unified response format**

The existing test `Import_auditor_cria_competencia_ativa_relinka_e_reporta_orfaos` needs to read from `extras` key. Update the assertions (approximately lines 44-58 of the test):

Change:
```csharp
var root = doc.RootElement;
var compId = root.GetProperty("competenciaId").GetInt32();
Assert.Equal(1, root.GetProperty("secoes").GetInt32());
Assert.Equal(2, root.GetProperty("lancamentos").GetInt32());
Assert.Empty(root.GetProperty("erros").EnumerateArray());
Assert.Empty(root.GetProperty("avisos").EnumerateArray());

var orfaos = root.GetProperty("orfaos").EnumerateArray()
    .Select(o => o.GetProperty("normNome").GetString()!).ToList();
```

To:
```csharp
var root = doc.RootElement;
Assert.Contains("EXTRAS", root.GetProperty("abasDetectadas").EnumerateArray()
    .Select(a => a.GetString()));
var extras = root.GetProperty("extras");
var compId = extras.GetProperty("competenciaId").GetInt32();
Assert.Equal(1, extras.GetProperty("secoes").GetInt32());
Assert.Equal(2, extras.GetProperty("lancamentos").GetInt32());
Assert.Empty(extras.GetProperty("erros").EnumerateArray());
Assert.Empty(extras.GetProperty("avisos").EnumerateArray());

var orfaos = extras.GetProperty("orfaos").EnumerateArray()
    .Select(o => o.GetProperty("normNome").GetString()!).ToList();
```

Also update `Import_estrutura_invalida_400_com_erros` — the response still returns 400 with `{ erro: ... }` when validation fails, so no change needed there. The 400 responses are returned before detection, so they keep the flat format.

- [ ] **Step 8: Write new test — unified import with all 3 types**

```csharp
[Fact]
public async Task Import_unificado_detecta_e_importa_extras_folha_e_divergencias()
{
    using var host = await CriarAsync();
    using var c = new Cliente(host.Factory);
    await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

    var folhaCab = new[] { "CHAPA", "NOME", "DESC. EVENTO", "VALOR EVENTO TOTAL", "MESCOMP", "ANOCOMP" };
    var divCab = new[] { "CHAPA", "NOME", "DATA", "EXTRA EXECUTADAS ACIMA 2H", "INTRAJORNADA", "INTERJORNADA" };

    var xlsx = new XlsxBuilder()
        .ComMapa(("SECAO ALFA", "SUP A", Ger, "DIR A"))
        .ComExtras(("000001", "JOAO", "F", "SECAO ALFA", "SUP A", Ger, "DIR A", "20/08/2026", "1:00"))
        .ComFolha(folhaCab, new object?[] { "000001", "JOAO", "HORA EXTRA 60%", 500.0, 9, 2026 })
        .ComDivergencias(divCab, new object?[] { "000001", "JOAO", "20/08/2026", "02:30", "", "" })
        .Gerar().ToArray();

    var r = await c.ImportarAsync("/api/admin/import", "Setembro/2026", "2026-08-20", "2026-09-19", xlsx);
    Assert.Equal(200, (int)r.StatusCode);

    using var doc = Json(await r.Content.ReadAsStringAsync());
    var root = doc.RootElement;

    var abas = root.GetProperty("abasDetectadas").EnumerateArray()
        .Select(a => a.GetString()).ToList();
    Assert.Contains("EXTRAS", abas);
    Assert.Contains("FOLHA", abas);
    Assert.Contains("DIVERGÊNCIAS", abas);

    // Extras importado
    var extras = root.GetProperty("extras");
    Assert.True(extras.GetProperty("sucesso").GetBoolean());
    Assert.Equal(1, extras.GetProperty("secoes").GetInt32());
    Assert.Equal(1, extras.GetProperty("lancamentos").GetInt32());

    // Folha importada
    var folha = root.GetProperty("folha");
    Assert.True(folha.GetProperty("sucesso").GetBoolean());
    Assert.Equal(1, folha.GetProperty("lancamentos").GetInt32());

    // Divergências importadas
    var div = root.GetProperty("divergencias");
    Assert.True(div.GetProperty("sucesso").GetBoolean());
    Assert.Equal(1, div.GetProperty("lancamentos").GetInt32());
}
```

- [ ] **Step 9: Write test — folha-only import (no nome/inicio/fim required)**

```csharp
[Fact]
public async Task Import_so_folha_nao_exige_campos_de_competencia()
{
    using var host = await CriarAsync();
    using var c = new Cliente(host.Factory);
    await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

    var folhaCab = new[] { "CHAPA", "NOME", "DESC. EVENTO", "VALOR EVENTO TOTAL", "MESCOMP", "ANOCOMP" };
    var xlsx = new XlsxBuilder()
        .ComFolha(folhaCab, new object?[] { "000001", "JOAO", "HORA EXTRA 60%", 500.0, 9, 2026 })
        .Gerar().ToArray();

    // UploadAsync sem nome/inicio/fim
    var r = await c.UploadAsync("/api/admin/import", xlsx);
    Assert.Equal(200, (int)r.StatusCode);

    using var doc = Json(await r.Content.ReadAsStringAsync());
    var root = doc.RootElement;

    Assert.Equal(JsonValueKind.Null, root.GetProperty("extras").ValueKind);
    Assert.NotEqual(JsonValueKind.Null, root.GetProperty("folha").ValueKind);
    Assert.True(root.GetProperty("folha").GetProperty("sucesso").GetBoolean());
    Assert.Contains("FOLHA", root.GetProperty("abasDetectadas").EnumerateArray()
        .Select(a => a.GetString()));
}
```

- [ ] **Step 10: Write test — no recognized tabs returns 400**

```csharp
[Fact]
public async Task Import_sem_abas_reconhecidas_retorna_400()
{
    using var host = await CriarAsync();
    using var c = new Cliente(host.Factory);
    await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

    // Planilha com colunas genéricas que nenhum importador reconhece
    var xlsx = new XlsxBuilder()
        .ComFolha(new[] { "COL1", "COL2" }, new object?[] { "x", "y" })
        .Gerar().ToArray();

    var r = await c.UploadAsync("/api/admin/import", xlsx);
    Assert.Equal(400, (int)r.StatusCode);
    var body = await r.Content.ReadAsStringAsync();
    Assert.Contains("Nenhuma aba reconhecida", body);
}
```

- [ ] **Step 11: Run all tests**

Run (Docker):
```powershell
docker run --rm -v "${PWD}:/src" -w /src mcr.microsoft.com/dotnet/sdk:10.0 dotnet test tests/He.App.Tests -v n
```
Expected: All tests pass.

- [ ] **Step 12: Commit**

```bash
git add src/He.App/Domain/PlanilhaDetector.cs src/He.App/Api/AdminEndpoints.cs tests/He.App.Tests/Domain/PlanilhaDetectorTests.cs tests/He.App.Tests/Api/AdminApiTests.cs
git commit -m "feat(import): POST /api/admin/import detecta abas e importa extras+folha+divergências"
```

---

### Task 3: Simplified frontend — single form + unified result

**Files:**
- Modify: `src/He.App/wwwroot/admin/import.html` (rewrite — single form + template link, keep tables)
- Rewrite: `src/He.App/wwwroot/admin/import.js` (single submit handler + unified result)

**Interfaces:**
- Consumes: `GET /api/admin/template` (Task 1), `POST /api/admin/import` unified response (Task 2)
- Produces: Simplified import UI — no downstream consumers

- [ ] **Step 1: Rewrite import.html**

Replace the contents of `src/He.App/wwwroot/admin/import.html` with:

```html
<!DOCTYPE html>
<html lang="pt-BR">
<head>
<meta charset="UTF-8">
<meta name="viewport" content="width=device-width, initial-scale=1.0">
<title>Importar competência · Horas Extras (Admin)</title>
<meta name="theme-color" content="#EEF3F4" media="(prefers-color-scheme: light)">
<meta name="theme-color" content="#0C2026" media="(prefers-color-scheme: dark)">
<link rel="icon" href="../img/favicon.png">
<link rel="preload" href="../fonts/archivo-var.woff2" as="font" type="font/woff2" crossorigin>
<link rel="stylesheet" href="../painel.css">
<link rel="stylesheet" href="admin.css">
</head>
<body>
<a class="skip" href="#conteudo">Pular para o conteúdo</a>
<header>
  <div class="hd-top">
    <div class="hd-brand">
      <img class="hd-logo" src="../img/chs-agir-branca.png" alt="CHS e AGIR" width="181" height="64" decoding="async" fetchpriority="high">
      <div class="hd-titles">
        <div class="hd-eyebrow">Horas Extras · Gestão de Pessoas</div>
        <h1>Importar competência</h1>
        <div class="hd-period">Suba a planilha unificada (.xlsx) com os dados de extras, folha e divergências.</div>
      </div>
    </div>
    <div class="hd-user"><div id="me"></div></div>
  </div>
  <nav class="adm-nav" aria-label="Administração">
    <a data-pag="index" href="index.html">Visão geral</a>
    <a data-pag="import" class="on" aria-current="page" href="import.html">Importar</a>
    <a data-pag="gestores" href="gestores.html">Gestores</a>
    <a data-pag="relatorio" href="relatorio.html">Relatório</a>
    <a class="right" href="../painel.html">← Voltar ao painel</a>
  </nav>
</header>

<main id="conteudo" tabindex="-1">
  <div id="erro" class="aviso" role="alert" hidden></div>

  <form id="frm" class="form" novalidate>
    <div class="frm-grid">
      <div class="field">
        <label for="mes">Mês de competência</label>
        <input id="mes" name="mes" type="month" required>
        <div class="hint2">Define o nome e sugere o período. Obrigatório se a planilha tiver dados de extras.</div>
      </div>
      <div class="field">
        <label for="nome">Nome da competência</label>
        <input id="nome" name="nome" type="text" placeholder="Ex.: Setembro/2026" spellcheck="false">
        <div class="hint2">Gerado pelo mês; pode ser ajustado.</div>
      </div>
      <div class="field">
        <label for="inicio">Início do período</label>
        <input id="inicio" name="inicio" type="date">
      </div>
      <div class="field">
        <label for="fim">Fim do período</label>
        <input id="fim" name="fim" type="date">
      </div>
      <div class="field full">
        <label for="arquivo">Planilha (.xlsx)</label>
        <input id="arquivo" name="arquivo" type="file" accept=".xlsx" required>
        <div class="hint2"><a class="link" href="/api/admin/template" download>Baixar template</a> — planilha com as 4 abas (Gestores, Extras, Folha, Divergências).</div>
      </div>
    </div>
    <div class="frm-actions">
      <span class="hint-form">A planilha pode conter qualquer combinação de abas. Preencha mês/período apenas se houver dados de extras.</span>
      <button id="btn" class="btn primary" type="submit">Importar</button>
    </div>
  </form>

  <section id="res" class="result" hidden></section>

  <div class="card" style="margin-top:var(--sp-5)">
    <h3>Competências cadastradas</h3>
    <div class="hint">A competência ativa é a exibida no painel. Excluir remove os dados da competência (seções, lançamentos e eventos) — os vínculos do AD são mantidos.</div>
    <div class="scrollx">
      <table class="adm-table">
        <caption class="sr-only">Competências cadastradas</caption>
        <thead><tr>
          <th scope="col">Competência</th>
          <th scope="col">Período</th>
          <th scope="col">Situação</th>
          <th scope="col">Ações</th>
        </tr></thead>
        <tbody id="compsTb"></tbody>
      </table>
    </div>
    <div id="compsVazio" class="cards-empty" hidden></div>
  </div>

  <div class="card" style="margin-top:var(--sp-5)">
    <h3>Folhas importadas (Evolução Mensal)</h3>
    <div class="scrollx">
      <table class="adm-table">
        <caption class="sr-only">Competências da folha</caption>
        <thead><tr>
          <th scope="col">Competência</th>
          <th scope="col">Importada em</th>
          <th scope="col">Ações</th>
        </tr></thead>
        <tbody id="folhaTb"></tbody>
      </table>
    </div>
    <div id="folhaVazio" class="cards-empty" hidden></div>
  </div>

  <div class="card" style="margin-top:var(--sp-5)">
    <h3>Divergências importadas</h3>
    <div class="scrollx">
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
</main>

<footer>Acesso restrito à auditoria · Horas Extras</footer>
<script src="admin.js"></script>
<script src="import.js" defer></script>
</body>
</html>
```

Key changes vs. original:
- Removed the separate Folha form and Divergências form
- Removed `required` from nome, inicio, fim fields (only needed for extras)
- Added template download link below the file input
- Updated hint text to explain the unified behavior
- Kept all 3 delete-tables unchanged (competências, folhas, divergências)

- [ ] **Step 2: Rewrite import.js**

Replace the contents of `src/He.App/wwwroot/admin/import.js` with:

```javascript
  const frm = $('frm'), btn = $('btn'), erro = $('erro'), res = $('res');

  const MESES = ['Janeiro', 'Fevereiro', 'Março', 'Abril', 'Maio', 'Junho',
    'Julho', 'Agosto', 'Setembro', 'Outubro', 'Novembro', 'Dezembro'];
  const nomeDaMes = (mes) => {
    if (!/^\d{4}-\d{2}$/.test(mes || '')) return '';
    const [ano, m] = mes.split('-');
    return MESES[Number(m) - 1] + '/' + ano;
  };
  const iso = (d) => d.getFullYear() + '-' + String(d.getMonth() + 1).padStart(2, '0')
    + '-' + String(d.getDate()).padStart(2, '0');

  $('mes').addEventListener('change', () => {
    const mes = $('mes').value;
    if (!mes) return;
    $('nome').value = nomeDaMes(mes);
    const [ano, m] = mes.split('-').map(Number);
    if (!$('inicio').value) $('inicio').value = iso(new Date(ano, m - 2, 20));
    if (!$('fim').value) $('fim').value = iso(new Date(ano, m - 1, 19));
  });

  const fmtNum = v => (v || 0).toLocaleString('pt-BR', { maximumFractionDigits: 1 });
  const fmtBRL = v => (v || 0).toLocaleString('pt-BR', { style: 'currency', currency: 'BRL' });

  function itemRotulo(x) {
    if (typeof x === 'string') return x;
    if (!x || typeof x !== 'object') return String(x ?? '');
    const base = x.displayName || x.normNome || x.sam || '';
    const suf = x.sam && x.sam !== base ? ' (' + x.sam + ')' : '';
    return base ? base + suf : '(sem identificação)';
  }

  function itens(lista, cls) {
    if (!lista || !lista.length) return '<div class="off">Nenhum item.</div>';
    const amostra = lista.length <= 25 ? lista : lista.slice(0, 25);
    return '<ul>' + amostra.map(x => '<li class="' + (cls || '') + '">' + esc(itemRotulo(x)) + '</li>').join('')
      + (lista.length > 25 ? '<li class="' + (cls || '') + '">… e mais ' + (lista.length - 25).toLocaleString('pt-BR') + ' item(ns).</li>' : '')
      + '</ul>';
  }

  function renderExtrasCard(r) {
    if (!r) return '';
    const nOrf = (r.orfaos || []).length;
    const orfLabel = nOrf + (nOrf === 1 ? ' órfão' : ' órfãos');
    return '<div class="card">' +
      '<h4>Extras</h4>' +
      '<div class="sgrid">' +
        '<div class="stat good"><div class="lbl">Seções</div><div class="val">' + (r.secoes || 0).toLocaleString('pt-BR') + '</div></div>' +
        '<div class="stat good"><div class="lbl">Lançamentos</div><div class="val">' + (r.lancamentos || 0).toLocaleString('pt-BR') + '</div></div>' +
        '<div class="stat' + ((r.erros || []).length ? ' bad' : '') + '"><div class="lbl">Erros</div><div class="val">' + (r.erros || []).length.toLocaleString('pt-BR') + '</div></div>' +
        '<div class="stat' + ((r.avisos || []).length ? ' warn' : '') + '"><div class="lbl">Avisos</div><div class="val">' + (r.avisos || []).length.toLocaleString('pt-BR') + '</div></div>' +
      '</div>' +
      '<div class="bgrid">' +
        '<div class="blist"><h4>Erros <span class="tag">linhas desprezadas</span></h4>' + itens(r.erros, 'bad') + '</div>' +
        '<div class="blist"><h4>Avisos</h4>' + itens(r.avisos, 'warn') + '</div>' +
      '</div>' +
      '<div class="bgrid">' +
        '<div class="blist"><h4>Órfãos <span class="tag">' + orfLabel + '</span></h4>' + itens(r.orfaos) + '</div>' +
        '<div class="blist"><h4>Resultado</h4><div class="off">Competência importada com ' +
          (r.secoes || 0).toLocaleString('pt-BR') + ' seções e ' + (r.lancamentos || 0).toLocaleString('pt-BR') +
          ' lançamentos.</div></div>' +
      '</div></div>';
  }

  function renderFolhaCard(r) {
    if (!r) return '';
    return '<div class="card">' +
      '<h4>Folha — ' + esc(r.competencia || '') + '</h4>' +
      '<div class="sgrid">' +
        '<div class="stat good"><div class="lbl">Lançamentos</div><div class="val">' + (r.lancamentos || 0).toLocaleString('pt-BR') + '</div></div>' +
        '<div class="stat good"><div class="lbl">Colaboradores</div><div class="val">' + (r.colaboradores || 0).toLocaleString('pt-BR') + '</div></div>' +
        '<div class="stat good"><div class="lbl">Horas</div><div class="val">' + fmtNum(r.horas) + '</div></div>' +
        '<div class="stat good"><div class="lbl">Valor</div><div class="val">' + fmtBRL(r.valor) + '</div></div>' +
      '</div>' +
      ((r.avisos || []).length ? '<div class="bgrid"><div class="blist"><h4>Avisos</h4>' + itens(r.avisos, 'warn') + '</div></div>' : '') +
      '</div>';
  }

  function renderDivCard(r) {
    if (!r) return '';
    return '<div class="card">' +
      '<h4>Divergências — ' + esc(r.competencia || '') + '</h4>' +
      '<div class="sgrid">' +
        '<div class="stat good"><div class="lbl">Lançamentos</div><div class="val">' + (r.lancamentos || 0).toLocaleString('pt-BR') + '</div></div>' +
        '<div class="stat good"><div class="lbl">Colaboradores</div><div class="val">' + (r.colaboradores || 0).toLocaleString('pt-BR') + '</div></div>' +
        '<div class="stat' + ((r.erros || []).length ? ' bad' : '') + '"><div class="lbl">Erros</div><div class="val">' + (r.erros || []).length.toLocaleString('pt-BR') + '</div></div>' +
      '</div>' +
      ((r.erros || []).length ? '<div class="bgrid"><div class="blist"><h4>Erros</h4>' + itens(r.erros, 'bad') + '</div></div>' : '') +
      ((r.avisos || []).length ? '<div class="bgrid"><div class="blist"><h4>Avisos</h4>' + itens(r.avisos, 'warn') + '</div></div>' : '') +
      '</div>';
  }

  function renderRes(r) {
    var html = '<h3>Resultado da importação</h3>';
    html += '<div class="off" style="margin-bottom:var(--sp-3)">Abas detectadas: <b>' + (r.abasDetectadas || []).join(', ') + '</b></div>';
    html += renderExtrasCard(r.extras);
    html += renderFolhaCard(r.folha);
    html += renderDivCard(r.divergencias);
    res.innerHTML = html;
    res.hidden = false;
    res.scrollIntoView({ behavior: 'smooth', block: 'start' });
  }

  frm.addEventListener('submit', async ev => {
    ev.preventDefault();
    aviso(erro, '', '');
    const arq = $('arquivo').files[0];
    if (!arq) { aviso(erro, 'Anexe o arquivo .xlsx.', 'err'); return; }
    if (!/\.xlsx$/i.test(arq.name)) { aviso(erro, 'O arquivo deve ter extensão .xlsx.', 'err'); return; }

    btn.disabled = true; btn.textContent = 'Importando…';
    const fd = new FormData();
    fd.append('arquivo', arq);
    const nome = ($('nome').value || '').trim();
    const inicio = $('inicio').value;
    const fim = $('fim').value;
    if (nome) fd.append('nome', nome);
    if (inicio) fd.append('inicio', inicio);
    if (fim) fd.append('fim', fim);

    try {
      const r = await api('/api/admin/import', { method: 'POST', body: fd });
      renderRes(r);
      toast('Importação concluída.', 'ok');
      await carregarCompetencias();
      await carregarFolha();
      await carregarDiv();
    } catch (e) {
      aviso(erro, msgDe(e) || 'Falha na importação. Verifique a estrutura da planilha e tente novamente.', 'err');
    } finally {
      btn.disabled = false; btn.textContent = 'Importar';
    }
  });

  /* ---------- Tabelas (mantidas) ---------- */

  async function carregarCompetencias() {
    try {
      const lista = await api('/api/competencias');
      const tb = $('compsTb');
      $('compsVazio').hidden = lista.length > 0;
      $('compsVazio').innerHTML = lista.length ? '' : '<b>Nenhuma competência cadastrada.</b>';
      tb.innerHTML = lista.map(c =>
        '<tr>' +
          '<td><span class="pessoa">' + esc(c.nome) + '</span></td>' +
          '<td class="mono">' + fmtData(c.periodoInicio) + ' a ' + fmtData(c.periodoFim) + '</td>' +
          '<td>' + (c.ativa ? '<span class="st ok">Ativa</span>' : '<span class="st off">Inativa</span>') + '</td>' +
          '<td><div class="acts"><button type="button" class="btn danger mini" data-excluir="' + c.id + '" data-nome="' + esc(c.nome) + '">Excluir</button></div></td>' +
        '</tr>').join('');
    } catch (e) { /* silencioso */ }
  }

  $('compsTb').addEventListener('click', async e => {
    const b = e.target.closest('button[data-excluir]');
    if (!b) return;
    if (!confirm('Excluir a competência "' + b.dataset.nome + '"?\n\nOs dados (seções, lançamentos e eventos) serão removidos. Os vínculos do AD são mantidos.')) return;
    b.disabled = true;
    try {
      await api('/api/admin/competencias/' + encodeURIComponent(b.dataset.excluir), { method: 'DELETE' });
      toast('Competência excluída.', 'ok');
      await carregarCompetencias();
    } catch (err) {
      aviso(erro, msgDe(err) || 'Não foi possível excluir a competência.', 'err');
      b.disabled = false;
    }
  });

  async function carregarFolha() {
    try {
      const lista = await api('/api/admin/folha/competencias');
      $('folhaVazio').hidden = lista.length > 0;
      $('folhaVazio').innerHTML = lista.length ? '' : '<b>Nenhuma folha importada.</b>';
      $('folhaTb').innerHTML = lista.map(c =>
        '<tr>' +
          '<td><span class="pessoa">' + esc(c.nome) + '</span></td>' +
          '<td class="mono">' + fmtDataHora(c.importadaEm) + '</td>' +
          '<td><div class="acts"><button type="button" class="btn danger mini" data-excluir-folha="' + c.id + '" data-nome="' + esc(c.nome) + '">Excluir</button></div></td>' +
        '</tr>').join('');
    } catch (e) { /* silencioso */ }
  }

  $('folhaTb').addEventListener('click', async e => {
    const b = e.target.closest('button[data-excluir-folha]');
    if (!b) return;
    if (!confirm('Excluir a folha da competência "' + b.dataset.nome + '"?')) return;
    b.disabled = true;
    try {
      await api('/api/admin/folha/competencias/' + encodeURIComponent(b.dataset.excluirFolha), { method: 'DELETE' });
      toast('Folha excluída.', 'ok');
      await carregarFolha();
    } catch (err) {
      aviso(erro, msgDe(err) || 'Não foi possível excluir a folha.', 'err');
      b.disabled = false;
    }
  });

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

  iniciar('import').then(carregarCompetencias).then(carregarFolha).then(carregarDiv).catch(() => {});
```

- [ ] **Step 3: Manual test in browser**

Start the Docker container:
```powershell
docker build -f Dockerfile.localtest -t he-localtest .
docker run --rm -d -p 8080:8080 --name he-localtest he-localtest
```

Open `http://localhost:8080/admin/import.html`, log in as `admin`, and verify:
1. Page loads with a single form (mês, nome, início, fim, arquivo) and a "Baixar template" link
2. Clicking "Baixar template" downloads a file named `template-horas-extras.xlsx`
3. Opening the template shows 4 tabs with headers and example rows
4. The 3 delete-tables load at the bottom (competências, folhas, divergências)
5. Upload an extras-only file → unified result with `extras` card
6. Upload the template filled with data → unified result with all 3 cards

- [ ] **Step 4: Commit**

```bash
git add src/He.App/wwwroot/admin/import.html src/He.App/wwwroot/admin/import.js
git commit -m "feat(import): frontend unificado — 1 formulário + download template + resultado unificado"
```

---

## Docker Validation

After all 3 tasks, run the full Docker build + test:

```powershell
docker build -f Dockerfile.localtest -t he-localtest .
docker run --rm -v "${PWD}:/src" -w /src mcr.microsoft.com/dotnet/sdk:10.0 dotnet test tests/He.App.Tests -v n
```

Expected: Build succeeds, all tests pass.
