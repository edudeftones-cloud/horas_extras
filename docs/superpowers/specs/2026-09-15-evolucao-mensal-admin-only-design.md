# Spec — Evolução Mensal restrita à auditoria (admin-only)

- **Data:** 2026-09-15
- **Status:** aprovado para implementação
- **Base:** `docs/superpowers/specs/2026-09-10-evolucao-mensal-design.md` (substitui a decisão #4,
  "Escopo", daquela spec). Avaliação de segurança feita contra os checklists de
  `security-appsec-engineer`, `engineering-identity-access-engineer`, `security-compliance-auditor`
  e `engineering-code-reviewer` (`agency-agents-main`, pasta `_REPOSITÓRIOS`).

## 1. Objetivo

Restringir o acesso à aba "Evolução Mensal" (KPIs e gráficos com valores em R$ de horas extras por
colaborador, hoje visível a qualquer gestor autenticado, escopado à própria área) para que **só
auditores** (grupo AD de auditoria) possam visualizá-la. Motivo: dado financeiro individual
sensível — poucos devem ter acesso.

## 2. Decisão de escopo (substitui a decisão #4 da spec de 2026-09-10)

- **Antes:** gestor vê a própria área; auditor vê tudo.
- **Agora:** **somente auditor** acessa a Evolução Mensal, em qualquer nível. Gestores perdem
  acesso à página e à API por completo — não há mais um recorte "gestor vê sua área".
- Os filtros de Diretoria/Gerência/Supervisão continuam existindo na UI, mas como drill-down do
  auditor sobre o total — deixam de ser mecanismo de restrição por área.

## 3.0. Amendment (2026-09-15, tarde) — volta pro painel, escondida por papel

Decisão revista pelo usuário: a página deixa de ser uma rota `/admin/` separada e volta a
ser uma aba dentro de `painel.html` (ao lado de "Visão Geral"), mas **só visível/habilitada
para quem é auditor** — a aba fica `hidden` no HTML e só é revelada por `painel.js` quando
`GET /api/me` responde `papel === 'auditor'`.

**O que NÃO muda:** a barreira de segurança real continua sendo o servidor — o endpoint
segue em `GET /api/admin/evolucao`, dentro do `MapGroup("/api/admin").RequireAuthorization("Auditor")`,
exatamise como descrito nas seções 4-6 abaixo. Esconder a aba no HTML é só UX (evita um
gestor ver uma aba que não vai funcionar pra ele); mesmo que alguém force a aba via URL
(`?aba=p4`) ou remova o `hidden` via devtools, a API continua recusando com 403 e o cliente
redireciona pra `sem-acesso.html` — nenhum dado sai do servidor pra quem não é auditor.

**O que muda:** `wwwroot/admin/evolucao.html` e `wwwroot/admin/evolucao.js` foram removidos
(voltaram a viver em `wwwroot/evolucao.js`, carregado por `painel.html`); os links de nav e
o card "Evolução Mensal" saíram das páginas `admin/*.html`.

## 3. Mudança de superfície (onde a página mora) — texto original (2026-09-15, manhã), ver amendment acima

- **Sai:** aba "Evolução Mensal" (`#p4`) de `painel.html` — botão da nav (`#tab-p4`), a seção
  inteira, e `<script src="evolucao.js">`.
- **Entra:** `wwwroot/admin/evolucao.html` — página própria, seguindo o padrão já usado em
  Importar/Gestores/Relatório: `<nav class="adm-nav">`, guarda `papel === 'auditor'` client-side
  via `admin.js` (`iniciar('evolucao')`), `<link rel="stylesheet" href="../painel.css">` (reaproveita
  `.evo-*`/`.kpis`/`.card`) + `admin.css` para o chrome do admin.
- `evolucao.js` muda de `wwwroot/evolucao.js` para `wwwroot/admin/evolucao.js`; troca a chamada de
  `/api/evolucao` para `/api/admin/evolucao`.
- Nav admin duplicada nas 5 páginas (`index.html`, `import.html`, `gestores.html`, `relatorio.html`,
  `evolucao.html`, mesmo padrão de duplicação estática já existente): acrescenta o link
  "Evolução Mensal"; novo card na grade de "Visão geral" do `index.html`.
- `painel.js`: remove as duas referências a `p4`/`window.EVO` (hoje ~linhas 485 e 533).

## 4. Backend

- `GET /api/evolucao` sai de `PainelEndpoints.cs`. **A rota antiga deixa de existir** — não fica
  como alias esquecido; isso é um critério de aceite explícito (ver item 7, último teste).
- Novo `GET /api/admin/evolucao`, mapeado dentro do `MapGroup("/api/admin").RequireAuthorization("Auditor")`
  já existente em `AdminEndpoints.cs` — o mesmo mecanismo que já protege `folha/import`, `vinculos`,
  `backup`, etc. Nenhum mecanismo de autorização novo é inventado.
- Remove o branch de escopo por gestor (`escopoNorm`/`vinculo`) do endpoint e de
  `EvolucaoService.MontarAsync` — só resta o caminho "vê tudo" (código morto sai).
- `Cache-Control: no-store` mantido.
- **Fora desta mudança:** import da folha (`POST /api/admin/folha/import` e correlatos) — já está
  no grupo admin, não muda.

## 5. Auditoria / decisão documentada (LGPD)

Decisão deliberada, confirmada com o usuário: **não** adicionar log de "visualização" da página
(heartbeat/tab/view) para a Evolução Mensal — mantém o padrão já usado em Relatório e Gestores,
onde só ações que alteram dado (`AuditoriaAdmin`: importar, vincular/desvincular, apagar
competência, backup) são logadas.

Racional registrado aqui para consulta futura (evita parecer omissão numa auditoria): a proteção
do dado é a policy `Auditor` na rota (reforçada pela checagem client-side em `admin.js`), não o
log de acesso; abrir uma exceção a esse padrão só para esta página quebraria a consistência do
admin sem ganho de segurança adicional — o auditor já é revalidado contra o AD a cada request,
fail-closed.

## 6. Verificação de superfície completa (nenhum outro vazamento do mesmo dado)

Checado nesta spec, não presumido: `Valor` por colaborador só existe em dois lugares no backend
hoje — `EvolucaoService`/`/api/evolucao` (rota que estamos movendo) e o resumo agregado retornado
por `POST /api/admin/folha/import` (já dentro do grupo protegido, e é só um total agregado, não
por pessoa). O CSV da aba é gerado 100% no cliente a partir do JSON já buscado — não existe
`/api/evolucao/csv` server-side para mover. `admin/relatorio.html`/`relatorio.xlsx` (quem acessou
o painel) não expõe valores de HE. Os arquivos de referência em `referencias/` (xlsx e HTML de
exemplo) já estão fora do `wwwroot` e no `.gitignore` — não são servidos pela aplicação.

## 7. Testes

- `tests/He.App.Tests/Api/PainelApiTests.cs`: remover os 2 testes de `/api/evolucao` (um deles
  hoje faz login como gestor "edu" e espera 200 — vira o teste negativo, movido para o arquivo de
  testes admin).
- Testes admin, em `tests/He.App.Tests/Api/AdminApiTests.cs` (já existe, reaproveita o mesmo
  `TestServer`/helpers dos demais endpoints do grupo `admin`):
  - gestor autenticado → `GET /api/admin/evolucao` → **403**.
  - sem sessão (não autenticado) → `GET /api/admin/evolucao` → segue o mesmo comportamento já
    coberto pelos testes existentes dos outros endpoints do grupo `admin` (replicar o padrão
    existente, não inventar um novo).
  - auditor autenticado, sem folha importada → 404 `semFolha` (mantém).
  - auditor autenticado, com folha → 200, mesmo payload de hoje (`kpis`, `colaboradores`, `meses`).
  - `GET /api/evolucao` (rota antiga) → confirma que **não resolve mais** (404/405), fechando o
    critério de aceite do item 4.

## 8. Documentação

- Atualiza `docs/superpowers/specs/2026-09-10-evolucao-mensal-design.md`, seção 4, apontando para
  esta spec como a decisão vigente de escopo.
- `README.md`: sem mudança estrutural necessária (já descreve `wwwroot/` genericamente como
  "login/painel/sem-acesso + páginas admin").

## 9. Fora de escopo

- Deploy Docker / domínio local `http://horas-extras.chs.local/` — etapa posterior, fora deste
  pacote.
- Upload das duas planilhas (HE por dia e folha/valores) — já é admin-only hoje, não muda.
- Reconciliação folha × HE por dia, projeções — já fora de escopo na spec original de 2026-09-10.
