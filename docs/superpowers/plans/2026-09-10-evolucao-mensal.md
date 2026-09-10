# Evolução Mensal — Implementation Plan

> **For agentic workers:** executado inline. Passos com `- [ ]`.

**Goal:** aba "Evolução Mensal" (folha por competência) escopada, com import dedicado, API agregada e ECharts self-hosted.

**Architecture:** novas entidades `FolhaCompetencia`/`FolhaLancamento` + parser `FolhaImportador`; `EvolucaoService` agrega e escopa; aba no painel renderiza com ECharts local.

**Tech Stack:** .NET 10, EF Core/SQLite, ClosedXML, ECharts (vendor), vanilla JS.

## Global Constraints

- pt-BR na UI; C#/inglês no código. Sem CDN. Escopo por `NormNome` (chapa como chave).
- Não alterar o import/fluxo atual de HE por dia.

---

### Fase 1 — Modelo + parser + import
- [ ] `Domain/FolhaModelos.cs` (entidades + DTOs + `FolhaImportResult`).
- [ ] `Domain/FolhaImportador.cs` (mapeamento robusto de cabeçalho; eventos; horas/valor; `BASE_GESTOR`).
- [ ] `Data/AppDbContext.cs` (DbSets + índices) e `Data/HeStore.cs` (`SubstituirFolhaAsync`, listar/excluir).
- [ ] `Services/FolhaImportacaoService.cs` + endpoints admin (`/api/admin/folha/*`).
- [ ] Testes unitários do parser.

### Fase 2 — API agregada
- [ ] `Services/EvolucaoService.cs` (cubo escopado).
- [ ] `GET /api/evolucao` + `GET /api/evolucao/csv`.

### Fase 3 — UI + ECharts
- [ ] `wwwroot/vendor/echarts.min.js` self-hosted.
- [ ] Aba "Evolução Mensal" em `painel.html` + `painel.js` + CSS.
- [ ] Import da folha na página admin (import.html/js).
- [ ] E2E (aba, filtros, CSV, gestor escopado).

### Fase 4 — Verificação
- [ ] `dotnet test` + E2E + smoke Docker + deploy.
