# Spec — Tier 1: Qualidade, Segurança, Saúde e Backup (2026)

- **Data:** 2026-09-10
- **Status:** implementado (Fases 1–5)
- **Objetivo:** fechar lacunas de go-live do Painel de Horas Extras com adoção de ferramentas de
  mercado, sem quebrar as decisões do projeto (front vanilla/offline-first, sem CDN).

## 1. Qualidade E2E — Playwright + axe-core

- Projeto `tests/He.App.E2E` (Node/TS). `webServer` sobe o app (`dotnet run`, Development, DevLdap,
  SQLite/keys temporários). Seed por API (`global-setup.ts`): login dev → import (fixture gerada
  em runtime com `exceljs`) → vínculo idempotente.
- Cobertura: autenticação, painel (KPIs, régua, filtros, tabela), Painel do Dia (dialog, prev/next,
  Esc, filtro, detalhamento), admin (relatório/CSV, dialog de vínculo), headers e **a11y**.
- A11y: `@axe-core/playwright` com assert de **0 violações `serious`/`critical`** em cada tela e no
  dialog do dia.

## 2. Segurança — headers + CSP estrita

- Pacote `NetEscapades.AspNetCore.SecurityHeaders`.
- **Scripts inline extraídos** para arquivos externos (`login.js`, `sem-acesso.js`,
  `admin/{index,import,gestores,relatorio}.js`), permitindo CSP sem `'unsafe-inline'`.
- CSP: `default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:;
  font-src 'self'; connect-src 'self'; base-uri 'self'; form-action 'self';
  frame-ancestors 'none'; object-src 'none'`. `Referrer-Policy: no-referrer`; `nosniff`.
  HSTS apenas fora de Development.
- **Estilos dinâmicos via CSSOM** (`element.style.width = …`), nunca por `style="…"` injetado
  (o CSP bloqueia atributos inline). Regressão coberta por teste E2E de proporcionalidade das barras.

## 3. Saúde — health checks

- `GET /health/live` (processo) e `GET /health/ready` (SQLite + alcançabilidade do LDAPS).
- Checks: `self`, `SqliteHealthCheck` (SELECT 1 via DbContext), `LdapHealthCheck` (TCP host:porta;
  não aplicável com DevLdap). Anônimos; detalhes só em Development. `/health` fora da allowlist
  de host (sondas do proxy usam o host do contêiner).

## 4. Backup/DR — Litestream (S3)

- `deploy/litestream.yml` + `deploy/docker-compose.backup.yml` (sidecar) replicando `/data/he.db`
  continuamente para S3-compatível; retenção 720h. Restore point-in-time documentado no guia.
- Complementa o `GET /api/admin/backup` (VACUUM INTO) sob demanda.

## 5. CI — GitHub Actions

- `.github/workflows/ci.yml`: jobs `dotnet` (build+test), `e2e` (Playwright), `secrets` (gitleaks)
  e `image-scan` (Trivy, não bloqueante).

## Critérios de aceite

- E2E verde e axe sem `serious`/`critical`; `dotnet test` 71/71.
- Headers de segurança presentes; CSP sem erros de console; barras proporcionais.
- `/health/ready` saudável; compose do backup válido.
- CI definido para rodar build+test+E2E+segredos.
