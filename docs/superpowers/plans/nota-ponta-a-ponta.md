# Nota — Integração ponta-a-ponta com a planilha real (Task 13)

- **Data:** 2026-09-09
- **Commits do fluxo validado:** `950d271..8a953b3` (bootstrap → admin API/pages e SPA escopado) + este commit da nota.
- **Ambiente/servidor:** `ASPNETCORE_ENVIRONMENT=Development` (DevLdap ligado via `appsettings.Development.json`), app executado localmente (`dotnet He.App.dll --urls http://localhost:5110`) com **banco SQLite descartável** em pasta temporária (começou vazio). Nenhum código de produção foi alterado.

## Números reais observados (HTTP ponta-a-ponta)

Import da planilha real `EXTRAS_COM_GESTORES (1).xlsx` como `Setembro/2026` (período confirmado no arquivo: 20/08/2026 a 07/09/2026):

| Métrica | Esperado (plano) | Observado |
|---|---|---|
| Seções | ≈ 64 | **64** |
| Lançamentos | 3.327 | **3.327** |
| Erros | 0 | **0** |
| Avisos | vazios | **vazios** |
| Órfãos de vínculo | — | 0 |
| Catálogo de líderes (pessoas/relatório) | ≈ 45 | **45** |

- Exemplo validado: **LOURDES SOANE GUIMARAES ALVES** → 31 seções lideradas (Diretor(a)/Gerente), 454.991 min de extras na área.
- **Relatório antes de qualquer vínculo:** 45/45 linhas `Sem vínculo AD`.
- **Vínculo de teste (dev):** SID sintético `S-1-5-21-dev-eduardo` ↔ LOURDES → gestor `eduardo` (login dev) passou a ver **apenas** as 31 seções dela em `/api/dados` (NÃO os 64), 2.600 linhas de lançamentos, soma de minutos = 454.991 (bate com o relatório). `/me` → `papel=gestor`, `area="Diretoria — LOURDES …"`.
- **Relatório após o gestor abrir o painel (+ heartbeat):** 1 linha `Acessou` (LOURDES), 44 `Sem vínculo AD`. Sessão com `open`+`heartbeat` registrada (eventos=2, primeiro acesso gravado). Observação de fidelidade à spec §9: o status `Acessou` exige sessão com `open` **e** ≥1 evento de interação — só o `open` do `/api/dados` deixa o status em `Não acessou`.
- `GET /api/admin/relatorio.xlsx` → HTTP 200, 9.638 bytes (válido).

## Discrepâncias vs. plano

Nenhuma discrepância de números. 64/3.327/0/avisos vazios e catálogo 45 bateram exatamente com a expectativa do plano.

## Caveat do vínculo em dev

Não há DC real no ambiente de desenvolvimento: `DevLdapLogin` não implementa `IAdSearch`, então `/api/admin/ad/search` responde 503; o vínculo foi feito chamando `POST /api/admin/vinculos` diretamente com SID sintético do DevLdap. Em homologação com DC (Task 15) o fluxo deve ser repetido com conta e SID reais via a busca AD.
