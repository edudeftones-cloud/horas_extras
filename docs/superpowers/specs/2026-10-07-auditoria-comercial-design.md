# Auditoria Comercial — Spec de Remediação

**Data:** 2026-10-07
**Escopo:** Preparar o horas_extras para comercialização como produto SaaS
**Case study:** Hospital CHS (deployment atual como laboratório)

---

## Contexto

Auditoria 360° por 4 especialistas (Architect, C# Reviewer, Security/LGPD, Market Research) identificou **38 findings** (8 critical, 13 high, 12 medium, 5 low). Este documento detalha a remediação em 5 fases, priorizadas por impacto na comercialização.

### Diferenciais a preservar

- **Detecção de divergências CLT** (5 tipos automáticos) — nenhum concorrente oferece
- **Painel gestor hierárquico** via AD (supervisor → gerência → diretoria)
- **Compliance trabalhista embedded** nas regras de importação

---

## Fase 1 — Fundação: Segurança & Código (~2 semanas)

Resolve os criticals de código e segurança de uploads. Zero mudança de schema, zero mudança de API contract. Tudo retrocompatível.

### 1.1 Logging nos services

**Problema:** 12+ catch blocks engolem exceções sem logging (ImportacaoService, FolhaImportacaoService, DivergenciaImportacaoService, PlanilhaImportador, DivergenciaImportador).

**Implementação:**
- Injetar `ILogger<T>` em cada service via construtor
- Em cada catch block: `logger.LogError(ex, "Contexto: {Operacao}", operacao)` ANTES de retornar erro genérico
- Manter mensagem genérica ao usuário (segurança), mas logar a exceção completa server-side
- Configurar Serilog com sink para arquivo (`/data/logs/`) + rolling diário + retenção 30 dias

**Arquivos:** `ImportacaoService.cs`, `FolhaImportacaoService.cs`, `DivergenciaImportacaoService.cs`, `PlanilhaImportador.cs`, `DivergenciaImportador.cs`

**Verificação:** Build + import de planilha inválida → exception aparece nos logs com stack trace completo.

### 1.2 Validação de file uploads

**Problema:** 4 endpoints de import aceitam qualquer arquivo, qualquer tamanho, sem rate limit.

**Implementação:**
- `FormOptions.MultipartBodyLengthLimit = 52_428_800` (50 MB) no `Program.cs`
- Antes de cada `new XLWorkbook(stream)`:
  - Checar `archivo.Length > 0 && archivo.Length <= 50_000_000`
  - Checar `archivo.ContentType` contém `spreadsheetml` ou `openxmlformats`
  - Checar magic bytes: primeiros 4 bytes = `50 4B 03 04` (ZIP header)
- Rate limit: reusar padrão do audit endpoint (IMemoryCache, chave `"upload:{sam}"`, 5 imports/hora)
- Logar tentativa rejeitada: `logger.LogWarning("Upload rejeitado: {Motivo}, {Sam}, {Size}", ...)`

**Arquivos:** `AdminEndpoints.cs` (4 endpoints de import), `Program.cs` (FormOptions)

**Verificação:** Upload de arquivo .txt renomeado para .xlsx → 400 com mensagem clara. Upload >50MB → 413.

### 1.3 Form field constants

**Problema:** Strings literais ("arquivo", "nome", "inicio", "fim", "competencia", "arquivos") em 15+ locais.

**Implementação:**
```csharp
// No topo de AdminEndpoints.cs
private static class F
{
    public const string Arquivo = "arquivo";
    public const string Arquivos = "arquivos";
    public const string Nome = "nome";
    public const string Inicio = "inicio";
    public const string Fim = "fim";
    public const string Competencia = "competencia";
}
```
- Substituir todas as ocorrências de `form.Files.GetFile("arquivo")` por `form.Files.GetFile(F.Arquivo)` etc.

**Arquivos:** `AdminEndpoints.cs`

**Verificação:** Grep por strings literais de form fields → zero ocorrências fora da classe F.

### 1.4 Antiforgery centralizado

**Problema:** Mesmo try/catch de antiforgery duplicado 8+ vezes.

**Implementação:**
```csharp
private static async Task<IResult?> ValidarAntiforgery(IAntiforgery af, HttpContext ctx)
{
    try { await af.ValidateRequestAsync(ctx); return null; }
    catch (AntiforgeryValidationException)
    { return Results.Json(new { erro = "Token antiforgery ausente ou inválido." }, statusCode: 400); }
}
```
- Em cada endpoint: `if (await ValidarAntiforgery(af, ctx) is { } err) return err;`
- Remover os 8 try/catch blocks duplicados

**Arquivos:** `AdminEndpoints.cs`, `PainelEndpoints.cs`

**Verificação:** Grep por `AntiforgeryValidationException` → apenas 1 ocorrência (no helper).

### 1.5 Competency lookup helper

**Problema:** `competenciaId is null ? AtivaAsync() : PorIdAsync(competenciaId.Value)` duplicado 4×.

**Implementação:**
```csharp
// HeStore.cs
public Task<Competencia?> ResolverAsync(int? id)
    => id is null ? AtivaAsync() : PorIdAsync(id.Value);
```
- Substituir nos 4 endpoints

**Arquivos:** `HeStore.cs`, `PainelEndpoints.cs`, `AdminEndpoints.cs`

### 1.6 Enum para tipos de divergência

**Problema:** Indices 0-4 hardcoded sem semântica.

**Implementação:**
```csharp
// Modelos.cs ou novo arquivo DivergenciaTipo.cs
public enum DivergenciaTipo
{
    ExtraAcima2h = 0,
    Intrajornada = 1,
    Dias7SemFolga = 2,
    Interjornada = 3,
    BatidasIncluidas = 4
}
```
- Substituir em `MontarDivergenciaPayload` e no frontend (`painel.js`)

**Arquivos:** `PainelEndpoints.cs`, `Modelos.cs`, `painel.js`

### 1.7 Enforçar ExporErros=false em produção

**Problema:** Se `Diagnostico:ExporErros=true` vazar para prod, stack traces expostos.

**Implementação:**
- No `Program.cs`, após `builder.Build()`:
```csharp
if (!app.Environment.IsDevelopment()
    && app.Configuration.GetValue("Diagnostico:ExporErros", false))
{
    app.Logger.LogWarning("Diagnostico:ExporErros está ativo em produção — forçando desativação");
    // Override via in-memory provider ou simplesmente ignorar o flag
}
```
- Nos endpoints que checam esse flag: adicionar guard `&& app.Environment.IsDevelopment()`

**Verificação:** Em produção, forçar erro → resposta genérica sem stack trace.

---

## Fase 2 — LGPD & Compliance (~3 semanas)

### 2.1 API de exportação de dados pessoais

**Endpoint:** `GET /api/admin/dados/exportar?sam={samAccountName}` (Auditor-only)

**Response:** JSON com todos os dados pessoais do colaborador:
```json
{
  "pessoa": { "sam": "...", "displayName": "...", "sid": "..." },
  "vinculos": [{ "normNome": "...", "vinculadoPor": "...", "vinculadoEm": "..." }],
  "lancamentos": [{ "competencia": "...", "chapa": "...", "data": "...", "minutos": 0 }],
  "divergencias": [{ "competencia": "...", "chapa": "...", "tipo": "...", "data": "..." }],
  "eventosAcesso": [{ "utc": "...", "tipo": "...", "pagina": "..." }],
  "auditoria": [{ "utc": "...", "acao": "..." }]
}
```
- `Content-Disposition: attachment; filename="dados-pessoais-{sam}.json"`
- Logar exportação em AuditoriaAdmin

### 2.2 API de anonimização

**Endpoint:** `POST /api/admin/dados/anonimizar` (Auditor-only, body: `{ "sam": "...", "motivo": "..." }`)

**Comportamento:**
- Substituir Nome/DisplayName por hash SHA256 truncado (ex: `ANON-a3f2b1`)
- Zerar campos textuais (Funcao → "", Horario → "")
- Manter dados agregados (minutos, datas) para estatísticas
- Remover Vinculo associado ao SID
- Logar operação com motivo em AuditoriaAdmin
- Retornar contagem de registros anonimizados

### 2.3 Política de retenção automática

**Config:** `LGPD:RetencaoDias` (default 365)

**Implementação:**
- `RetencaoHostedService : BackgroundService` (similar a BackupAgendado)
- Executa diariamente às 03:00 UTC
- Deleta `EventoAcesso` e `AuditoriaAdmin` onde `Utc < DateTime.UtcNow.AddDays(-dias)`
- Loga: "Purge LGPD: {N} eventos removidos, retenção {dias} dias"

### 2.4 Documentação legal

- `docs/PRIVACY.md` — Política de privacidade (dados coletados, finalidade, retenção, direitos do titular)
- `docs/DPA.md` — Data Processing Agreement template (controlador vs. operador)
- `SECURITY.md` — Política de segurança + contato para vulnerabilidades
- `/.well-known/security.txt` — Endpoint estático com contato

### 2.5 Sanitização de PII em logs

- Wrapper de logging que mascara DisplayName em logs estruturados
- `EventoAcesso`: manter SAM (necessário para audit trail), mas hash no DisplayName após período de retenção
- Configurar Serilog destructuring para mascarar campos sensíveis

---

## Fase 3 — API & Arquitetura (~3 semanas)

### 3.1 Response DTOs tipados

Criar records para cada response:
- `MeResponse`, `CompetenciaListResponse`, `DadosResponse`, `DivergenciaResponse`
- `ImportResult` (já existe, expandir)
- `RelatorioResponse`, `EvolucaoResponse`

### 3.2 OpenAPI/Swagger

- Adicionar `Swashbuckle.AspNetCore` ou `NSwag`
- Documentar todos os endpoints com `[ProducesResponseType]` / `.Produces<T>()`
- Swagger UI em `/swagger` (apenas em Development ou com flag)

### 3.3 URL versioning

- Prefixo `/api/v1/` em todos os endpoints
- Manter `/api/` como alias para v1 (retrocompatível)
- Group routes via `MapGroup("/api/v1")`

### 3.4 Error response padronizado

- RFC 7807 Problem Details para todos os erros
- `ProblemDetailsService` do ASP.NET Core 10
- Códigos de erro documentados (ex: `HE-001: Competência não encontrada`)

### 3.5 Split de endpoint files

```
Api/
  Endpoints/
    CompetenciaEndpoints.cs    (~80 linhas)
    ImportEndpoints.cs         (~200 linhas)
    VinculoEndpoints.cs        (~80 linhas)
    RelatorioEndpoints.cs      (~100 linhas)
    BackupEndpoints.cs         (~40 linhas)
    DivergenciaEndpoints.cs    (~80 linhas)
```

### 3.6 Cultura configurável

- `App:Culture` (default "pt-BR") → `CultureInfo` injetado nos importadores
- Nomes de meses no DivergenciaImportador via CultureInfo em vez de array hardcoded

---

## Fase 4 — Multi-tenancy & Auth (~4 semanas)

### 4.1 TenantId em todas as entidades

- Campo `TenantId` (GUID) em: `Competencia`, `Secao`, `Lancamento`, `FolhaCompetencia`, `FolhaLancamento`, `DivergenciaCompetencia`, `DivergenciaLancamento`, `Vinculo`, `EventoAcesso`, `AuditoriaAdmin`
- Filtro global EF Core: `.HasQueryFilter(e => e.TenantId == currentTenant.Id)`
- Migration com valor default para dados existentes (tenant CHS)

### 4.2 Tenant resolution middleware

- Header `X-Tenant-Id` ou subdomain (`{tenant}.horas-extras.com.br`)
- `ITenantContext` scoped com `TenantId` e `TenantConfig`
- Fallback para tenant default (CHS) em deployments single-tenant

### 4.3 Auth provider abstraction

```csharp
public interface IAuthProvider
{
    Task<AuthResult> AuthenticateAsync(string username, string password);
    Task<bool> IsInGroupAsync(string userSid, string groupName);
    Task<UserInfo?> SearchAsync(string query);
}
```
- `LdapAuthProvider` (atual, refatorado)
- `OidcAuthProvider` (Azure AD, Google Workspace)
- Config por tenant: `Tenants:{id}:Auth:Provider`

### 4.4 PostgreSQL como provider alternativo

- Abstrair connection string por tenant
- EF Core migration para PostgreSQL (Npgsql)
- SQLite mantido para desenvolvimento e small deployments
- Config: `Database:Provider` = `Sqlite` | `PostgreSQL`

---

## Fase 5 — Produto & Mercado (~4 semanas)

### 5.1 Frontend moderno — mobile-first + PWA

- Migrar `painel.js` monolítico para Vue 3 + TypeScript
- Build pipeline (Vite)
- **Design mobile-first**: todas as telas projetadas para 360px primeiro, expandindo para tablet (768px) e desktop (1200px+)
- Componentes: `PainelGestor`, `PainelDivergencias`, `AdminImport`, `AdminVinculos`
- **PWA instalável**: `manifest.json`, service worker com cache offline dos assets, ícones para homescreen
- Tabelas responsivas: cards empilhados em mobile, tabela em desktop
- Gráficos responsivos (redimensionamento automático)
- Touch-friendly: alvos de toque mínimo 44×44px, swipe para navegação entre abas
- Manter CSS existente como base (já funcional), refatorar para mobile-first

### 5.2 Visão colaborador

- Role `colaborador`: match automático `Texto.Norm(displayName)` → `Lancamento.Nome`
- Vê apenas suas próprias horas extras
- Log de acesso LGPD-compliant
- Design já validado (seções 1-3 aprovadas na sessão anterior)

### 5.3 API pública + webhooks

- Subset dos endpoints com autenticação via API key
- Webhooks para: import concluído, divergência detectada
- Rate limiting por API key

### 5.4 Case study CHS

- Documentar deployment no hospital como case study
- Métricas: tempo economizado, divergências detectadas, satisfação
- Landing page para prospecção

---

## Fora de escopo

- Mobile app nativo (PWA instalável cobre computer, tablet e smartphone)
- GPS/geolocalização (não se aplica ao modelo de negócio atual)
- Integração com ERPs específicos (fase pós-MVP, sob demanda)
- Biometria/reconhecimento facial (hardware-dependent)

---

## Critérios de aceite por fase

| Fase | Done quando... |
|------|----------------|
| 1 | Zero catch silencioso, uploads validados, build green, grep confirma zero magic strings |
| 2 | LGPD export + anonimização funcionais, purge automático rodando, docs legais commitados |
| 3 | Swagger UI funcional, DTOs em todos os endpoints, endpoints splitados, RFC 7807 |
| 4 | Tenant CHS isolado, login OIDC funcional, PostgreSQL rodando em dev |
| 5 | Frontend Vue buildando, PWA instalável, todas as telas funcionais em mobile/tablet/desktop, colaborador vendo próprias horas, API pública documentada |
