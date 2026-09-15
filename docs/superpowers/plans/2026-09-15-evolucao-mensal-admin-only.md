# Evolução Mensal admin-only — Plano de implementação

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Restringir a aba "Evolução Mensal" (valores em R$ de HE por colaborador) a auditores,
movendo-a do painel do gestor (`painel.html`) para uma página dedicada em `wwwroot/admin/`, com a
API correspondente protegida pela policy `Auditor` já usada pelo resto do admin.

**Architecture:** Nenhum mecanismo novo. Reaproveita o `MapGroup("/api/admin").RequireAuthorization("Auditor")`
já existente em `AdminEndpoints.cs` (mesma proteção de `folha/import`, `vinculos`, `backup`) e o padrão
estático de página admin já usado por Importar/Gestores/Relatório (`admin.js` → `iniciar(pagina)` guarda
`papel === 'auditor'` no cliente; a policy no servidor é a barreira real).

**Tech Stack:** ASP.NET Core (.NET 10) minimal API, EF Core + SQLite, xUnit + `WebApplicationFactory`
(testes), HTML/CSS/JS estático (sem build step) + ECharts self-hosted.

## Global Constraints

- `Cache-Control: no-store` em toda resposta de `/api/admin/evolucao` (já era assim em `/api/evolucao`).
- Nenhum mecanismo de autorização novo — só migrar a rota para o `MapGroup` `admin` existente.
- Nenhum log de visualização novo (decisão documentada na spec, seção 5) — só os logs de
  `AuditoriaAdmin` que já existem para ações que alteram dado continuam como estão.
- A rota antiga `GET /api/evolucao` deve deixar de existir (não ficar como alias).
- Seguir o padrão estático já usado pelas páginas admin (duplicação de `<nav class="adm-nav">` por
  arquivo, guarda client-side via `admin.js`/`iniciar(pagina)`) — não introduzir templating novo.
- Comandos de build/test (rodar da raiz do repo, com o SDK no PATH):
  `dotnet build HePainel.sln --nologo` / `dotnet test HePainel.sln --nologo`.

---

## Task 1: Restringir `/api/evolucao` a auditores (backend)

**Files:**
- Modify: `src/He.App/Services/EvolucaoService.cs`
- Modify: `src/He.App/Api/PainelEndpoints.cs:139-161`
- Modify: `src/He.App/Api/AdminEndpoints.cs:255-276`
- Modify: `tests/He.App.Tests/Api/AdminApiTests.cs`
- Modify: `tests/He.App.Tests/Api/PainelApiTests.cs`

**Interfaces:**
- Produces: `EvolucaoService.MontarAsync(IReadOnlyCollection<int>? competenciaIds, string? dir, string? ger, string? sup)` —
  mesmo shape de retorno de hoje (`object?`, `null` quando não há folha importada), só sem o parâmetro
  `escopoNorm`. Task 2 (frontend) não depende desta assinatura — só do endpoint HTTP `GET /api/admin/evolucao`.

- [ ] **Step 1: Adicionar o helper `SeedFolhaAsync` em `AdminApiTests.cs` (ainda não existe lá)**

Em `tests/He.App.Tests/Api/AdminApiTests.cs`, logo após o método `SeedVinculoAsync` (linhas 407-412),
adicionar:

```csharp
    private static async Task SeedFolhaAsync(WebApplicationFactory<Program> factory, FolhaDados dados)
    {
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<HeStore>();
        await store.SubstituirFolhaAsync(dados, "admin");
    }
```

- [ ] **Step 2: Escrever os testes que falham (ainda sem a rota `/api/admin/evolucao`)**

Em `tests/He.App.Tests/Api/AdminApiTests.cs`, no método `Nao_auditor_recebe_403_em_admin` (linhas
161-173), acrescentar uma linha depois da asserção de `/api/admin/vinculos` (depois da linha 172):

```csharp
        Assert.Equal(403, (int)(await c.GetAsync("/api/admin/evolucao")).StatusCode);
```

Ainda em `AdminApiTests.cs`, adicionar um novo teste (pode ir logo depois de
`Nao_auditor_recebe_403_em_admin`, antes de `Ad_search_com_q_curto_400`):

```csharp
    [Fact]
    public async Task Evolucao_auditor_ve_tudo_sem_folha_404_e_rota_antiga_some()
    {
        using var host = await CriarAsync();
        using var c = new Cliente(host.Factory);
        await c.PostJsonAsync("/api/login", new { usuario = "admin", senha = "x" });

        var semFolha = await c.GetAsync("/api/admin/evolucao");
        Assert.Equal(404, (int)semFolha.StatusCode);
        using (var vazio = Json(await semFolha.Content.ReadAsStringAsync()))
            Assert.Equal("semFolha", vazio.RootElement.GetProperty("motivo").GetString());

        await SeedFolhaAsync(host.Factory, new FolhaDados
        {
            Nome = "04/2026",
            Ano = 2026,
            Mes = 4,
            Lancamentos =
            {
                new FolhaLancamentoDados { Chapa = "1", Nome = "A", Secao = "S1", Supervisor = "X", Gerencia = "G1", Diretoria = "D1", Evento = "HE100", Horas = 5, Valor = 200 },
                new FolhaLancamentoDados { Chapa = "2", Nome = "B", Secao = "S2", Supervisor = "Y", Gerencia = "G2", Diretoria = "D2", Evento = "HE60", Horas = 3, Valor = 90 },
            }
        });

        var r = await c.GetAsync("/api/admin/evolucao");
        Assert.Equal(200, (int)r.StatusCode);
        Assert.True(r.Headers.TryGetValues("Cache-Control", out var cc)
            && cc.Contains("no-store", StringComparer.OrdinalIgnoreCase));
        using var doc = Json(await r.Content.ReadAsStringAsync());
        Assert.Equal(2, doc.RootElement.GetProperty("colaboradores").EnumerateArray().Count());
        Assert.Equal(290m, doc.RootElement.GetProperty("kpis").GetProperty("valor").GetDecimal());
        Assert.Single(doc.RootElement.GetProperty("meses").EnumerateArray());

        // Rota antiga não deve mais existir — a Evolução Mensal só vive sob /api/admin agora.
        Assert.Equal(404, (int)(await c.GetAsync("/api/evolucao")).StatusCode);
    }
```

Em `tests/He.App.Tests/Api/PainelApiTests.cs`, no método `Sem_sessao_me_e_dados_401` (linhas 96-104),
acrescentar uma linha depois da asserção de `/api/dados` (depois da linha 103):

```csharp
        Assert.Equal(401, (int)(await c.GetAsync("/api/admin/evolucao")).StatusCode);
```

- [ ] **Step 3: Rodar os testes e confirmar que as 3 novas asserções falham**

Run: `dotnet test HePainel.sln --nologo --filter "FullyQualifiedName~AdminApiTests|FullyQualifiedName~PainelApiTests"`

Expected: `Nao_auditor_recebe_403_em_admin`, `Evolucao_auditor_ve_tudo_sem_folha_404_e_rota_antiga_some`
e `Sem_sessao_me_e_dados_401` falham (rota `/api/admin/evolucao` ainda não existe → 404 em vez de
403/401, e o corpo de `semFolha`/`kpis` não bate). Os demais testes continuam passando.

- [ ] **Step 4: Remover o escopo por gestor de `EvolucaoService.MontarAsync`**

Em `src/He.App/Services/EvolucaoService.cs`, substituir as linhas 7-26:

```csharp
/// Agrega a folha (por competência) para a aba "Evolução Mensal", já escopada por área.
public sealed class EvolucaoService(HeStore store)
{
    public async Task<object?> MontarAsync(IReadOnlyCollection<int>? competenciaIds,
        string? dir, string? ger, string? sup, string? escopoNorm)
    {
        var todas = await store.ListarFolhaCompetenciasAsync();
        if (todas.Count == 0) return null;

        var selecionadas = competenciaIds is { Count: > 0 }
            ? todas.Where(c => competenciaIds.Contains(c.Id)).ToList()
            : todas;
        if (selecionadas.Count == 0) return null;

        var ids = selecionadas.Select(c => c.Id).ToList();
        var q = store.FolhaLancamentosDe(ids);
        if (escopoNorm is not null)
            q = q.Where(l => l.NormSupervisor == escopoNorm || l.NormGerencia == escopoNorm || l.NormDiretoria == escopoNorm);

        var baseRows = await q.ToListAsync();
```

por:

```csharp
/// Agrega a folha (por competência) para a aba "Evolução Mensal" (admin-only, sempre o total).
public sealed class EvolucaoService(HeStore store)
{
    public async Task<object?> MontarAsync(IReadOnlyCollection<int>? competenciaIds,
        string? dir, string? ger, string? sup)
    {
        var todas = await store.ListarFolhaCompetenciasAsync();
        if (todas.Count == 0) return null;

        var selecionadas = competenciaIds is { Count: > 0 }
            ? todas.Where(c => competenciaIds.Contains(c.Id)).ToList()
            : todas;
        if (selecionadas.Count == 0) return null;

        var ids = selecionadas.Select(c => c.Id).ToList();
        var baseRows = await store.FolhaLancamentosDe(ids).ToListAsync();
```

O resto do método (a partir de `// Opções dos filtros...`, linha 28 em diante) não muda.

- [ ] **Step 5: Remover a rota antiga de `PainelEndpoints.cs`**

Em `src/He.App/Api/PainelEndpoints.cs`, substituir:

```csharp
                return MontarPayload(ativa, visSecs, lancs, rotulo, ehAuditor);
            });

        app.MapGet("/api/evolucao", async (int[]? comp, string? dir, string? ger, string? sup,
                ICurrentUser cu, HeStore store, IAuthorizationService authz, EvolucaoService evo,
                HttpContext ctx) =>
            {
                ctx.Response.Headers.CacheControl = "no-store";

                var ehAuditor = (await authz.AuthorizeAsync(ctx.User, "Auditor")).Succeeded;
                string? escopoNorm = null;
                if (!ehAuditor)
                {
                    var vinculo = await store.PorSidAsync(cu.Sid);
                    if (vinculo is null)
                        return Results.Json(new { motivo = "semVinculo" }, statusCode: 403);
                    escopoNorm = vinculo.NormNome;
                }

                var payload = await evo.MontarAsync(comp, dir, ger, sup, escopoNorm);
                if (payload is null)
                    return Results.Json(new { motivo = "semFolha" }, statusCode: 404);

                return Results.Ok(payload);
            });

        app.MapPost("/api/audit", async (AuditDto d, ICurrentUser cu, HeStore store, IMemoryCache cache,
```

por:

```csharp
                return MontarPayload(ativa, visSecs, lancs, rotulo, ehAuditor);
            });

        app.MapPost("/api/audit", async (AuditDto d, ICurrentUser cu, HeStore store, IMemoryCache cache,
```

- [ ] **Step 6: Adicionar a rota nova em `AdminEndpoints.cs`, dentro do grupo `admin`**

Em `src/He.App/Api/AdminEndpoints.cs`, substituir:

```csharp
            var ok = await store.ExcluirFolhaCompetenciaAsync(id, cu.Sam);
            return ok ? Results.NoContent() : Results.NotFound();
        });

        admin.MapPost("/vinculos", async (VincularDto d, HttpContext ctx, IAntiforgery af, HeStore store, ICurrentUser cu) =>
```

por:

```csharp
            var ok = await store.ExcluirFolhaCompetenciaAsync(id, cu.Sam);
            return ok ? Results.NoContent() : Results.NotFound();
        });

        admin.MapGet("/evolucao", async (int[]? comp, string? dir, string? ger, string? sup,
                EvolucaoService evo, HttpContext ctx) =>
        {
            ctx.Response.Headers.CacheControl = "no-store";

            var payload = await evo.MontarAsync(comp, dir, ger, sup);
            if (payload is null)
                return Results.Json(new { motivo = "semFolha" }, statusCode: 404);

            return Results.Ok(payload);
        });

        admin.MapPost("/vinculos", async (VincularDto d, HttpContext ctx, IAntiforgery af, HeStore store, ICurrentUser cu) =>
```

`EvolucaoService` já está registrado no DI (usado antes em `PainelEndpoints.cs`) e `using He.App.Services;`
já existe no topo de `AdminEndpoints.cs` (linha 7) — nenhum using novo necessário.

- [ ] **Step 7: Remover os 2 testes obsoletos de `PainelApiTests.cs`**

Em `tests/He.App.Tests/Api/PainelApiTests.cs`, remover os dois métodos de teste completos:
`Evolucao_agrega_folha_e_respeita_escopo_do_gestor` (linhas 274-307) e
`Evolucao_auditor_ve_tudo_e_sem_folha_404` (linhas 309-339) — incluindo os atributos `[Fact]` de
cada um. Eles testavam comportamento que acabou de ser retirado (gestor enxergando `/api/evolucao`
com 200, e a própria rota antiga) — foram substituídos pelo teste do Step 2 em `AdminApiTests.cs`.

- [ ] **Step 8: Build**

Run: `dotnet build HePainel.sln --nologo`

Expected: build sem erros (0 Error(s)).

- [ ] **Step 9: Rodar a suíte inteira e confirmar que tudo passa**

Run: `dotnet test HePainel.sln --nologo`

Expected: todos os testes passam, incluindo os 3 novos do Step 2 e os demais testes de
`AdminApiTests`/`PainelApiTests` que não foram tocados.

- [ ] **Step 10: Commit**

```bash
git add src/He.App/Services/EvolucaoService.cs src/He.App/Api/PainelEndpoints.cs src/He.App/Api/AdminEndpoints.cs tests/He.App.Tests/Api/AdminApiTests.cs tests/He.App.Tests/Api/PainelApiTests.cs
git commit -m "feat: restringe Evolucao Mensal (valores de HE) a auditores"
```

---

## Task 2: Mover a UI da Evolução Mensal para `wwwroot/admin/`

**Files:**
- Create: `src/He.App/wwwroot/admin/evolucao.html`
- Create: `src/He.App/wwwroot/admin/evolucao.js`
- Delete: `src/He.App/wwwroot/evolucao.js`
- Modify: `src/He.App/wwwroot/painel.html`
- Modify: `src/He.App/wwwroot/painel.js`
- Modify: `src/He.App/wwwroot/admin/index.html`
- Modify: `src/He.App/wwwroot/admin/import.html`
- Modify: `src/He.App/wwwroot/admin/gestores.html`
- Modify: `src/He.App/wwwroot/admin/relatorio.html`

**Interfaces:**
- Consumes: `GET /api/admin/evolucao` (produzido na Task 1) — mesmo payload JSON de antes
  (`competencias`, `selecionadas`, `filtros`, `kpis`, `meses`, `eventos`, `topSecoes`,
  `colaboradores`, `topColaboradores`, `porDiretoria`).
- Consumes: globais definidos em `admin/admin.js` — `$`, `esc`, `api`, `iniciar(pagina)` (Promise
  que resolve com `{ papel, ... }` e já redireciona para `sem-acesso.html` se `papel !== 'auditor'`).

- [ ] **Step 1: Criar `src/He.App/wwwroot/admin/evolucao.html`**

```html
<!DOCTYPE html>
<html lang="pt-BR">
<head>
<meta charset="UTF-8">
<meta name="viewport" content="width=device-width, initial-scale=1.0">
<title>Evolução Mensal · Horas Extras (Admin)</title>
<meta name="theme-color" content="#EEF3F4" media="(prefers-color-scheme: light)">
<meta name="theme-color" content="#0C2026" media="(prefers-color-scheme: dark)">
<link rel="icon" href="../img/chs-agir.png">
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
        <h1>Evolução Mensal</h1>
        <div class="hd-period">Valores pagos em horas extras por competência — acesso restrito à auditoria.</div>
      </div>
    </div>
    <div class="hd-user"><div id="me"></div></div>
  </div>
  <nav class="adm-nav" aria-label="Administração">
    <a data-pag="index" href="index.html">Visão geral</a>
    <a data-pag="import" href="import.html">Importar</a>
    <a data-pag="gestores" href="gestores.html">Gestores</a>
    <a data-pag="relatorio" href="relatorio.html">Relatório</a>
    <a data-pag="evolucao" class="on" aria-current="page" href="evolucao.html">Evolução Mensal</a>
    <a class="right" href="../painel.html">← Voltar ao painel</a>
  </nav>
</header>

<main id="conteudo" tabindex="-1">
  <div class="card mb-4">
    <div class="filters evo-filters">
      <div class="f evo-comp">
        <label id="evoCompLbl">Competências</label>
        <div class="chips" id="evoComp" role="group" aria-labelledby="evoCompLbl"></div>
      </div>
      <div class="f"><label for="evoDir">Diretoria</label><select id="evoDir"></select></div>
      <div class="f"><label for="evoGer">Gerência</label><select id="evoGer"></select></div>
      <div class="f"><label for="evoSup">Supervisão</label><select id="evoSup"></select></div>
      <button id="evoClear" type="button">Limpar filtros</button>
      <button id="evoCsv" type="button">Exportar CSV</button>
    </div>
    <div class="hint hint-tight" id="evoResumo">Carregando a folha…</div>
  </div>

  <div class="kpis">
    <div class="kpi"><div class="lbl">Valor pago</div><div class="val mono" id="evk1">—</div><div class="sub">total no período selecionado</div></div>
    <div class="kpi"><div class="lbl">Custo c/ DSR</div><div class="val mono" id="evk2">—</div><div class="sub">horas extras + reflexo de DSR</div></div>
    <div class="kpi"><div class="lbl">Horas extras</div><div class="val mono" id="evk3">—</div><div class="sub">soma das horas lançadas</div></div>
    <div class="kpi"><div class="lbl">Colaboradores</div><div class="val mono" id="evk4">—</div><div class="sub">com HE no período</div></div>
  </div>

  <div class="grid2">
    <div class="card"><h3>Evolução mensal</h3><div class="hint">Valor pago e horas por competência</div><div class="evo-chart" id="evcEvolucao" role="img" aria-label="Gráfico de evolução mensal"></div></div>
    <div class="card"><h3>Composição do custo</h3><div class="hint">Participação de cada evento no valor pago</div><div class="evo-chart" id="evcComposicao" role="img" aria-label="Gráfico de composição do custo"></div></div>
  </div>
  <div class="grid2">
    <div class="card"><h3>Seções que mais pagaram</h3><div class="hint">Top 20 por valor pago</div><div class="evo-chart evo-tall" id="evcSecoes" role="img" aria-label="Gráfico das seções que mais pagaram"></div></div>
    <div class="card"><h3>Top 15 colaboradores</h3><div class="hint">Maiores valores individuais</div><div class="evo-chart evo-tall" id="evcColabs" role="img" aria-label="Gráfico dos maiores colaboradores"></div></div>
  </div>
  <div class="card mb-4"><h3>Evolução por diretoria</h3><div class="hint">Valor pago por competência em cada diretoria</div><div class="evo-chart evo-tall" id="evcDir" role="img" aria-label="Gráfico de evolução por diretoria"></div></div>

  <div class="card">
    <h3>Consulta de colaborador</h3>
    <div class="tbar">
      <input id="evoQ" type="search" placeholder="Buscar por nome, chapa, seção ou diretoria…" aria-label="Buscar colaborador" autocomplete="off">
      <span class="tcount" id="evoTcount"></span>
    </div>
    <div class="scrollx" tabindex="0" role="region" aria-label="Colaboradores na folha">
      <table>
        <caption class="sr-only">Colaboradores com horas extras na folha</caption>
        <thead><tr>
          <th class="num" scope="col">#</th>
          <th scope="col">Colaborador</th>
          <th scope="col">Seção</th>
          <th scope="col">Diretoria</th>
          <th class="num" scope="col">Horas</th>
          <th class="num" scope="col">Valor</th>
        </tr></thead>
        <tbody id="evoTb"></tbody>
      </table>
    </div>
  </div>
</main>

<footer>Acesso restrito à auditoria · Horas Extras</footer>
<script src="admin.js"></script>
<script src="../vendor/echarts.min.js" defer></script>
<script src="evolucao.js" defer></script>
</body>
</html>
```

- [ ] **Step 2: Criar `src/He.App/wwwroot/admin/evolucao.js` (versão adaptada do `evolucao.js` atual)**

```javascript
/* Evolução Mensal (admin) — folha por competência, ECharts self-hosted.
   Página dedicada em /admin, restrita a auditores; guarda client-side em admin.js (iniciar). */
(function () {
  'use strict';

  const $ = id => document.getElementById(id);
  const esc = s => String(s ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
  const INTL_NUM = new Intl.NumberFormat('pt-BR');
  const BRL = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' });
  const BRL0 = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL', maximumFractionDigits: 0 });
  const fmtHM = h => { const t = Math.round(h * 60); return Math.floor(t / 60).toLocaleString('pt-BR') + 'h' + String(t % 60).padStart(2, '0'); };
  const fmtH = h => h.toLocaleString('pt-BR', { minimumFractionDigits: 1, maximumFractionDigits: 1 }) + 'h';

  async function api(url) {
    const r = await fetch(url, { credentials: 'same-origin' });
    if (r.status === 401) { location.href = '../login.html'; throw new Error('401'); }
    if (r.status === 403) { location.href = '../sem-acesso.html'; throw new Error('403'); }
    if (r.status === 404) return null;
    if (!r.ok) throw new Error(r.status);
    return r.json();
  }

  const NOMES = { HE60: 'HE 60%', HE100: 'HE 100%', DSR: 'DSR', DIF: 'Diferenças', OUTRO: 'Outros' };
  const CORES = { HE60: '#0F6A7A', HE100: '#E8772E', DSR: '#3DBFA0', DIF: '#8A6FB0', OUTRO: '#8AA6AD' };

  let D = null;          // payload atual
  let comp = null;       // Set de ids selecionados
  let filtro = { dir: '', ger: '', sup: '' };
  let q = '';
  let carregando = false;
  const charts = {};

  function cssVar(nome) {
    return getComputedStyle(document.documentElement).getPropertyValue(nome).trim();
  }
  function tema() {
    return {
      ink: cssVar('--ink') || '#13313A',
      ink3: cssVar('--ink-3') || '#5A7178',
      line: cssVar('--line') || '#DCE6E8',
      teal: cssVar('--bar') || '#0F6A7A',
      amber: cssVar('--amber') || '#E8772E',
    };
  }

  function params() {
    const u = new URLSearchParams();
    if (comp && comp.size) [...comp].forEach(id => u.append('comp', id));
    if (filtro.dir) u.set('dir', filtro.dir);
    if (filtro.ger) u.set('ger', filtro.ger);
    if (filtro.sup) u.set('sup', filtro.sup);
    return u.toString();
  }

  async function carregar() {
    if (carregando) return;
    carregando = true;
    $('evoResumo').textContent = 'Carregando a folha…';
    try {
      D = await api('/api/admin/evolucao' + (params() ? '?' + params() : ''));
    } catch (e) {
      D = null;
    } finally {
      carregando = false;
    }
    if (D === null) {
      $('evoResumo').innerHTML = 'Nenhuma folha importada. Importe as competências em <a class="link" href="import.html">Importar</a>.';
      ['evk1', 'evk2', 'evk3', 'evk4'].forEach(k => $(k).textContent = '—');
      $('evoTb').innerHTML = '';
      return;
    }
    if (!comp) comp = new Set(D.selecionadas.map(nome => nomeId(nome)));
    preencherChips();
    preencherSelects();
    render();
  }

  function nomeId(nome) {
    const c = (D.competencias || []).find(x => x.Nome === nome || x.nome === nome);
    return String(c ? (c.Id ?? c.id) : nome);
  }

  function preencherChips() {
    const el = $('evoComp');
    el.innerHTML = (D.competencias || []).map(c => {
      const id = String(c.Id ?? c.id);
      const on = comp.has(id);
      return `<button type="button" class="chip" data-id="${esc(id)}" aria-pressed="${on}">${esc(c.Nome ?? c.nome)}</button>`;
    }).join('');
    el.querySelectorAll('.chip').forEach(b => b.addEventListener('click', () => {
      const id = b.dataset.id;
      if (comp.has(id)) { if (comp.size <= 1) return; comp.delete(id); }
      else comp.add(id);
      b.setAttribute('aria-pressed', String(comp.has(id)));
      carregar();
    }));
  }

  function preencherSelects() {
    const f = (D.filtros || {});
    const opts = (sel, vals, ph, atual) => {
      sel.innerHTML = '<option value="">' + ph + '</option>' + vals.map(v => `<option>${esc(v)}</option>`).join('');
      sel.value = vals.includes(atual) ? atual : '';
    };
    opts($('evoDir'), f.diretorias || [], 'Todas as diretorias', filtro.dir);
    opts($('evoGer'), f.gerencias || [], 'Todas as gerências', filtro.ger);
    opts($('evoSup'), f.supervisoes || [], 'Todas as supervisões', filtro.sup);
  }

  function render() {
    const k = D.kpis || {};
    $('evk1').textContent = BRL.format(k.valor || 0);
    $('evk2').textContent = BRL.format(k.custoDsr || 0);
    $('evk3').textContent = fmtHM(k.horas || 0);
    $('evk4').textContent = INTL_NUM.format(k.colaboradores || 0);

    const nomes = (D.selecionadas || []).join(' · ');
    const recorte = [filtro.dir, filtro.ger, filtro.sup].filter(Boolean).join(' › ');
    $('evoResumo').innerHTML = '<b>' + esc(nomes) + '</b>' + (recorte ? ' · recorte: ' + esc(recorte) : ' · toda a área visível');

    desenhar();
    tabela();
  }

  function base(extra) {
    const t = tema();
    return Object.assign({
      color: [t.teal, t.amber, '#3DBFA0', '#8A6FB0', '#8AA6AD'],
      textStyle: { fontFamily: "Archivo, 'Segoe UI', system-ui, sans-serif", color: t.ink },
      grid: { left: 8, right: 12, top: 40, bottom: 8, containLabel: true },
      tooltip: { trigger: 'axis', valueFormatter: v => BRL.format(v || 0) },
      aria: { enabled: true },
    }, extra);
  }

  function chart(id) {
    const el = $(id);
    if (!el) return null;
    if (!charts[id]) charts[id] = echarts.init(el, null, { renderer: 'canvas' });
    return charts[id];
  }

  function desenhar() {
    if (typeof echarts === 'undefined') return;
    const t = tema();
    const meses = D.meses || [];

    chart('evcEvolucao').setOption(base({
      tooltip: { trigger: 'axis' },
      legend: { top: 0, data: ['Valor pago', 'Horas'] },
      xAxis: { type: 'category', data: meses.map(m => m.nome), axisLine: { lineStyle: { color: t.line } } },
      yAxis: [
        { type: 'value', name: 'R$', axisLabel: { formatter: v => (v / 1000).toLocaleString('pt-BR') + 'k' }, splitLine: { lineStyle: { color: t.line } } },
        { type: 'value', name: 'horas', axisLabel: { formatter: v => INTL_NUM.format(v) }, splitLine: { show: false } },
      ],
      series: [
        { name: 'Valor pago', type: 'bar', data: meses.map(m => m.valor), itemStyle: { color: t.teal, borderRadius: [4, 4, 0, 0] }, tooltip: { valueFormatter: v => BRL.format(v || 0) } },
        { name: 'Horas', type: 'line', yAxisIndex: 1, smooth: true, data: meses.map(m => m.horas), itemStyle: { color: t.amber }, tooltip: { valueFormatter: v => fmtHM(v || 0) } },
      ],
    }), true);

    chart('evcComposicao').setOption(base({
      tooltip: { trigger: 'item', valueFormatter: v => BRL.format(v || 0) },
      legend: { bottom: 0 },
      series: [{
        type: 'pie', radius: ['45%', '70%'], center: ['50%', '45%'],
        data: (D.eventos || []).map(e => ({ name: NOMES[e.evento] || e.evento, value: e.valor, itemStyle: { color: CORES[e.evento] } })),
        label: { formatter: '{b}\n{d}%', color: t.ink },
      }],
    }), true);

    const sec = (D.topSecoes || []).slice().reverse();
    chart('evcSecoes').setOption(base({
      tooltip: { trigger: 'axis', valueFormatter: v => BRL.format(v || 0) },
      grid: { left: 8, right: 60, top: 16, bottom: 8, containLabel: true },
      xAxis: { type: 'value', axisLabel: { formatter: v => (v / 1000).toLocaleString('pt-BR') + 'k' }, splitLine: { lineStyle: { color: t.line } } },
      yAxis: { type: 'category', data: sec.map(s => s.secao), axisLabel: { width: 180, overflow: 'truncate', color: t.ink } },
      series: [{ type: 'bar', data: sec.map(s => s.valor), itemStyle: { color: t.teal, borderRadius: [0, 4, 4, 0] }, label: { show: true, position: 'right', formatter: p => BRL0.format(p.value), color: t.ink3 } }],
    }), true);

    const col = (D.topColaboradores || []).slice().reverse();
    chart('evcColabs').setOption(base({
      tooltip: { trigger: 'axis', valueFormatter: v => BRL.format(v || 0) },
      grid: { left: 8, right: 60, top: 16, bottom: 8, containLabel: true },
      xAxis: { type: 'value', axisLabel: { formatter: v => (v / 1000).toLocaleString('pt-BR') + 'k' }, splitLine: { lineStyle: { color: t.line } } },
      yAxis: { type: 'category', data: col.map(c => c.nome), axisLabel: { width: 180, overflow: 'truncate', color: t.ink } },
      series: [{ type: 'bar', data: col.map(c => c.valor), itemStyle: { color: t.amber, borderRadius: [0, 4, 4, 0] }, label: { show: true, position: 'right', formatter: p => BRL0.format(p.value), color: t.ink3 } }],
    }), true);

    const dirs = D.porDiretoria || [];
    const paleta = [t.teal, t.amber, '#3DBFA0', '#8A6FB0', '#C2504B', '#4E7FB5', '#B58B3A'];
    chart('evcDir').setOption(base({
      tooltip: { trigger: 'axis' },
      legend: { top: 0, type: 'scroll' },
      xAxis: { type: 'category', data: meses.map(m => m.nome), axisLine: { lineStyle: { color: t.line } } },
      yAxis: { type: 'value', axisLabel: { formatter: v => (v / 1000).toLocaleString('pt-BR') + 'k' }, splitLine: { lineStyle: { color: t.line } } },
      series: dirs.map((d, i) => ({
        name: d.diretoria, type: 'line', smooth: true,
        data: (d.meses || []).map(m => m.valor),
        itemStyle: { color: paleta[i % paleta.length] },
      })),
    }), true);
  }

  function tabela() {
    const lista = D.colaboradores || [];
    const termo = q.trim().toLowerCase();
    const filtrada = termo
      ? lista.filter(c => (c.nome + ' ' + c.chapa + ' ' + c.secao + ' ' + c.diretoria).toLowerCase().includes(termo))
      : lista;
    const rank = new Map();
    lista.forEach((c, i) => rank.set(c.chapa + c.nome, i + 1));
    $('evoTb').innerHTML = filtrada.slice(0, 100).map(c => `<tr class="static">
      <td class="num"><span class="pos">${rank.get(c.chapa + c.nome)}º</span></td>
      <td><strong>${esc(c.nome)}</strong><br><span class="cell-sub">Chapa ${esc(c.chapa)} · ${esc(c.funcao)}</span></td>
      <td>${esc(c.secao)}</td><td>${esc(c.diretoria)}</td>
      <td class="num mono">${fmtHM(c.horas)}</td>
      <td class="num mono"><strong>${BRL.format(c.valor)}</strong></td>
    </tr>`).join('') || '<tr><td colspan="6" class="empty">Nenhum colaborador encontrado.</td></tr>';
    $('evoTcount').textContent = INTL_NUM.format(filtrada.length) + ' colaboradores' + (filtrada.length > 100 ? ' (exibindo 100)' : '');
  }

  function csv() {
    if (!D) return;
    const cab = ['Chapa', 'Nome', 'Funcao', 'Secao', 'Diretoria', 'Horas', 'Valor'];
    const linhas = (D.colaboradores || []).map(c => [c.chapa, c.nome, c.funcao, c.secao, c.diretoria, String(c.horas).replace('.', ','), String(c.valor).replace('.', ',')]);
    const txt = '﻿' + [cab, ...linhas].map(l => l.map(x => '"' + String(x).replace(/"/g, '""') + '"').join(';')).join('\r\n');
    const nome = 'evolucao-mensal-' + (D.selecionadas || []).join('_').replace(/\//g, '-') + '.csv';
    const a = document.createElement('a');
    a.href = URL.createObjectURL(new Blob([txt], { type: 'text/csv;charset=utf-8' }));
    a.download = nome;
    a.click();
    URL.revokeObjectURL(a.href);
  }

  $('evoDir').addEventListener('change', e => { filtro.dir = e.target.value; filtro.ger = filtro.sup = ''; carregar(); });
  $('evoGer').addEventListener('change', e => { filtro.ger = e.target.value; filtro.sup = ''; carregar(); });
  $('evoSup').addEventListener('change', e => { filtro.sup = e.target.value; carregar(); });
  $('evoClear').addEventListener('click', () => {
    filtro = { dir: '', ger: '', sup: '' };
    if (D) comp = new Set(D.competencias.map(c => String(c.Id ?? c.id)));
    q = ''; $('evoQ').value = '';
    carregar();
  });
  $('evoCsv').addEventListener('click', csv);
  $('evoQ').addEventListener('input', e => { q = e.target.value; tabela(); });

  let redimensionar = null;
  window.addEventListener('resize', () => {
    clearTimeout(redimensionar);
    redimensionar = setTimeout(() => Object.values(charts).forEach(c => c.resize()), 150);
  });

  iniciar('evolucao').then(carregar).catch(() => {});
})();
```

- [ ] **Step 3: Apagar o `evolucao.js` antigo (raiz de `wwwroot`)**

```bash
git rm src/He.App/wwwroot/evolucao.js
```

- [ ] **Step 4: Remover a aba/página 4 e os scripts de `painel.html`**

Em `src/He.App/wwwroot/painel.html`, remover a linha do botão da aba (linha 34):

```html
    <button id="tab-p4" data-pg="p4" role="tab" aria-selected="false" aria-controls="p4">Evolução Mensal</button>
```

Remover por completo o bloco da "PÁGINA 4" — substituir:

```html
  </section>

  <!-- PÁGINA 4 — Evolução Mensal (folha por competência) -->
  <section class="page" id="p4" role="tabpanel" aria-labelledby="tab-p4">
    <div class="card mb-4">
      <div class="filters evo-filters">
        <div class="f evo-comp">
          <label id="evoCompLbl">Competências</label>
          <div class="chips" id="evoComp" role="group" aria-labelledby="evoCompLbl"></div>
        </div>
        <div class="f"><label for="evoDir">Diretoria</label><select id="evoDir"></select></div>
        <div class="f"><label for="evoGer">Gerência</label><select id="evoGer"></select></div>
        <div class="f"><label for="evoSup">Supervisão</label><select id="evoSup"></select></div>
        <button id="evoClear" type="button">Limpar filtros</button>
        <button id="evoCsv" type="button">Exportar CSV</button>
      </div>
      <div class="hint hint-tight" id="evoResumo">Carregando a folha…</div>
    </div>

    <div class="kpis">
      <div class="kpi"><div class="lbl">Valor pago</div><div class="val mono" id="evk1">—</div><div class="sub">total no período selecionado</div></div>
      <div class="kpi"><div class="lbl">Custo c/ DSR</div><div class="val mono" id="evk2">—</div><div class="sub">horas extras + reflexo de DSR</div></div>
      <div class="kpi"><div class="lbl">Horas extras</div><div class="val mono" id="evk3">—</div><div class="sub">soma das horas lançadas</div></div>
      <div class="kpi"><div class="lbl">Colaboradores</div><div class="val mono" id="evk4">—</div><div class="sub">com HE no período</div></div>
    </div>

    <div class="grid2">
      <div class="card"><h3>Evolução mensal</h3><div class="hint">Valor pago e horas por competência</div><div class="evo-chart" id="evcEvolucao" role="img" aria-label="Gráfico de evolução mensal"></div></div>
      <div class="card"><h3>Composição do custo</h3><div class="hint">Participação de cada evento no valor pago</div><div class="evo-chart" id="evcComposicao" role="img" aria-label="Gráfico de composição do custo"></div></div>
    </div>
    <div class="grid2">
      <div class="card"><h3>Seções que mais pagaram</h3><div class="hint">Top 20 por valor pago</div><div class="evo-chart evo-tall" id="evcSecoes" role="img" aria-label="Gráfico das seções que mais pagaram"></div></div>
      <div class="card"><h3>Top 15 colaboradores</h3><div class="hint">Maiores valores individuais</div><div class="evo-chart evo-tall" id="evcColabs" role="img" aria-label="Gráfico dos maiores colaboradores"></div></div>
    </div>
    <div class="card mb-4"><h3>Evolução por diretoria</h3><div class="hint">Valor pago por competência em cada diretoria</div><div class="evo-chart evo-tall" id="evcDir" role="img" aria-label="Gráfico de evolução por diretoria"></div></div>

    <div class="card">
      <h3>Consulta de colaborador</h3>
      <div class="tbar">
        <input id="evoQ" type="search" placeholder="Buscar por nome, chapa, seção ou diretoria…" aria-label="Buscar colaborador" autocomplete="off">
        <span class="tcount" id="evoTcount"></span>
      </div>
      <div class="scrollx" tabindex="0" role="region" aria-label="Colaboradores na folha">
        <table>
          <caption class="sr-only">Colaboradores com horas extras na folha</caption>
          <thead><tr>
            <th class="num" scope="col">#</th>
            <th scope="col">Colaborador</th>
            <th scope="col">Seção</th>
            <th scope="col">Diretoria</th>
            <th class="num" scope="col">Horas</th>
            <th class="num" scope="col">Valor</th>
          </tr></thead>
          <tbody id="evoTb"></tbody>
        </table>
      </div>
    </div>
  </section>
</main>
```

por:

```html
  </section>
</main>
```

Remover a linha do script (linha 234 atual):

```html
<script src="evolucao.js" defer></script>
```

E, como o ECharts só era usado por essa aba (confirmado: `painel.js` não referencia `echarts`),
remover também a linha do vendor (linha 233 atual):

```html
<script src="vendor/echarts.min.js" defer></script>
```

- [ ] **Step 5: Remover as duas referências a `p4`/`EVO` em `painel.js`**

Em `src/He.App/wwwroot/painel.js`, na função `go(id)` (linha 485), remover a linha:

```javascript
  if (id === 'p4' && window.EVO) window.EVO.abrir();
```

Na função `lerUrl()` (linha 533), trocar:

```javascript
  if (a === 'p2' || a === 'p3' || a === 'p4') aba = a;
```

por:

```javascript
  if (a === 'p2' || a === 'p3') aba = a;
```

- [ ] **Step 6: Acrescentar o link "Evolução Mensal" na nav das 4 páginas admin existentes**

Em `src/He.App/wwwroot/admin/index.html`, substituir:

```html
    <a data-pag="relatorio" href="relatorio.html">Relatório</a>
    <a class="right" href="../painel.html">← Voltar ao painel</a>
```

por:

```html
    <a data-pag="relatorio" href="relatorio.html">Relatório</a>
    <a data-pag="evolucao" href="evolucao.html">Evolução Mensal</a>
    <a class="right" href="../painel.html">← Voltar ao painel</a>
```

Repetir a mesma substituição (mesmo texto de origem e destino) em `src/He.App/wwwroot/admin/import.html`
e `src/He.App/wwwroot/admin/gestores.html` — nesses dois arquivos a linha do link "Relatório" é
idêntica à de `index.html` (sem `class="on"`, já que a página ativa em cada um deles é outra).

Em `src/He.App/wwwroot/admin/relatorio.html` a linha do link "Relatório" é diferente (é a própria
página, carrega `class="on" aria-current="page"`) — substituir:

```html
    <a data-pag="relatorio" class="on" aria-current="page" href="relatorio.html">Relatório</a>
    <a class="right" href="../painel.html">← Voltar ao painel</a>
```

por:

```html
    <a data-pag="relatorio" class="on" aria-current="page" href="relatorio.html">Relatório</a>
    <a data-pag="evolucao" href="evolucao.html">Evolução Mensal</a>
    <a class="right" href="../painel.html">← Voltar ao painel</a>
```

- [ ] **Step 7: Acrescentar o card "Evolução Mensal" na Visão Geral do admin**

Em `src/He.App/wwwroot/admin/index.html`, substituir:

```html
    <a class="acard" href="relatorio.html">
      <h3>Relatório de acessos <span class="tag">3</span></h3>
      <p>Confira quem acessou o painel na competência, quem ainda não acessou e quem está sem vínculo. Exporte .xlsx ou CSV.</p>
      <span class="go">Abrir relatório →</span>
    </a>
  </div>
```

por:

```html
    <a class="acard" href="relatorio.html">
      <h3>Relatório de acessos <span class="tag">3</span></h3>
      <p>Confira quem acessou o painel na competência, quem ainda não acessou e quem está sem vínculo. Exporte .xlsx ou CSV.</p>
      <span class="go">Abrir relatório →</span>
    </a>
    <a class="acard" href="evolucao.html">
      <h3>Evolução Mensal <span class="tag">4</span></h3>
      <p>Valores pagos em horas extras por competência, com detalhamento por diretoria, seção e colaborador — acesso restrito à auditoria.</p>
      <span class="go">Abrir evolução mensal →</span>
    </a>
  </div>
```

- [ ] **Step 8: Build (confere que nada em C# quebrou)**

Run: `dotnet build HePainel.sln --nologo`

Expected: build sem erros — os arquivos desta task são estáticos, o build não deveria mudar de
resultado em relação ao fim da Task 1.

- [ ] **Step 9: Verificação manual no navegador**

Run:
```powershell
$env:PATH = "$env:USERPROFILE\.dotnet;$env:PATH"
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet run --project src/He.App --urls http://localhost:5080
```

Com o servidor local rodando (login de desenvolvimento sem AD real — ver `README.md`):
1. Abrir `http://localhost:5080/login.html`, entrar com usuário `admin` (qualquer senha) → é
   auditor. Ir em `admin/index.html`: confere que o card e o link "Evolução Mensal" aparecem, abrir
   `admin/evolucao.html` e confirmar que carrega (mensagem "Nenhuma folha importada..." é esperada
   se nenhuma folha foi importada ainda). Importar uma das planilhas de exemplo em
   `admin/import.html`, seção "Folha de horas extras (Evolução Mensal)" (arquivo em
   `referencias/REL HORAS EXTRAS - GESTOR 03-2026.xlsx`, fora do controle de versão), voltar em
   `admin/evolucao.html` e confirmar que KPIs e gráficos renderizam com os valores em R$.
2. Sair, entrar com usuário `edu` (qualquer senha) → é gestor. Abrir `painel.html`: confirmar que
   **não existe mais** a aba "Evolução Mensal" na navegação. Tentar acessar diretamente
   `http://localhost:5080/admin/evolucao.html` — deve redirecionar para `sem-acesso.html`.
3. Parar o servidor (Ctrl+C no terminal).

- [ ] **Step 10: Commit**

```bash
git add src/He.App/wwwroot/admin/evolucao.html src/He.App/wwwroot/admin/evolucao.js src/He.App/wwwroot/evolucao.js src/He.App/wwwroot/painel.html src/He.App/wwwroot/painel.js src/He.App/wwwroot/admin/index.html src/He.App/wwwroot/admin/import.html src/He.App/wwwroot/admin/gestores.html src/He.App/wwwroot/admin/relatorio.html
git commit -m "feat: move a UI da Evolucao Mensal para uma pagina admin dedicada"
```
