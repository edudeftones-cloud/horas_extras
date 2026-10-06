# Painel de Divergências de Jornadas + Upload Unificado

Data: 2026-10-06

## Contexto

O painel de horas extras (He.App) opera hoje com 3 planilhas independentes:

1. **EXTRAS_COM_GESTORES.xlsx** — horas extras diárias (abas `EXTRAS` + `GESTORES POR SEÇÃO`). Alimenta o painel principal (Visão Geral, Dir/Ger, Colaboradores).
2. **REL HORAS EXTRAS - GESTOR MM-AAAA.xlsx** — extrato de folha mensal (eventos HE60/HE100/DSR/DIF em R$). Alimenta a aba Evolução Mensal.
3. **RELATÓRIO DIVERGÊNCIAS DE JORNADAS.xlsx** — divergências de jornada (extras >2h, intrajornada, interjornada, 7+ dias sem folga, batidas incluídas). **Nova — ainda não integrada.**

As 3 são geradas por sistemas automáticos (formato fixo, não controlamos). Cobrem o mesmo período de competência.

### Dados cruzados (verificação real)

- EXTRAS_COM_GESTORES contém **todas** as HE (3.327 registros no período de referência), inclusive <2h.
- DIVERGÊNCIAS/EXTRAS contém apenas HE **acima de 2h** (1.376 registros). É um subconjunto temático.
- As planilhas **não são substituíveis**: a de Extras tem lançamentos de minutos; a de Divergências tem tipos adicionais (intrajornada, interjornada, 7 dias, batidas) que a de Extras não tem.

## Decisões de design

| Decisão | Escolha |
|---------|---------|
| Upload | Auto-detecção por cabeçalho (1-3 arquivos num fluxo) |
| Frontend | Nova aba no painel existente (tab p5: "Divergências") |
| Modelo de dados | Colunas diretas (uma coluna por tipo de divergência) |
| Permissões | Mesmo modelo: auditor vê tudo, gestor vê só sua área |
| Folha | Incluída na unificação do upload |

## 1. Modelo de dados

### 1.1 Novas entidades

```
DivergenciaCompetencia
├── Id (int, PK)
├── Nome (string)           — ex.: "Setembro/2026"
├── PeriodoInicio (DateOnly)
├── PeriodoFim (DateOnly)
├── ImportadaEm (DateTime)
├── UsuarioImportacao (string)
└── CompetenciaId (int, FK → Competencia) — vínculo obrigatório com o período de extras

DivergenciaLancamento
├── Id (int, PK)
├── DivergenciaCompetenciaId (int, FK)
├── Chapa (string)
├── Nome (string)
├── Secao (string)
├── NormSecao (string)
├── Funcao (string)
├── Horario (string)         — "19:00|23:00|01:00|07:00"
├── Turno (string)           — "DIURNO" | "NOTURNO"
├── Intervalo (string)       — "02:00" | "SEM INTERVALO"
├── Supervisao (string)
├── NormSupervisao (string)
├── Gerencia (string)
├── NormGerencia (string)
├── DiaSemana (string)       — "Segunda-Feira", "Sábado" etc.
├── Data (DateOnly)
├── Batida1 (string?)
├── Batida2 (string?)
├── Batida3 (string?)
├── Batida4 (string?)
├── HTrab (string?)          — horas trabalhadas no dia
├── ExtraAcima2h (string?)   — HH:MM do extra quando >2h
├── Intrajornada (string?)   — HH:MM do intervalo irregular
├── Interjornada (string?)   — texto descritivo
├── Dias7SemFolga (string?)  — texto descritivo
└── BatidasIncluidas (int?)  — qtd de batidas incluídas
```

### 1.2 Schema SQLite (SchemaFolha.cs → SchemaDb.cs ou similar)

Tabelas `DivergenciaCompetencias` e `DivergenciaLancamentos` com as colunas acima. Índices em `DivergenciaCompetenciaId` e `NormSecao`.

### 1.3 DTOs de importação

Seguindo o padrão de `FolhaImportResult`:

```
DivergenciaDados
├── Nome (string)
├── PeriodoInicio (DateOnly)
├── PeriodoFim (DateOnly)
└── Lancamentos (List<DivergenciaLancamentoDados>)

DivergenciaImportResult
├── Dados (DivergenciaDados)
├── Erros (List<string>)
├── Avisos (List<string>)
└── Abortar (bool)
```

## 2. Importador de divergências

### 2.1 DivergenciaImportador.cs

Mesmo padrão de `FolhaImportador`:
- Lê a aba **GERAL** (22 colunas com todos os dados consolidados)
- Ignora as abas específicas (EXTRAS ACIMA DE 2HRS, INTRAJORNADA etc.) — são subconjuntos
- Mapeamento de colunas por nome normalizado (cabeçalho flexível)
- Detecta a aba pelo conjunto de cabeçalhos: `CHAPA` + `EXTRA EXECUTADAS (ACIMA DE 2HRS)` + `INTRAJORNADA`
- Período extraído da coluna PERIODO (ex.: "20/08/2026 à 19/09/2026")
- Se o parsing do período falhar (formato inesperado, ausente): adicionar a `Erros` e setar `Abortar = true` — mesmo padrão do `FolhaImportador`

Colunas obrigatórias para detecção: CHAPA, NOME, SECAO, DATA, pelo menos uma coluna de divergência.

### 2.2 PlanilhaDetector.cs

Nova classe para auto-detecção do tipo de planilha:

```csharp
public enum TipoPlanilha { Extras, Folha, Divergencias, Desconhecido }

public static class PlanilhaDetector
{
    public static TipoPlanilha Detectar(Stream xlsx);
}
```

Lógica (primeiras 5 linhas de cada aba):
- Aba `GESTORES POR SEÇÃO` + aba `EXTRAS` → **Extras**
- Coluna `DESC. EVENTO` + `VALOR EVENTO TOTAL` → **Folha**
- Coluna `EXTRA EXECUTADAS` + `INTRAJORNADA` + `INTERJORNADA` → **Divergências**
- Nenhum match → **Desconhecido** (com sugestão de tipo mais próximo)

A Stream deve ser posicionada no início antes de cada tentativa (ou usar cópia/MemoryStream).

## 3. Upload unificado

### 3.1 Endpoint: POST /api/admin/import-unificado

Aceita `multipart/form-data` com:
- `arquivos[]` — 1 a 3 arquivos .xlsx
- `nome` — nome da competência (ex.: "Setembro/2026")
- `inicio` / `fim` — período (yyyy-MM-dd), usados para Extras; Folha e Divergências extraem do próprio conteúdo
- `competencia` — campo MM/AAAA para Folha (opcional, extraído do arquivo se ausente)

Fluxo:
1. Para cada arquivo, detectar tipo com `PlanilhaDetector`
2. Chamar o importador correspondente
3. Associar à mesma competência (criar `DivergenciaCompetencia` com FK para `Competencia` se Extras também foi importado)
4. Retornar resultado agregado por arquivo

Tipos duplicados (2 arquivos de Extras): rejeitar com erro.

### 3.2 Manter endpoints existentes

Os endpoints `/api/admin/import` e `/api/admin/folha/import` continuam funcionando para quem preferir importar individualmente. O unificado é um novo endpoint, não substitui.

### 3.3 UI de importação

Em `admin/import.html`:
- Novo card "Importação Unificada" acima dos existentes
- Campo de arquivo com `multiple` accept=".xlsx"
- Antes do upload: preview mostrando cada arquivo detectado (ícone + tipo)
- Campos de competência (nome, período)
- Resultado: card por arquivo mostrando tipo detectado + contagens + erros/avisos

## 4. Frontend — Aba "Divergências" (tab p5)

### 4.1 Arquivo: divergencias.js

IIFE self-contained, mesmo padrão de `evolucao.js`:
- Define `window.DIV = { abrir() { ... } }`
- Carregamento lazy na primeira abertura via `go('p5')`
- API própria: `GET /api/divergencias?competenciaId=X`

### 4.2 Integração em painel.js

```js
// Em go():
if (id === 'p5' && window.DIV) window.DIV.abrir();

// Em lerUrl():
if (a === 'p5') aba = a;

// Em pintarIdentidade() — visibilidade:
if (me.papel === 'auditor' || me.papel === 'gestor') {
  $('tab-p5').hidden = false;
}
```

### 4.3 Integração em painel.html

Nova tab entre Evolução Mensal e Diretoria & Gerência:
```html
<button id="tab-p5" data-pg="p5" role="tab" aria-selected="false" aria-controls="p5" hidden>Divergências</button>
```

Nova section `<section class="page" id="p5">` com o layout descrito abaixo.

### 4.4 Layout da aba

**Filtro local: Turno** (segmented button no topo da aba)
```html
<div class="seg" role="group">
  <button aria-pressed="true" data-v="">Todos</button>
  <button aria-pressed="false" data-v="DIURNO">Diurno</button>
  <button aria-pressed="false" data-v="NOTURNO">Noturno</button>
</div>
```

**5 KPIs** (cards `.kpi` clicáveis, selecionam o tipo de divergência):
| KPI | Label | Unidade | Cor |
|-----|-------|---------|-----|
| 0 | Extras acima de 2h | ocorrências | verde (#1e7a3c) | CLT art. 59 — excesso habitual configura risco trabalhista |
| 1 | Intrajornada | ocorrências | azul (#3b82c4) | CLT art. 71 — intervalo mínimo de 1h para jornada >6h |
| 2 | 7 dias ou mais sem folga | ocorrências | azul-escuro (#1f4e79) | CLT art. 67 — repouso semanal remunerado obrigatório |
| 3 | Interjornada | ocorrências | verde-claro (#7cb342) | CLT art. 66 — mínimo 11h entre jornadas |
| 4 | Batidas incluídas | qtd batidas | amarelo (#c9a000) | Registro manual — requer verificação de conformidade |

Cada KPI exibe tooltip com o contexto legal acima (legenda de risco compliance).

**Card "Por gerência"** — barras horizontais (componente `bars()` local ou reutilizado), clicáveis para filtrar. Tag com total.

**Grid 2 colunas:**
- Esquerda: **Evolução diária** — gráfico ECharts, barras por dia do período
- Direita: **Dia da semana** — gráfico ECharts, barras por dia da semana

**Card "Por supervisão"** — barras horizontais top 12, clicáveis para filtrar.

**Card "Gerência × divergência"** — tabela-matriz HTML pura (`.matrix`):
- Linhas: gerências
- Colunas: 5 tipos + total
- Cells com cor de fundo proporcional ao valor
- Clicável para filtrar por gerência
- Sortável por coluna

**Tabela de colaboradores** (`.tbl`, paginada):
- Colunas: Nome (chapa, função, seção, turno) | Gerência (supervisão) | Extras>2h | Intra | Inter | 7dias | Batidas | Total
- Expandível (clique na linha mostra datas das ocorrências com tipo e valor)
- Busca por nome/chapa
- Paginação (30 por página)
- Sortável por qualquer coluna

### 4.5 Endpoint: GET /api/divergencias

Query params: `competenciaId` (int, opcional — default: competência ativa)

Escopo: mesmo modelo de `/api/dados` — auditor vê tudo, gestor vê só seções vinculadas via `EscopoService`.

Resposta (formato compacto, arrays indexados para economia de payload):
```json
{
  "competencia": { "nome": "...", "periodoInicio": "2026-08-20", "periodoFim": "2026-09-19" },
  "scope": { "rotulo": "Gerência — Fulano", "secoes": [...], "ehAuditor": true },
  "secs": ["SEAGC - ...", ...],
  "gers": ["ALLINE ...", ...],
  "sups": ["ALEX ...", ...],
  "funs": ["ALMOXARIFE", ...],
  "people": {
    "024488": ["ADANIRA FONSECA BRAGA", 24, 43, 28, 5, "NOTURNO", "19:00|23:00|01:00|07:00"]
  },
  "rows": [[0, "024488", "17/09/2026", "09:39"], ...]
}
```

Ordem dos campos (contrato da API — não reordenar sem versionar):
- `people[chapa]` = `[nome, idxSecao, idxFuncao, idxSupervisao, idxGerencia, turno, horario]` (índices 0-6)
- `rows` = `[indTipo, chapa, data, valor]` (índices 0-3)

Os 5 tipos de divergência (IND):
```
0 = extras (Extras acima de 2h)
1 = intra (Intrajornada)
2 = dias7 (7 dias ou mais sem folga)
3 = inter (Interjornada)
4 = batidas (Batidas incluídas)
```

### 4.6 CSS

Componentes novos mínimos — a maioria reutiliza classes existentes:
- `.kpi` — já existe (pode precisar de variante com cor customizada via `--k` e `--kt`)
- `.brow`, `.tk`, `.hv` — barras horizontais já existem
- `.card`, `.tbl`, `.mono`, `.pill` — reutilizados
- `.seg` — segmented button (novo, ~15 linhas de CSS)
- `.matrix` — tabela cruzada (novo, ~30 linhas de CSS baseado no HTML de referência)

## 5. Fora de escopo (v1.0)

- Alteração no formato das planilhas de origem (sistemas externos)
- Dashboard separado/independente
- Notificações/alertas automáticos por divergência
- Integração com ponto eletrônico em tempo real
- Workflow de aprovação/sign-off (processo externo ao sistema)
- Indicadores pareados (violação detectada + violação corrigida) — requer processo de resolução que ainda não existe

## 5.1 Roadmap v1.1

- **Exportação CSV** das divergências (filtradas pela visão atual)
- **Tendência mês-a-mês** nos KPIs (requer ≥2 competências importadas; mostra delta e seta)
- **Preview de upload** (dry-run que valida e mostra resultado antes de confirmar a importação)

## 6. Verificação fim-a-fim

1. Upload de 3 planilhas no endpoint unificado → cada uma detectada e importada corretamente
2. Upload individual de cada tipo → funciona como antes
3. Aba Divergências visível para auditor e gestor
4. Gestor vê apenas seções da sua área
5. Filtros globais (Dir/Ger/Sup/Col) funcionam na aba de Divergências
6. Filtro de Turno funciona
7. KPIs clicáveis filtram por tipo
8. Gráficos renderizam com ECharts
9. Tabela de colaboradores é paginada, buscável, expandível
10. Matriz gerência × divergência é sortável
11. Auto-detecção testada com cada planilha real (Extras, Folha, Divergências) + arquivo não-reconhecido → retorna Desconhecido sem crash
12. Upload de arquivo corrompido/vazio → erro claro, sem efeito colateral no banco
