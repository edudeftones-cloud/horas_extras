# Spec — Redesign visual do Painel de Horas Extras (2026)

- **Data:** 2026-09-10
- **Status:** proposta para aprovação
- **Base:** `docs/superpowers/plans/2026-09-10-auditoria-visual.md`
- **Diretriz:** refinar a identidade atual (teal/âmbar institucional), todas as telas, sem framework.
- **Fora de escopo:** mudanças de API/back-end, regras de negócio e os beacons de auditoria.

## 1. Princípios

1. **Institucional e sóbrio.** É ferramenta de gestão de RH e auditoria, não landing page. A cor é sinal, não decoração.
2. **Sistema antes de tela.** Tokens e escalas únicos governam todas as telas; zero valor mágico.
3. **Acessível por padrão (AA+).** Contraste ≥ 4,5:1 em texto, foco visível, alvos ≥ 44 px, `prefers-reduced-motion` respeitado.
4. **Progressive enhancement, vanilla.** Funciona sem JS moderno; melhor com ele. Sem build step, sem dependência de CDN.
5. **Offline-first.** Fontes e logo servidos pelo próprio app (`wwwroot`).
6. **Uma assinatura.** Um único elemento memorável; o resto disciplinado.

## 2. Direções de design

### Direção A — "Régua de Competência" ⭐ recomendada
O painel é sobre uma **competência** (janela de apuração, ex.: 20/08–19/09). A assinatura é uma **régua de dias**: uma faixa horizontal com uma célula por dia do período, colorida por intensidade de horas extras, fim de semana em tom distinto. Ela substitui o gráfico de barras genérico (`painel.js:166-173`), funciona como cabeçalho do período e é clicável para filtrar o dia — amarrando o "herói" ao conteúdo real.
- **Prós:** específica do domínio, forte e memorável, reaproveita dados já existentes (`DATA.rows`), substitui um componente fraco.
- **Contras:** exige um componente novo e cuidado em telas estreitas (scroll horizontal da régua).
- **Encaixe:** gestor (painel) e, em versão compacta, admin.

### Direção B — "Cadeia de Comando"
Assinatura estrutural: um **trilho de hierarquia** persistente `Diretoria › Gerência › Supervisão` que mostra onde o recorte está e serve de navegação de drill-down, substituindo o breadcrumb textual (`painel.js:186-188`) e amarrando as páginas 1 e 2.
- **Prós:** reforça o modelo mental de liderança; ótimo para o fluxo de drill-down existente.
- **Contras:** menos "momento" visual; risco de competir com os rankings.

### Direção C — "Mesa de Auditoria"
Estética densa e forense (mono-heavy, tabelas compactas, zebra, estados de status fortes) para as telas `admin/*`.
- **Prós:** adequada ao público auditor; melhora leitura de 45+ linhas.
- **Contras:** não deve vazar para o painel do gestor.

**Recomendação:** adotar **A** como linguagem principal do painel do gestor, **B** como o componente de navegação/recorte (substitui o crumb) e **C** aplicada seletivamente às tabelas do admin. A régua (A) é a única assinatura "ousada"; o resto fica quieto.

## 3. Tokens

### 3.1 Cor (fonte da verdade: hex; `oklch()` para navegadores modernos)

**Tema claro**

| Token | Hex | OKLCH | Uso |
|---|---|---|---|
| `--bg` | `#EEF3F4` | `oklch(.961 .006 211)` | fundo |
| `--surface` | `#FFFFFF` | `oklch(1 0 0)` | cartões/tabelas |
| `--surface-2` | `#F4F8F9` | — | hover/zebra |
| `--ink` | `#13313A` | `oklch(.295 .039 220)` | texto principal |
| `--ink-2` | `#48646C` | `oklch(.484 .035 217)` | texto secundário |
| `--ink-3` | **`#5A7178`** | `oklch(.51 .028 218)` | rótulos pequenos — **corrigido p/ 4,61:1** |
| `--teal` | `#0E5E6F` | `oklch(.446 .075 217)` | ação primária |
| `--teal-deep` | `#0A3B46` | `oklch(.327 .053 217)` | header/títulos |
| `--bar` | **`#0F6A7A`** | `oklch(.48 .075 213)` | barras — **4,95:1 sobre bar-soft** |
| `--bar-soft` | `#D7E8EB` | `oklch(.919 .019 209)` | trilho das barras |
| `--amber` | `#E8772E` | `oklch(.688 .162 49)` | acento **gráfico** (nunca texto) |
| `--amber-ink` | **`#A8470F`** | `oklch(.52 .14 48)` | texto/pill âmbar — **5,88:1 no branco** |
| `--amber-soft` | `#FBEADD` | `oklch(.947 .025 60)` | fundo de pill |
| `--good` | **`#17794B`** | `oklch(.52 .11 157)` | positivo — **5,42:1** |
| `--line` | `#DCE6E8` | `oklch(.918 .011 211)` | bordas |

Regra: `--amber` e `--bar` são **preenchimentos**; qualquer texto sobre eles usa `--amber-ink`/`--teal-deep`. Pills de status: fundo suave + tinta escura (par com ≥ 4,5:1).

**Tema escuro** (`@media (prefers-color-scheme: dark)` e `[data-theme="dark"]`)

| Token | Hex | Uso |
|---|---|---|
| `--bg` | `#0C2026` | fundo |
| `--surface` | `#123037` | cartões |
| `--surface-2` | `#173B43` | hover/zebra |
| `--ink` | `#E6EFF1` | texto (11,96:1 no surface) |
| `--ink-2` | `#C3D6DA` | secundário |
| `--ink-3` | `#8AA6AD` | rótulos (5,41:1) |
| `--teal` | `#3DBFA0` | ação |
| `--amber-ink` | `#E8974A` | acento textual |
| `--info` | `#5FB0C4` | dados/links |

### 3.2 Tipografia

- Base `html{font-size:100%}` (16px) — substitui os 15px atuais.
- Faces: **Archivo** (títulos e corpo) e **IBM Plex Mono** (dados/números).

| Papel | Token | Valor |
|---|---|---|
| Display / h1 | `--fs-display` | `clamp(1.35rem, 1.1rem + 1vw, 1.75rem)` |
| Título seção | `--fs-h2` | `clamp(1.05rem, .95rem + .5vw, 1.25rem)` |
| Subtítulo | `--fs-h3` | `1rem` |
| Corpo | `--fs-body` | `.9rem` |
| Secundário | `--fs-sm` | `.8rem` |
| Rótulo | `--fs-label` | `.72rem` + `letter-spacing:.08em` + `uppercase` |
| Dado | `--fs-data` | `.82rem` (mono) |

- Números: `font-variant-numeric: tabular-nums` em colunas, KPIs e a régua.
- Títulos: `text-wrap: balance`; corpo: `text-wrap: pretty`.
- `line-height`: 1.2 títulos, 1.5 corpo.

### 3.3 Espaçamento (base 4/8)

`--sp-1:4 --sp-2:8 --sp-3:12 --sp-4:16 --sp-5:20 --sp-6:24 --sp-8:32 --sp-10:40 --sp-12:48 --sp-16:64` (px). Substitui os 8 gaps/36 paddings atuais.

### 3.4 Raios, elevação, movimento, layout

- Raios: `--r-sm:6 --r-md:10 --r-lg:14 --r-pill:999`.
- Elevação: `--e1` (borda + sombra mínima, cartões), `--e2` (hover/seleção), `--e3` (dialog/toast).
- Movimento: `--dur-fast:120ms --dur:200ms --dur-slow:320ms`; `--ease:cubic-bezier(.2,.7,.2,1)`. Animar só `transform`/`opacity`.
- Layout: container `--maxw:1280px`, gutters `--sp-6`. Breakpoints `560 / 768 / 1024 / 1280`. Cards usam **container queries** (`container-type:inline-size`) para reagir ao próprio tamanho, não só ao viewport.
- Safe areas: `env(safe-area-inset-*)` no header e no toast.

## 4. Fontes self-host

- Arquivos em `src/He.App/wwwroot/fonts/`:
  - `archivo-var.woff2` (variable, eixo `wght 400–800`, subset `latin`+`latin-ext`).
  - `ibm-plex-mono-500.woff2`, `ibm-plex-mono-600.woff2` (subset `latin`+`latin-ext`).
- Ambas **OFL** — redistribuição permitida (incluir `fonts/OFL.txt`).
- `@font-face` com `font-display:swap` e fallback:
  - `--font-body: 'Archivo','Segoe UI',system-ui,sans-serif`
  - `--font-mono: 'IBM Plex Mono',ui-monospace,'Cascadia Mono',monospace`
- `<link rel="preload" as="font" type="font/woff2" crossorigin>` para a Archivo var e a Plex 600 (acima da dobra).
- Remover `fonts.googleapis.com`/`fonts.gstatic.com` (preconnect e `<link>`) de todas as 7 telas.

## 5. Logo CHS + AGIR

- **Asset:** `src/He.App/wwwroot/img/chs-agir.png` (566×200, fundo transparente, tinta azul, ~43,7 KB). `referencias/` fica no `.gitignore`.
- **Lockup completo** (CHS + AGIR), `alt="CHS e AGIR"`.
- **Chip branco:** no header escuro (painel + 4 admin), a logo vai dentro de `.hd-logo{background:#fff;border-radius:var(--r-md);padding:var(--sp-1) var(--sp-3)}`. Nos fundos claros (login/sem-acesso) a logo vai direta, centralizada.
- **Medidas:** header `height:26px` (`width:74`); login `height:44px` (`width:125`). Sempre `width`/`height` explícitos (anti-CLS), `decoding="async"`, `fetchpriority="high"` (acima da dobra).
- **Caminhos:** `img/chs-agir.png` (raiz) e `../img/chs-agir.png` (admin).
- **Favicon (opcional):** recorte quadrado do símbolo → `img/favicon.svg`/`.png` + `<link rel="icon">` e `<meta name="theme-color">`.

## 6. Layout e medidas por tela

- **Header:** altura ~`--sp-16` (64px); logo no chip à esquerda; título com `--fs-display`; identidade/logout à direita; nav logo abaixo. No mobile, logo 22px e nav com scroll horizontal (`overscroll-behavior:contain`).
- **Painel:** filtros em `grid` responsivo (4→2→1), KPIs (4→2→1), grid de rankings 2→1. **Régua de Competência** no topo do conteúdo, largura total, com scroll horizontal quando o período não couber.
- **Tabela de colaboradores:** paginação 25 (mantida), cabeçalhos ordenáveis como `<button>` com `aria-sort`, primeira coluna "sticky" no mobile.
- **Login / sem-acesso:** card central `max-width:400px`, logo no topo, foco inicial no usuário (desktop), erro com `role="alert"`.
- **Admin:** direção C nas tabelas (densidade + zebra + status), toolbar com competência/export, drawer de vínculo em `<dialog>`.

## 7. Técnicas 2026 (vanilla, progressive)

- **Container queries** nos cartões (substituem os poucos media queries por componente).
- **`:has()`** para estados de grupo (ex.: `.filters:has(select:not([value=""]))`).
- **`<dialog>`/popover nativo** no drawer de vínculo e no toast (foco e `inert` de graça).
- **View Transitions API** nas trocas de aba/página (com fallback sem animação).
- **`color-scheme: light dark`** + `<meta name="theme-color">` por tema.
- **`Intl.DateTimeFormat`/`NumberFormat`** e `tabular-nums` nos dados.
- **Estado na URL** (`?aba=&dir=&ger=&sup=&col=&pg=`) com `history.replaceState` para deep-link.

## 8. Estados

- **Vazio:** convite à ação (já existe base em `.empty`/`cards-empty`) — padronizar tom e ícone.
- **Erro:** mensagem com próximo passo, inline junto ao campo quando aplicável, `role="alert"`.
- **Carregando:** skeleton para tabelas/KPIs e rótulos com `…` ("Carregando…").
- **Sem acesso / sem vínculo:** mantidos, com a logo e `contatoRh`.

## 9. Acessibilidade — critérios de aceite

1. Todo par texto/fundo ≥ 4,5:1; UI não-textual ≥ 3:1 (validar com os tokens finais).
2. Abas com `aria-selected`/`aria-controls` + `tabpanel`, ou convertidas em `<a>` + `aria-current`.
3. `th` ordenável é `<button>` com `aria-sort`; tabelas com `<caption>` (pode ser visualmente oculto) e `scope`.
4. `role="alert"`/`aria-live` em erros; `role="status"` no toast.
5. Skip-link "Pular para o conteúdo" em todas as telas.
6. Alvos de toque ≥ 44×44 px (`.btn.mini` corrigido).
7. `:focus-visible` em todo controle; foco não coberto por header/dialog.
8. `prefers-reduced-motion`: sem scroll suave/View Transitions/animações.
9. Régua e gráfico com alternativa textual/tabela (aria).
10. `lang="pt-BR"`, `color-scheme`, `theme-color`.

## 10. Fora de escopo

- Rebranding (paleta/logo permanecem; apenas sistematização).
- Novas features/funcionalidades ou mudança de dados.
- Back-end, auth, auditoria e deploy.

## 11. Critérios de aceite da entrega

- Tokens (cor/tipo/espaço/raio/elevação) definidos e aplicados; zero valor mágico.
- Escalas explícitas; base 16px; tipografia fluida.
- Fontes e logo servidos localmente; nenhuma referência a CDN de terceiros.
- Contraste AA comprovado por medição; 10 itens de a11y do §9 atendidos.
- Tema claro e escuro funcionando; reduced-motion respeitado.
- Auditoria (`2026-09-10-auditoria-visual.md`) re-rodada com os itens P0/P1 zerados.

## 12. Próximos passos

1. Aprovar esta spec (direção A + B + C, tokens e medidas).
2. Gerar o plano de implementação por arquivo (skill `writing-plans`).
3. Implementar e re-rodar a auditoria para comprovar conformidade.
