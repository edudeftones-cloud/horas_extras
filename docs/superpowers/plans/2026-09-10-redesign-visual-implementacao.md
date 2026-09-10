# Redesign visual 2026 — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Aplicar o sistema de design da spec `2026-09-10-redesign-visual-design.md` às 7 telas do painel — tokens, tipografia fluida, fontes self-hosted, logo CHS+AGIR, acessibilidade AA+, dark mode e técnicas 2026 — sem framework e sem alterar API/negócio.

**Architecture:** HTML/CSS/JS estáticos servidos por `wwwroot`. Toda a decisão visual vive em custom properties em `painel.css` (tema claro/escuro); `admin.css` consome os mesmos tokens. JS vanilla ganha estado na URL, formatação `Intl`, semântica de abas/ordenação e a régua de competência.

**Tech Stack:** HTML5, CSS moderno (custom properties, `clamp()`, container queries, `:has()`, `<dialog>`, `color-scheme`), JS vanilla, fontes WOFF2 self-hosted (Archivo var + IBM Plex Mono), ASP.NET Core static files.

## Global Constraints

- Sem framework e sem build step; sem CDN de terceiros (remover `fonts.googleapis.com`/`gstatic`).
- Base tipográfica `html{font-size:100%}` (16px); textos em pt-BR.
- Contraste texto ≥ 4,5:1; UI não-textual ≥ 3:1 (valores da spec).
- Não alterar endpoints, payloads, beacons de auditoria nem regras de escopo.
- Preservar `:focus-visible`, estados vazios e o comportamento de paginação 25.
- `prefers-reduced-motion` desliga scroll suave/transições.
- Commit só com aprovação explícita do usuário (não incluído nos passos).

## File Structure

- `src/He.App/wwwroot/fonts/` — WOFF2 + `OFL.txt` (novo).
- `src/He.App/wwwroot/img/chs-agir.png` — logo (já copiada).
- `src/He.App/wwwroot/painel.css` — tokens, base, componentes (reescrita).
- `src/He.App/wwwroot/admin/admin.css` — admin sobre tokens + densidade (reescrita).
- `src/He.App/wwwroot/*.html` + `admin/*.html` — head, logo, skip-link, aria (edição).
- `src/He.App/wwwroot/painel.js` + `admin/admin.js` — a11y, URL, Intl, régua (edição).

---

### Task 1: Fontes self-hosted + tokens base

**Files:**
- Create: `src/He.App/wwwroot/fonts/*.woff2`, `fonts/OFL.txt`
- Modify: `src/He.App/wwwroot/painel.css` (topo: `@font-face`, `:root`, base)

**Interfaces:**
- Produces: variáveis `--font-body`, `--font-mono`, escala `--fs-*`, espaço `--sp-*`, raios `--r-*`, cor (claro/escuro), `--dur-*`, `--ease`, `--maxw`; classes `.skip`, `.hd-logo`.

- [x] **Step 1: Baixar as fontes** (jsDelivr, OFL) para `wwwroot/fonts`:

```powershell
$dir='src\He.App\wwwroot\fonts'; New-Item -ItemType Directory -Force -Path $dir | Out-Null
$map=@{
 'archivo-var.woff2'='https://cdn.jsdelivr.net/npm/@fontsource-variable/archivo/files/archivo-latin-wght-normal.woff2'
 'archivo-var-ext.woff2'='https://cdn.jsdelivr.net/npm/@fontsource-variable/archivo/files/archivo-latin-ext-wght-normal.woff2'
 'plex-mono-500.woff2'='https://cdn.jsdelivr.net/npm/@fontsource/ibm-plex-mono/files/ibm-plex-mono-latin-500-normal.woff2'
 'plex-mono-600.woff2'='https://cdn.jsdelivr.net/npm/@fontsource/ibm-plex-mono/files/ibm-plex-mono-latin-600-normal.woff2'
 'plex-mono-ext-600.woff2'='https://cdn.jsdelivr.net/npm/@fontsource/ibm-plex-mono/files/ibm-plex-mono-latin-ext-600-normal.woff2'
}
foreach($k in $map.Keys){ Invoke-WebRequest $map[$k] -OutFile (Join-Path $dir $k) }
Get-ChildItem $dir | Select-Object Name,Length
```

- [x] **Step 2: Verificar** — os 5 arquivos existem e têm > 10 KB cada.

- [x] **Step 3: Escrever `@font-face` + tokens no topo de `painel.css`** conforme §3/§4 da spec (cor claro/escuro, tipografia, espaço, raio, elevação, movimento).

- [x] **Step 4: Checar** — `Select-String` não encontra `fonts.googleapis` em `wwwroot`; contraste dos novos tokens ≥ 4,5:1 (script de luminância).

---

### Task 2: Logo CHS+AGIR em todas as telas

**Files:**
- Modify: `painel.html`, `login.html`, `sem-acesso.html`, `admin/{index,import,gestores,relatorio}.html`; `painel.css`

- [x] **Step 1:** No header (painel + admin) inserir `<span class="hd-logo"><img src="img/chs-agir.png" alt="CHS e AGIR" width="74" height="26" decoding="async" fetchpriority="high"></span>` (admin usa `../img/...`).
- [x] **Step 2:** Em login/sem-acesso, `<img class="brand-logo" ... width="125" height="44">` acima do form.
- [x] **Step 3:** CSS `.hd-logo{background:#fff;border-radius:var(--r-md);padding:var(--sp-1) var(--sp-3);display:inline-flex}` e `.brand-logo` centralizado.
- [x] **Step 4:** `<link rel="icon" href="img/chs-agir.png">` + `<meta name="theme-color">` por tema.
- [x] **Step 5: Checar** — 7 telas com a logo e `width`/`height`; `dotnet build` OK.

---

### Task 3: Acessibilidade (A11y AA)

**Files:**
- Modify: `painel.html`, `login.html`, `sem-acesso.html`, `admin/*.html`, `painel.css`, `admin/admin.css`, `painel.js`, `admin/admin.js`

- [x] **Step 1:** Skip-link `<a class="skip" href="#conteudo">Pular para o conteúdo</a>` e `id="conteudo"` no `<main>`.
- [x] **Step 2:** `role="alert"` no `#erro` (login/import); `aria-live="polite"`/`role="status"` no toast e `#busca-msg`.
- [x] **Step 3:** Abas: `aria-selected` + `aria-controls` + `role="tabpanel"`/`aria-labelledby` (ou `<a aria-current>`), atualizados em `go()`.
- [x] **Step 4:** `th` ordenável vira `<button>` dentro do `th`, com `aria-sort` em `painel.js`.
- [x] **Step 5:** `<caption class="sr-only">` e `scope="col"` nas tabelas; `.sr-only` no CSS.
- [x] **Step 6:** `.btn.mini`/`.btn.ghost` com alvo ≥ 44px; `touch-action:manipulation`.
- [x] **Step 7: Checar** — grep de `aria-selected`/`aria-sort`/`role="alert"`/`skip`; build OK.

---

### Task 4: JS — estado na URL, Intl, régua de competência, reduced-motion

**Files:**
- Modify: `painel.js`, `admin/admin.js`

- [x] **Step 1:** Helper `prefersReduced = matchMedia('(prefers-reduced-motion: reduce)').matches`; usar em `scrollTo`.
- [x] **Step 2:** Substituir montagem manual de datas/números por `Intl.DateTimeFormat('pt-BR')`/`Intl.NumberFormat('pt-BR')` (KPIs, tabela, detalhe).
- [x] **Step 3:** Sincronizar `F`/`pg`/aba com a query string (`URLSearchParams` + `history.replaceState`) e ler no `init()`.
- [x] **Step 4:** Implementar a **Régua de Competência** (faixa de dias) substituindo `#trend`; cada célula com `title`/`aria-label` e clique filtrando o dia; container com scroll horizontal.
- [x] **Step 5:** `admin.js`: competência selecionada na URL.
- [x] **Step 6: Checar** — build; smoke Docker (import/escopo) sem regressão.

---

### Task 5: Admin — direção C + `<dialog>`

**Files:**
- Modify: `admin/admin.css`, `admin/gestores.html`, `admin/admin.js`

- [x] **Step 1:** Densidade/zebra/status sobre tokens; `tabular-nums` nas colunas numéricas.
- [x] **Step 2:** Drawer de vínculo em `<dialog>` (foco/`inert` nativos), com `::backdrop`.
- [x] **Step 3:** `overscroll-behavior:contain` no dialog.
- [x] **Step 4: Checar** — abrir/fechar, buscar, vincular/desvincular no smoke Docker.

---

### Task 6: Verificação final

- [x] **Step 1:** `dotnet build HePainel.sln` e `dotnet test HePainel.sln` (71/71).
- [x] **Step 2:** Rebuild da imagem Docker e smoke (login/import/escopo/backup).
- [x] **Step 3:** Re-rodar a auditoria: zero P0/P1 (contraste AA, `aria-live`, CDN de fontes).
- [x] **Step 4:** Atualizar `nota-validacao-docker-local.md` com o resultado.
