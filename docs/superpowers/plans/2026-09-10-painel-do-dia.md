# Painel do Dia — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans. Steps use checkbox (`- [ ]`).

**Goal:** Drill-down da Régua de Competência: clicar num dia abre um `<dialog>` dashboard com KPIs, quebras e tabela de quem fez HE naquele dia.

**Architecture:** 100% front-end vanilla. `<dialog>` em `painel.html`, estilos `.dia-*` em `painel.css`, lógica em `painel.js` reaproveitando `filteredRows()`, `groupSum()`, `bars()`, `beacon()`, `syncUrl()`.

**Tech Stack:** HTML5 `<dialog>`, CSS tokens, JS vanilla.

## Global Constraints

- Sem mudança de API/back-end; sem dependência nova.
- Respeitar filtros ativos (`filteredRows()`).
- Acessibilidade AA: `<dialog>` nativo, `aria-labelledby`, `<caption>`/`scope`, `aria-live`.
- pt-BR; tokens existentes (`--sp-*`, `--r-*`, `--surface`, `--ink-*`).

---

### Task 1: Markup do dialog

**Files:** Modify `src/He.App/wwwroot/painel.html`

- [x] **Step 1:** Adicionar `<dialog id="diaDlg" class="dia-dlg" aria-labelledby="diaTitulo">` após `<footer>`, com: cabeçalho (`#diaDow`, `#diaTitulo`, `#diaPrev`, `#diaNext`, `#diaFechar`), 4 KPIs (`#dk1..dk4`), `#diaCmp` (`aria-live="polite"`), `#diaSup`/`#diaGer`, tabela com `<caption class="sr-only">` e `<tbody id="diaTb">`.
- [x] **Step 2:** Tornar o KPI crítico acionável: `<div class="kpi alert" id="k4card" role="button" tabindex="0" aria-label="Abrir o dia mais crítico">`.
- [x] **Step 3:** Verificar: `curl /painel.html` contém `id="diaDlg"` e `id="k4card"`.

### Task 2: Estilos `.dia-*`

**Files:** Modify `src/He.App/wwwroot/painel.css`

- [x] **Step 1:** Adicionar `.dia-dlg` (borda/raio/elevação, `width:min(1040px, calc(100% - 2*var(--sp-5)))`, `max-height:88vh`, `overscroll-behavior:contain`), `.dia-dlg::backdrop`, `.dia-head`, `.dia-eyebrow`, `.dia-nav`, `.dia-arrow` (44×44), `.dia-close`, `.dia-cmp`, `.dia-kpis`.
- [x] **Step 2:** Responsivo: `@media(max-width:980px){.dia-kpis{grid-template-columns:1fr 1fr}}` e `@media(max-width:560px){.dia-dlg{width:100%;max-height:100vh;border-radius:0}.dia-kpis{grid-template-columns:1fr}}`.
- [x] **Step 3:** Verificar: `curl /painel.css` contém `.dia-dlg`.

### Task 3: Lógica do Painel do Dia

**Files:** Modify `src/He.App/wwwroot/painel.js`

**Interfaces (produz):** `diasDoPeriodo()`, `abrirDia(key)`, `renderDia()`, `moverDia(passo)`, `fecharDia()`, estado `diaAtual`.

- [x] **Step 1:** `diasDoPeriodo()` — gera `[{key:'dd/MM', date:Date}]` do período (extraído de `buildRegua`).
- [x] **Step 2:** `abrirDia(key)` — valida, `renderDia()`, `showModal()`, `beacon('view',{recorte:'dia='+key})`, `syncUrl()`.
- [x] **Step 3:** `renderDia()` — calcula `diaRows`, total, nº colabs, média, `% do período`, delta vs `mediaDiaAtivo`; preenche `#diaTitulo/#diaDow/#dk1..4/#diaCmp`; `bars()` em `#diaSup`/`#diaGer`; tabela `#diaTb`; desabilita `#diaPrev/#diaNext` nos limites.
- [x] **Step 4:** `moverDia(passo)` e `fecharDia()`; listeners: `#diaPrev`, `#diaNext`, `#diaFechar`, `close` do dialog (limpa `diaAtual`, `syncUrl()`), `#diaTb` (linha → `F.c`, fecha, `render()`, `go('p3')`).
- [x] **Step 5:** `buildRegua` → clique chama `abrirDia(key)`; `aria-pressed` por `key === diaAtual`; remover `selecionarDia`/`diaSel`.
- [x] **Step 6:** `syncUrl` inclui `dia`; `lerUrl` lê `dia`; `init` chama `abrirDia(diaAtual)` após `render()`.
- [x] **Step 7:** `#k4card` (click/Enter) abre `diaCritico` (guardado em `render()`).
- [x] **Step 8:** `node --check painel.js`.

### Task 4: Verificação

- [x] **Step 1:** `dotnet build` + `dotnet test` (71/71).
- [x] **Step 2:** Docker `up --build`; `curl` confirma `#diaDlg`/`.dia-dlg` servidos.
- [x] **Step 3:** Smoke manual: abrir dia, prev/next, filtros refletidos, URL `?dia=`, beacon, vazios.
- [x] **Step 4:** Atualizar `nota-validacao-docker-local.md`.
