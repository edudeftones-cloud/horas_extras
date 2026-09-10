# Auditoria visual — Painel de Horas Extras (pré-redesign)

- **Data:** 2026-09-10
- **Escopo:** todas as telas — `painel.html`, `login.html`, `sem-acesso.html` e `admin/{index,import,gestores,relatorio}.html`, com `painel.css`, `admin.css`, `painel.js`, `admin.js`.
- **Método:** leitura do código; contraste WCAG calculado por fórmula de luminância relativa; inventário de medidas por extração de tokens CSS; checagem contra as [Vercel Web Interface Guidelines](https://raw.githubusercontent.com/vercel-labs/web-interface-guidelines/main/command.md) (WIG).
- **Objetivo:** basear a spec de redesign (`2026-09-10-redesign-visual-design.md`) e virar checklist de implementação.
- **Legenda de severidade:** `CRÍTICO` (bloqueia uso/segurança), `ALTO` (falha WCAG A/AA ou risco operacional), `MÉDIO` (best practice), `BAIXO` (polimento/manutenção).

## Sumário executivo

| Área | Achados | Destaque |
|---|---|---|
| Fontes | 7 arquivos | Dependência de Google Fonts CDN (offline quebra) |
| Contraste | 6 pares | `--ink-3` sobre `--bg` = 2,81:1 (falha AA) |
| Medidas | 4 grupos | 26 tamanhos de fonte, 8 gaps, 8 raios, 36 paddings — sem escala |
| Acessibilidade | 10+ | Abas/`aria-live`/`aria-sort`/skip-link/`color-scheme` ausentes |
| Semântica/estado | 4 | Estado de abas/filtros não vai para a URL; datas fora de `Intl` |
| Manutenção | 2 | 20 `style=` inline (HTML) + 11 montados em JS |

Nenhum achado `CRÍTICO`. Há **3 falhas de contraste AA**, **2 de estados assíncronos sem `aria-live`** e uma **dependência externa** que precisa sair antes do go-live.

---

## 1. Fontes — dependência de CDN (ALTO)

Todas as telas carregam Archivo + IBM Plex Mono do Google:

- `src/He.App/wwwroot/painel.html:7-8`
- `src/He.App/wwwroot/login.html:7-8`
- `src/He.App/wwwroot/sem-acesso.html:7-8`
- `src/He.App/wwwroot/admin/index.html:7-8`
- `src/He.App/wwwroot/admin/import.html:7-8`
- `src/He.App/wwwroot/admin/gestores.html:7-8`
- `src/He.App/wwwroot/admin/relatorio.html:7-8`

**Risco:** em rede interna/EasyPanel sem saída para `fonts.googleapis.com`, a fonte cai para `system-ui` (`painel.css:9`) e a identidade visual muda. Também envia requisição a terceiros (LGPD) e adiciona latência.
**Correção:** self-host de variable fonts em `wwwroot/fonts` com `@font-face` + `font-display:swap` + `preload` (detalhado na spec).

## 2. Contraste (WCAG 1.4.3 / 1.4.11)

Pares calculados (AA texto normal ≥ 4,5:1; AA texto grande/UI ≥ 3:1):

| Par | Ratio | Veredito |
|---|---|---|
| `--ink-3 #7E959C` sobre `--bg #EEF3F4` | **2,81:1** | ❌ FALHA AA |
| `--amber #E8772E` sobre branco | **2,95:1** | ❌ FALHA AA (não-texto) |
| `--ink-3 #7E959C` sobre painel branco | 3,15:1 | ⚠️ só AA-large |
| `--good #1E8E5A` sobre branco | 4,14:1 | ⚠️ só AA-large |
| `--bar #117687` sobre `--bar-soft #D7E8EB` | 4,19:1 | ⚠️ só AA-large |
| `#B05214` sobre `--amber-soft #FBEADD` (pill) | 4,41:1 | ⚠️ só AA-large |
| `--ink #13313A` sobre `--bg` | 12,28:1 | ✅ |
| `--ink-2 #48646C` sobre `--bg` | 5,66:1 | ✅ |
| `--teal #0E5E6F` sobre painel | 7,37:1 | ✅ |
| Branco sobre `--teal-deep #0A3B46` | 12,16:1 | ✅ |
| Eyebrow `#9CC8D1` sobre `#0A3B46` | 6,71:1 | ✅ |
| Nav `#A8CDD5` sobre `#0D4F5E` | 5,38:1 | ✅ |
| `#116B45` sobre `#E2F2E9` (status ok) | 5,64:1 | ✅ |

**Onde dói:** `--ink-3` é usado em rótulos pequenos de KPI (`painel.css:42`), cabeçalhos de tabela (`painel.css:79`), `.hint`, `.sub`, `.off` — texto miúdo sobre fundo claro, o pior caso para legibilidade. A faixa âmbar de "fim de semana" (`painel.css:67`) e a barra `--bar` sobre `--bar-soft` também não atingem AA.

## 3. Inventário de medidas (sem escala)

| Dimensão | Distintos | Amostra |
|---|---|---|
| `font-size` | **26** | `1.85rem`, `1.6rem`, `.98rem`, `.66rem`, `.62rem`… |
| `gap` | 8 | 4,5,6,8,10,12,14,16 px |
| `border-radius` | 8 | 3,4,5,6,8,9,10,999 px |
| `padding` | **36 combinações** | `26px 28px`, `5px 11px`, `16px 18px 14px`… |
| Breakpoints | 2 | `980px`, `560px` (`painel.css:92-93`) |
| Base | 15px | `html{font-size:15px}` (`painel.css:8`) |
| Largura | 1280px | 4 ocorrências |
| `line-height` | 2 | `1.45`, `1.5` (resto não declarado) |

Não há escala tipográfica, de espaçamento nem de raios. Cada componente inventa um valor. A spec define as escalas alvo.

## 4. Acessibilidade

### 4.1 Abas sem semântica completa — MÉDIO
`painel.html:24-28`: `role="tablist"` + `role="tab"` sem `aria-selected`, sem `aria-controls` e sem os `role="tabpanel"` correspondentes (`painel.html:67,81,90`). Leitor de tela não anuncia a aba ativa. Trocar para navegação com `<a>`/`aria-current` ou completar o padrão ARIA Tabs.

### 4.2 Ordenação de tabela inacessível — MÉDIO
`painel.html:100-106`: `th[data-k]` clicável (`painel.js:241-245`) sem `aria-sort` e sem ser `<button>`. Sem teclado/foco e sem anúncio da ordenação. Tabelas de `painel.html:53-58,99-107`, `gestores.html:49-57` e `relatorio.html:62-75` também não têm `<caption>` nem `scope`.

### 4.3 Estados assíncronos sem `aria-live` — ALTO (WCAG 4.1.3)
- `login.html:33` — `#erro` sem `role="alert"`/`aria-live`.
- `admin.js:46-53` — `toast()` sem `role="status"`/`aria-live`.
- `admin/import.html:32` — `#erro` sem anúncio.
- `admin/gestores.html:75` — `#busca-msg` sem anúncio.
Erros e confirmações passam silenciosos para tecnologia assistiva.

### 4.4 Alvos de toque — MÉDIO
`admin.css:18` `.btn.mini{padding:5px 11px;font-size:.74rem}` e `.btn.ghost` (`admin.css:16`) ficam abaixo de 44×44 px (best practice; WCAG 2.2 SC 2.5.8 exige ≥24 px). Botões de Vincular/Desvincular (`gestores.html:106-107`) e `Fechar ✕` (`gestores.html:69`) são os mais críticos.

### 4.5 Navegação/estrutura
- **Skip-link ausente** em todas as telas (WCAG 2.4.1). Não há link "pular para o conteúdo".
- **`color-scheme`/`<meta name="theme-color">` ausentes** em todas (WIG Dark Mode).
- **Sem dark mode** (`prefers-color-scheme`).

### 4.6 Movimento — MÉDIO
`painel.js:253,264` usam `scrollTo({behavior:'smooth'})` incondicionalmente; `painel.css:94` só respeita `prefers-reduced-motion` na barra. Rolagem suave e View Transitions (a introduzir) devem ter variante reduzida.

### 4.7 Gráfico de tendência sem alternativa — MÉDIO
`painel.js:166-173` monta barras com `<div title="…">`, sem rótulo acessível nem tabela equivalente. O dado só existe visualmente.

## 5. Semântica, estado e i18n (WIG)

- **Estado não reflete na URL** (WIG "Navigation & State"): aba ativa, filtros e página da tabela vivem só em memória (`painel.js:88,192,260-271`); competência selecionada no admin idem (`gestores.html`, `relatorio.html`). Não dá para linkar um recorte.
- **Formatação manual de data/número** em vez de `Intl.*`: `painel.js:56,84-86,214,226` e `admin.js:61-78`. `toLocaleString('pt-BR')` já é usado em parte, mas datas montadas por `split('-')`.
- **`font-variant-numeric: tabular-nums`** ausente nas colunas numéricas (`.mono` usa IBM Plex Mono, mas os números em tabela/KPI não fixam largura).
- **`text-wrap: balance`/`pretty`** ausente nos títulos.
- **Formulário de login:** erro não fica junto do campo e o primeiro erro não recebe foco no submit (WIG Forms).
- **`#q` de busca** (`painel.html:93`) sem `autocomplete="off"` (os do admin já têm).

## 6. Manutenção

- **`style=` inline:** `painel.html` (9), `gestores.html` (3), `import.html` (2), `relatorio.html` (2), `login.html` (2), `index.html` (1) — mais `painel.js` (8) e `admin.js` (3) montando `style="…"` em strings. Dificulta tema/dark mode e consistência.
- Tokens duplicados por herança: `admin.css` depende de variáveis de `painel.css` (ok), mas há valores mágicos repetidos fora do `:root`.

## 7. Pontos fortes (preservar)

- Tokens centralizados em `:root` (`painel.css:1-6`) — base pronta para tema.
- `:focus-visible` presente na maioria dos controles (`painel.css:23,31,54,76`; `admin.css:11,29,93`).
- HTML semântico (`header`/`main`/`nav`/`footer`/`table`), `lang="pt-BR"`.
- Boas práticas de texto já adotadas: `…` em estados ("Entrando…", `login.html:57`) e aspas curvas (`gestores.html:177`).
- Estados vazios tratados (`.empty`, `.cards-empty`, `vazio` no admin).

---

## Priorização sugerida (entra no plano de implementação)

1. **P0 — Contraste AA:** corrigir `--ink-3`, `--amber`, `--bar`/`--bar-soft` e pills para ≥4,5:1.
2. **P0 — `aria-live`** em erro/toast e **self-host de fontes**.
3. **P1 — Semântica de abas, `aria-sort`, skip-link, `color-scheme`/`theme-color`, alvos ≥44 px.**
4. **P1 — Escalas de tipografia/espaçamento/raio** e remoção de valores mágicos.
5. **P2 — Estado na URL, `Intl.*`, `tabular-nums`, `text-wrap`, remoção de `style=` inline.**
6. **P2 — Dark mode, reduced-motion global, alternativa acessível ao gráfico.**

---

## 8. Atualização pós-redesign (2026-09-10)

Implementação executada conforme `2026-09-10-redesign-visual-design.md`. Status dos achados:

| Achado | Status |
|---|---|
| Fontes via CDN | ✅ Resolvido — WOFF2 self-hosted em `wwwroot/fonts`, preload; zero `googleapis`/`gstatic`. |
| `--ink-3` sobre `--bg` (2,81:1) | ✅ `#5A7178` = 4,61:1 |
| `--amber` sobre branco (2,95:1) | ✅ `--amber-ink #A8470F` = 5,88:1 (texto); `--amber` só como preenchimento |
| `--bar`/`--bar-soft` (4,19:1) | ✅ `#0F6A7A` = 4,95:1 |
| `--good` (4,14:1) | ✅ `#17794B` = 5,42:1 |
| Tema escuro (pares) | ✅ todos ≥ 5,4:1 |
| Abas sem `aria-selected`/`tabpanel` | ✅ implementado |
| `th` ordenável sem `aria-sort` | ✅ `<button>` + `aria-sort` |
| `aria-live` em erro/toast | ✅ `role="alert"`/`role="status"` |
| Skip-link | ✅ em todas as telas |
| Alvos de toque < 44 px | ✅ `.btn`/`.btn.mini` com `min-height:44px` |
| `prefers-reduced-motion` | ✅ global + scroll condicional |
| `color-scheme`/`theme-color` | ✅ |
| Escala tipográfica/medidas | ✅ tokens (`--fs-*`, `--sp-*`, `--r-*`); base 16px |
| `style=` inline | ✅ 0 em HTML (era 20) |
| Estado na URL | ✅ painel (aba/filtros/página) e admin (competência) |
| `Intl.*`/`tabular-nums` | ✅ |
| Alternativa acessível ao gráfico | ✅ régua com `aria-label` + resumo |

**Pendente (P2):** favicon quadrado dedicado (hoje usa o lockup 566×200) e `text-wrap` já aplicado.

