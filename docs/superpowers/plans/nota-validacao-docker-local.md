# Nota — Validação local em Docker (pré-homologação)

- **Data:** 2026-09-10
- **Ambiente:** Docker Desktop 29.6.1 (Linux engine) no host de desenvolvimento; imagem
  construída de `deploy/Dockerfile` (multi-stage, `aspnet:10.0`, Release) via
  `deploy/docker-compose.yml` + override de dev `deploy/docker-compose.dev.yml` (não versionado).
- **Objetivo:** validar o que **não** depende do AD real (`chs.local`) nem do proxy TLS do
  EasyPanel — build da imagem, boot, volume, import, escopo, relatório e backup.
- **Não substitui** os blocos `PENDING-INFRA` do `checklist-go-live.md` (LDAPS, grupos AD reais,
  FQDN/TLS, forwarded headers).

## Como foi executado

```powershell
docker compose -f deploy/docker-compose.yml -f deploy/docker-compose.dev.yml build
docker compose -f deploy/docker-compose.yml -f deploy/docker-compose.dev.yml up -d
# UI local: http://localhost:5080/login.html  (login dev: admin = auditor, demais = gestor)
```

Override de dev (só validação local): `ASPNETCORE_ENVIRONMENT=Development`,
`AllowedHosts=localhost`, `Auth__Ldap__UseSsl=false`, porta `5080:8080`. O login fake
(`DevLdapLogin`) resolve `admin` = auditor (grupo sintético) e qualquer outro usuário = gestor;
SID sintético `S-1-5-21-dev-<sam>`.

## Resultados observados (HTTP ponta-a-ponta no contêiner)

Import da planilha real `EXTRAS_COM_GESTORES (1).xlsx` como `Setembro/2026`
(período 20/08/2026 a 07/09/2026) — **idêntico ao baseline da Task 13**:

| Métrica | Esperado | Observado |
|---|---|---|
| Seções | ≈ 64 | **64** |
| Lançamentos | 3.327 | **3.327** |
| Erros | 0 | **0** |
| Avisos | vazios | **vazios** |
| Órfãos de vínculo | 0 | **0** |
| Catálogo de líderes (pessoas/relatório) | ≈ 45 | **45** |

- **LOURDES SOANE GUIMARAES ALVES:** 31 seções lideradas, 454.991 min de extras.
- **Relatório antes de vínculo:** 45/45 `Sem vínculo AD`.
- **Vínculo (dev):** SID `S-1-5-21-dev-eduardo` ↔ LOURDES → gestor `eduardo`:
  `/api/me` → `papel=gestor`, `area="Diretoria — LOURDES SOANE GUIMARAES ALVES"`;
  `/api/dados` → **31 seções** (não 64), 1.044 colaboradores, 2.600 linhas, soma **454.991 min**
  (bate com o relatório).
- **Backup:** `GET /api/admin/backup` → HTTP 200, 389.120 bytes; arquivo em `/data/backups`;
  `PRAGMA integrity_check` = `ok`; contém 64 seções / 3.327 lançamentos / 1 competência /
  1 vínculo / 3 registros de auditoria.
- **Relatório `.xlsx`:** HTTP 200, 9.639 bytes.
- **Persistência de volume:** `restart` do contêiner → competência `id=1` preservada
  (mesmo `importadaEm`), 64 seções / 3.327 lançamentos ainda disponíveis; chaves de Data
  Protection reutilizadas em `/data/keys`.

### Testes negativos de autorização/segurança

| Cenário | Esperado | Observado |
|---|---|---|
| `/api/dados` sem login | 401 | **401** |
| `/api/dados` gestor sem vínculo | 403 `semVinculo` | **403** |
| `/api/admin/pessoas` / `/backup` como gestor | 403 | **403** |
| `Host: evil.example` (allowlist) | 400 | **400** |
| POST sem token antiforgery | 400 | **400** |

## Observações / diferenças vs. homologação

- **Antiforgery é ligado à identidade:** o token obtido anônimo não vale após o login; o front
  rebusca `/api/antiforgery` após autenticar. (Sem impacto no app; só afetou o script de teste.)
- **Login fake:** o bind LDAPS, `memberOf`/grupos aninhados e a revalidação fail-closed do auditor
  **não** foram exercitados aqui — dependem do DC real (checklist Steps 1–2).
- **TLS/proxy:** o contêiner sobe em HTTP puro; HSTS, forwarded headers restritos e cookie
  `Secure=true` só se validam atrás do proxy do EasyPanel.
- Em `Development` o `DeveloperExceptionPage` está ativo (stack trace em erro de JSON), como
  esperado; em `Production` isso não ocorre.

## Conclusão

Build, boot, persistência, import, escopo, relatório, backup/restore-integridade e controles de
autorização **validados localmente** em contêiner Linux. Blocos 1–3 do `checklist-go-live.md`
seguem `PENDING-INFRA` (AD real + EasyPanel).

## Redesign visual 2026 (2026-09-10)

Aplicado o sistema de design (`2026-09-10-redesign-visual-design.md`): tokens, tipografia fluida,
fontes self-hosted, logo CHS+AGIR em todas as telas, dark mode e acessibilidade AA+.

- **Imagem reconstruída** e servida: `/painel.css`, `/painel.js`, `/fonts/*.woff2`,
  `/img/chs-agir.png` respondem **200** (fontes `font/woff2`, logo `image/png`).
- **Zero CDN de terceiros** (`googleapis`/`gstatic` ausentes em todas as telas).
- **Zero `style=` inline** em HTML (era 20).
- **Contraste AA** confirmado nos dois temas (claro e escuro ≥ 5,4:1 nos textos).
- **Sem regressão funcional:** `dotnet test` **71/71**; smoke de API (login, competências,
  `/api/dados` auditor 64/3.327) e negativos de autorização (401/403/400) inalterados.
- Artefatos: `painel.css`, `admin/admin.css`, `painel.js`, `admin/admin.js`, 7 HTML,
  `wwwroot/fonts/`, `wwwroot/img/chs-agir.png`.

## Correções pós-validação (2026-09-10)

- **UTF-8:** corrigida dupla codificação em `painel.html` (origem: `Get-Content`/`Set-Content`
  em ANSI no PowerShell 5.1) e o `Content-Type` dos estáticos agora declara `charset=utf-8`
  (`Program.cs`, inclui o fallback `painel.html`), eliminando a adivinhação de encoding pelo
  navegador. Validado nas 7 telas (`text/html; charset=utf-8`, acentos corretos, sem BOM).
- **Logo:** gerada versão branca `wwwroot/img/chs-agir-branca.png` (mono, alpha preservado)
  usada no header escuro **sem chip**, no **canto superior esquerdo**, altura **40 px**
  (30 px no mobile) com leve `drop-shadow` para definição. Login e sem-acesso seguem com a
  versão azul original em fundo claro.
- `dotnet build`/`dotnet test` **71/71** e smoke de API sem regressão.

## Painel do Dia — drill-down da Régua (2026-09-10)

Feature implementada: clicar num dia da Régua de Competência abre um `<dialog>` dashboard.

- Conteúdo: KPIs (HE do dia, colaboradores, média, % do período), comparação vs. média dos dias
  com HE, barras por supervisão/gerência e tabela de colaboradores (clique → detalhamento).
- Navegação `‹/›` entre dias do período; Esc/backdrop fecham; respeita os filtros ativos.
- Deep-link `?dia=dd/MM` e beacon `view` (`recorte=dia=dd/MM`); KPI "Dia mais crítico" abre o dia.
- Acessibilidade: `<dialog>` nativo, `aria-labelledby`, `aria-live` na comparação, tabela com
  `<caption>`/`scope`.
- Verificação: `dotnet test` **71/71**; smoke Docker OK (`id="diaDlg"`, `.dia-dlg`, `abrirDia`
  servidos); negativos de autorização inalterados.
- Artefatos: `painel.html`, `painel.css`, `painel.js`; spec/plano
  `2026-09-10-painel-do-dia-*.md`.

## Ranking por nível (correção de dados) — 2026-09-10

- No dado real, 3 diretores também ocupavam a coluna de gerência (e 7 gerentes supervisionavam),
  fazendo-os aparecer nos rankings errados.
- Correção: cada líder é classificado pelo **nível mais alto** (`diretor > gerente > supervisor`)
  e aparece só no seu ranking (`grupoNivel` em `painel.js`). Efeito real: gerências **11→8**,
  supervisões **40→33**, diretorias 4.

## Tier 1 — Qualidade, Segurança, Saúde, Backup e CI (2026-09-10)

- **E2E:** `tests/He.App.E2E` (Playwright + axe-core) — **26 testes verdes**; axe sem violações
  `serious`/`critical` em todas as telas e no dialog do dia. Cobre auth, painel, Painel do Dia,
  admin, headers, saúde e proporcionalidade das barras.
- **CSP estrita:** scripts inline extraídos para `.js` externos; `NetEscapades.SecurityHeaders`
  com CSP sem `'unsafe-inline'`, `Referrer-Policy: no-referrer`, `frame-ancestors 'none'`.
- **Correção de regressão:** o CSP bloqueava `style="…"` inline — barras caíram para 2 px e o
  cabeçalho do admin perdeu estilo. Refatorado para **CSSOM** (`element.style.width`) e classes.
  Barras voltaram proporcionais (validado com dados reais e por teste E2E).
- **Health checks:** `/health/live` e `/health/ready` (SQLite + LDAP), anônimos.
- **Backup/DR:** `deploy/litestream.yml` + `deploy/docker-compose.backup.yml` (S3), com restore
  documentado; complementa o `VACUUM INTO` existente.
- **CI:** `.github/workflows/ci.yml` (dotnet, e2e, gitleaks, trivy).
- Verificação: `dotnet test` **71/71**, E2E **26/26**, compose validado.




