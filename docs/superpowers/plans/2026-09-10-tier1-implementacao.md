# Tier 1 — Implementation Plan (Qualidade, Segurança, Saúde, Backup, CI)

> **For agentic workers:** executado inline. Passos com `- [x]`.

**Goal:** adicionar E2E (Playwright+axe), headers de segurança/CSP, health checks, Litestream e CI.

**Architecture:** front vanilla preservado; scripts inline extraídos; CSP estrita; health endpoints
anônimos; sidecar Litestream opcional; CI em GitHub Actions.

**Tech Stack:** Playwright, @axe-core/playwright, exceljs, NetEscapades.SecurityHeaders, Litestream,
GitHub Actions.

## Global Constraints

- Sem framework/CDN no front; estilos dinâmicos via CSSOM (CSP).
- Não alterar endpoints/regras de negócio existentes.

---

### Fase 1 — E2E (Playwright + axe-core)

- [x] Criar `tests/He.App.E2E` (`package.json`, `playwright.config.ts`, `global-setup.ts`, `helpers/`, `specs/`).
- [x] Fixture gerada em runtime (`helpers/fixture.ts`) e seed por API idempotente.
- [x] Specs: auth, painel, painel-dia, admin, headers, health, a11y.
- [x] `npm ci` + `npx playwright install chromium` + suíte verde (**26/26**), axe sem `serious`/`critical`.
- [x] Corrigir `scrollable-region-focusable` (`.scrollx` com `tabindex="0"` + `role="region"`).

### Fase 2 — Headers + CSP

- [x] Extrair `<script>` inline para `.js` externos (6 telas).
- [x] `NetEscapades.AspNetCore.SecurityHeaders` + CSP estrita + `Referrer-Policy: no-referrer`.
- [x] Substituir `style="…"` dinâmico por CSSOM (`bars()` em `painel.js`; identidade em `admin.js`).
- [x] Teste E2E de headers e de proporcionalidade das barras.

### Fase 3 — Health checks

- [x] `SqliteHealthCheck`, `LdapHealthCheck`, `HealthJson`.
- [x] `/health/live` e `/health/ready` anônimos; `/health` fora da allowlist.
- [x] Spec E2E `health.spec.ts`.

### Fase 4 — Litestream (S3)

- [x] `deploy/litestream.yml` (S3, retenção 720h).
- [x] `deploy/docker-compose.backup.yml` (sidecar) + `.env.exemplo`.
- [x] Seção de restore no `GUIA-DEPLOY-EASYPANEL.md`.
- [x] `docker compose config` validado.

### Fase 5 — CI

- [x] `.github/workflows/ci.yml` (dotnet, e2e, gitleaks, trivy).

## Verificação

- [x] `dotnet test` **71/71**.
- [x] E2E **26/26**.
- [x] Docker reconstruído; barras proporcionais confirmadas com dados reais.
