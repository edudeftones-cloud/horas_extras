# Spec — Aba "Evolução Mensal" (folha de horas extras por competência)

- **Data:** 2026-09-10
- **Status:** aprovado para implementação
- **Base:** dashboard de referência `referencias/dashboard_EVOLUCAO_MENSAL_HORAS_EXTRAS_MAR-AGO_2026.html` e as planilhas `referencias/REL HORAS EXTRAS - GESTOR MM-2026.xlsx`.

## 1. Objetivo

Adicionar ao painel uma aba **"Evolução Mensal"** que compara as competências (meses) de horas
extras a partir do **extrato de folha** (eventos + horas + R$), escopada por área para gestores e
total para auditores.

## 2. Fonte de dados (formato real)

Extrato de folha, **1 arquivo por competência** (`REL HORAS EXTRAS - GESTOR MM-2026.xlsx`),
aba principal (`Sheet`) com colunas que **variam em ordem e nome** entre meses:
`CHAPA, NOME, FUNCAO, SECAO, SUPERVISOR, GERENCIA, DIRETORIA, DESC. EVENTO, REF. EVENTO,
VALOR EVENTO TOTAL, MESCOMP, ANOCOMP`. Aba opcional `BASE_GESTOR(ES)` com a cadeia por seção.
Eventos: `HORA EXTRA 60%`, `HORA EXTRA 100%`, `DSR HORA EXTRA`, `DIF. ...`.

## 3. Decisões (melhores práticas)

1. **Nome da aba:** "Evolução Mensal".
2. **Competência:** derivada do **próprio arquivo** (`MESCOMP`+`ANOCOMP` → `MM/AAAA`), com
   **override opcional** no formulário de importação (o usuário pode informar `MM/AAAA`).
3. **Casamento de colaborador:** por **chapa** (chave estável), nunca por nome.
4. **Escopo:** ~~gestor vê só a própria área (cadeia Supervisor/Gerência/Diretoria por
   `NormNome`); auditor vê tudo. Reaproveita `EscopoService`.~~ **Substituído em 2026-09-15** —
   ver `docs/superpowers/specs/2026-09-15-evolucao-mensal-admin-only-design.md`: a aba passa a
   ser **restrita a auditores**, dado o caráter sensível dos valores em R$ por colaborador.
5. **Gráficos:** **ECharts self-hosted** (`wwwroot/vendor/echarts.min.js`), sem CDN.
6. **Import dedicado**, separado do import de HE por dia.

## 4. Modelo de dados

- `FolhaCompetencia`: `Id, Nome (MM/AAAA), Ano, Mes, ImportadaEm, UsuarioImportacao`.
  Índice único `(Ano, Mes)`.
- `FolhaLancamento`: `Id, FolhaCompetenciaId, Chapa, Nome, Funcao, Secao, NormSecao,
  Supervisor, NormSupervisor, Gerencia, NormGerencia, Diretoria, NormDiretoria, Evento
  (HE60|HE100|DSR|DIF), Horas (decimal), Valor (decimal)`.
  Índices `(FolhaCompetenciaId, Chapa)`, `(FolhaCompetenciaId, NormSecao)`.

## 5. Import (admin, auditor)

- `POST /api/admin/folha/import` (multipart: `arquivo`, `competencia?`): parseia a folha,
  deriva/normaliza a competência, **substitui** a competência (preserva `Id`) e retorna o resumo
  (competência, lançamentos, eventos, erros, avisos).
- `GET /api/admin/folha/competencias` e `DELETE /api/admin/folha/competencias/{id}`.
- Parser robusto: localiza colunas por nome normalizado; aceita a cadeia inline ou via `BASE_GESTOR`.

## 6. API agregada (escopada)

- `GET /api/evolucao?comp=&dir=&ger=&sup=` → cubo agregado e escopado: KPIs (Valor pago,
  Custo c/ DSR, Horas, Colaboradores), `months`, `dirs/gers/sups`, evolução por mês,
  composição (HE60/HE100/DSR), top seções, top 15 colaboradores, composição por mês,
  intensidade/colaborador, evolução por diretoria, detalhamento por diretoria e `emps`.
- `GET /api/evolucao/csv` → exportação (mesmo recorte).
- `Cache-Control: no-store`.

## 7. UI

- Nova aba **Evolução Mensal** na nav do painel.
- Filtros: Competência (múltipla), Diretoria, Gerência, Supervisão, Limpar, Exportar CSV.
- KPIs + seções do dashboard, com a linguagem visual atual (tokens), ECharts self-hosted.

## 8. Acessibilidade/segurança

- Gestor escopado; auditor total; `no-store`; beacons de uso (`/api/audit`).
- Gráficos com rótulo textual/alternativa; foco e teclado.

## 9. Testes

- Unit: parser (cabeçalhos variáveis, eventos, horas/valor) e agregações.
- E2E: import da folha, aba carrega, filtros, CSV, gestor escopado.

## 10. Fora de escopo

- Reconciliar a folha com a HE por dia; projeções/predições.
