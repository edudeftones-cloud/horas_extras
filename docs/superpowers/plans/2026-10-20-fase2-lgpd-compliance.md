# Fase 2 — LGPD & Compliance

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Dar ao painel os mecanismos que a LGPD exige do operador de dados pessoais — direito de acesso (export), direito ao esquecimento (anonimização), limitação de retenção (purge automático), transparência (documentação legal) e minimização em logs. Sem isso o produto não pode ser vendido a terceiros nem usado em cobrança disciplinar com segurança jurídica.

**Architecture:** Dois endpoints admin novos em um arquivo de endpoints próprio (`DadosPessoaisEndpoints.cs`, para não engordar `AdminEndpoints.cs`, que a Fase 3 vai splitar), um `BackgroundService` de purge espelhando `BackupAgendado`, e um enricher/destructuring policy do Serilog para mascarar PII. Nenhuma mudança de schema: as entidades já têm tudo que o export precisa, e a anonimização sobrescreve campos textuais existentes.

**Tech Stack:** ASP.NET Core 10 minimal API, EF Core (SQLite), xUnit 2.9.3, Serilog 10 (já no projeto desde o fechamento das lacunas da Fase 1)

**Spec de origem:** `docs/superpowers/specs/2026-10-07-auditoria-comercial-design.md` seção "Fase 2 — LGPD & Compliance"

## Global Constraints

- .NET 10 (`net10.0`), C# 13
- **Zero mudança de schema de banco** — anonimização sobrescreve colunas existentes, não adiciona
- Endpoints novos são **Auditor-only** (policy `"Auditor"`, igual aos demais `/api/admin/*`)
- Toda operação sobre dado pessoal grava `AuditoriaAdmin` (trilha é requisito legal, não conveniência)
- Antiforgery nos POST (usar o helper `ValidarAntiforgery` já existente)
- Testes em `tests/He.App.Tests/` com xUnit; validação sempre via Docker (host sem .NET SDK)
- Encoding: UTF-8 sem BOM
- Manter padrão existente: `internal` para testáveis, `InternalsVisibleTo("He.App.Tests")`
- Respostas de dado pessoal: `Cache-Control: no-store` (padrão já aplicado nas respostas de dados)

## Entidades que guardam dado pessoal (levantado no código, 2026-10-20)

| Entidade | Campos pessoais | Export | Anonimizar |
|---|---|---|---|
| `Vinculo` | `ObjectSid`, `SamAccountName`, `DisplayNameAD`, `NormNome` | sim | remover a linha |
| `Lancamento` | `Chapa`, `Nome`, `Funcao` | sim | `Nome`/`Funcao` → vazio; manter `Minutos`/`Data` |
| `FolhaLancamento` | `Chapa`, `Nome`, `Funcao`, `Secao` | sim | idem; manter `Horas`/`Valor` |
| `DivergenciaLancamento` | `Chapa`, `Nome`, `Funcao`, `Horario` | sim | idem; manter tipo/data |
| `EventoAcesso` | `SamAccountName`, `DisplayName` | sim | `DisplayName` → hash; manter `SamAccountName` (trilha) |
| `AuditoriaAdmin` | `SamAccountName`, `Detalhe` | sim | manter (trilha de auditoria é exceção legítima) |

**Chave de correlação:** o `sam` resolve para `Vinculo.NormNome`, e é esse `NormNome` que casa com `Lancamento.Nome` normalizado (`Texto.Norm`). Colaborador sem vínculo AD só é alcançável por `chapa` — o endpoint deve aceitar `?sam=` **ou** `?chapa=` e o plano cobre os dois.

---

### Task 1: Endpoint de exportação de dados pessoais (spec 2.1)

**Files:**
- Create: `src/He.App/Api/DadosPessoaisEndpoints.cs`
- Modify: `src/He.App/Program.cs` (registrar o grupo de rotas)
- Create: `tests/He.App.Tests/Api/DadosPessoaisApiTests.cs`

**Interfaces:**
- Consumes: `HeStore`, `AppDbContext`, `ICurrentUser`, `IAntiforgery`
- Produces: `GET /api/admin/dados/exportar?sam={sam}` (ou `?chapa={chapa}`) → JSON com `Content-Disposition: attachment; filename="dados-pessoais-{sam}.json"`

- [ ] **Step 1: Criar o arquivo de endpoints e o shape da resposta**

Seguir o payload da spec 2.1 exatamente: objeto raiz com `pessoa`, `vinculos`, `lancamentos`, `divergencias`, `eventosAcesso`, `auditoria`. Usar records `internal sealed` para cada bloco (a Fase 3 vai padronizar DTOs; já nascer tipado evita retrabalho).

- [ ] **Step 2: Resolver o titular a partir de `sam` ou `chapa`**

Exatamente um dos dois é obrigatório; os dois juntos ou nenhum → 400 com mensagem clara. Resolver via `Vinculo` quando vier `sam`; quando vier `chapa`, buscar direto nos lançamentos. Titular não encontrado → 404 (não 200 com payload vazio: confirma inexistência sem ambiguidade).

- [ ] **Step 3: Montar o export com todas as competências**

O export é o **histórico completo**, não só a competência ativa — direito de acesso cobre tudo que o controlador guarda. Agregar `Lancamento`, `FolhaLancamento` e `DivergenciaLancamento` de todas as competências, com o nome da competência em cada linha.

- [ ] **Step 4: Gravar a trilha e devolver o arquivo**

`AuditoriaAdmin` com `Acao = "lgpd-export"` e `Detalhe` contendo o alvo (sam/chapa) — **nunca** o conteúdo exportado. Resposta com `no-store`.

- [ ] **Step 5: Testes**

Cobrir: (a) export por `sam` traz as 6 seções preenchidas; (b) export por `chapa` funciona sem vínculo AD; (c) `sam` e `chapa` juntos → 400; (d) nenhum dos dois → 400; (e) titular inexistente → 404; (f) gestor não-auditor → 403; (g) a chamada gravou `AuditoriaAdmin` com `Acao="lgpd-export"`; (h) header `Content-Disposition` presente.

**Verificação:** `GET /api/admin/dados/exportar?sam=<conhecido>` devolve 200 com as 6 chaves e baixa como arquivo; 403 para gestor comum.

---

### Task 2: Endpoint de anonimização (spec 2.2)

**Files:**
- Modify: `src/He.App/Api/DadosPessoaisEndpoints.cs`
- Create: `src/He.App/Services/AnonimizacaoService.cs`
- Modify: `src/He.App/Program.cs` (registrar o service)
- Modify: `tests/He.App.Tests/Api/DadosPessoaisApiTests.cs`
- Create: `tests/He.App.Tests/Services/AnonimizacaoServiceTests.cs`

**Interfaces:**
- Consumes: `AppDbContext`, `ILogger<AnonimizacaoService>`
- Produces: `POST /api/admin/dados/anonimizar` body `{ "sam": "...", "chapa": "...", "motivo": "..." }` → `{ "anonimizados": { "lancamentos": N, "folha": N, "divergencias": N, "eventos": N, "vinculos": N } }`

- [ ] **Step 1: Pseudônimo estável**

`ANON-` + primeiros 6 hex do SHA256 de (`chapa` + salt de configuração `Lgpd:HashSalt`). Estável para a mesma chapa — mantém as linhas agregáveis entre si — e **não reversível** sem o salt. Salt ausente em Production → falhar o startup (sem salt, o hash de uma chapa de 6 dígitos quebra por força bruta em segundos; é pseudonimização de fachada).

- [ ] **Step 2: Implementar a anonimização em transação única**

Uma transação para tudo: anonimização parcial deixa o registro num estado pior que o original (parte identificável, parte não, sem rastro de qual). Aplicar a tabela da seção "Entidades" acima. `motivo` é obrigatório (não-vazio) — é o que justifica a operação numa eventual fiscalização.

- [ ] **Step 3: Endpoint + trilha**

Antiforgery obrigatório. `AuditoriaAdmin` com `Acao = "lgpd-anonimizar"` e `Detalhe` = pseudônimo + motivo + contagens. **Nunca** gravar o nome original no `Detalhe` — seria anular a anonimização dentro da própria trilha.

- [ ] **Step 4: Testes**

Cobrir: (a) nome/função zerados e `Minutos`/`Valor` preservados; (b) `Vinculo` removido; (c) `EventoAcesso.DisplayName` virou hash e `SamAccountName` ficou; (d) `AuditoriaAdmin` preservada; (e) pseudônimo estável entre duas chamadas; (f) `motivo` vazio → 400; (g) sem antiforgery → 400; (h) gestor não-auditor → 403; (i) **idempotência** — anonimizar duas vezes não quebra nem duplica; (j) titular inexistente → 404.

**Verificação:** anonimizar um colaborador de teste, depois exportá-lo e conferir que nenhum campo textual identifica a pessoa, mas os totais de horas da seção não mudaram.

---

### Task 3: Política de retenção automática (spec 2.3)

**Files:**
- Create: `src/He.App/Services/RetencaoService.cs`
- Create: `src/He.App/Services/RetencaoAgendada.cs`
- Modify: `src/He.App/Program.cs` (`AddScoped` + `AddHostedService`)
- Modify: `src/He.App/appsettings.json` (`Lgpd:RetencaoDias` default 365)
- Create: `tests/He.App.Tests/Services/RetencaoServiceTests.cs`

**Interfaces:**
- Consumes: `AppDbContext`, `IConfiguration`, `IServiceScopeFactory`, `ILogger<>`
- Produces: purge diário de `EventoAcesso` e `AuditoriaAdmin` com `Utc < UtcNow - RetencaoDias`

- [ ] **Step 1: `RetencaoService` com a lógica pura e testável**

Método `Task<(int eventos, int auditoria)> PurgarAsync(int dias, CancellationToken ct)`. Usar `ExecuteDeleteAsync` (EF Core 10) — purge de milhares de linhas não deve materializar entidades. Guard: `dias < 1` → lançar (`ArgumentOutOfRangeException`), para que configuração errada não vire "apagar tudo".

- [ ] **Step 2: `RetencaoAgendada : BackgroundService`**

Espelhar `BackupAgendado` (mesmo tratamento de `OperationCanceledException`, mesmo `CreateScope` por iteração, mesmo `LogError` sem derrubar o host). A spec pede 03:00 UTC: calcular o delay até o próximo 03:00 UTC em vez de intervalo fixo, senão o horário deriva a cada restart.

- [ ] **Step 3: Log da operação**

`log.LogInformation("Purge LGPD: {Eventos} eventos e {Auditoria} registros de auditoria removidos, retenção {Dias} dias", ...)` — exatamente o formato que a spec pede.

- [ ] **Step 4: Testes**

Cobrir: (a) remove o que está além do prazo e preserva o que está dentro; (b) `dias` inválido lança; (c) base vazia → `(0, 0)` sem erro; (d) cálculo do próximo 03:00 UTC correto para horário antes e depois das 03:00 (testar a função pura, não o `BackgroundService`).

**Verificação:** semear eventos com `Utc` antigo, rodar `PurgarAsync(365)`, conferir contagens e a linha de log.

---

### Task 4: Documentação legal (spec 2.4)

**Files:**
- Create: `docs/PRIVACY.md`
- Create: `docs/DPA.md`
- Create: `SECURITY.md`
- Create: `src/He.App/wwwroot/.well-known/security.txt`
- Modify: `src/He.App/Program.cs` (servir `.well-known` como estático, sem exigir autenticação)

> **BLOQUEIO DE NEGÓCIO:** `PRIVACY.md` e `DPA.md` dependem de decisões que só o cliente/DPO responde — quem é controlador vs. operador, base legal do tratamento, prazo de retenção contratado, contato do DPO, política de subprocessadores. Escrever com `<<PENDENTE: ...>>` em cada lacuna e **não inventar**. Documento legal com dado errado é pior que documento ausente. Os itens correspondentes do `checklist-go-live.md` §6 (spec §15.9) cobrem a coleta dessas respostas.

- [ ] **Step 1: `PRIVACY.md`** — dados coletados (derivar da tabela de entidades acima, que é verificável no código), finalidade, retenção (`Lgpd:RetencaoDias`), direitos do titular e como exercê-los (apontando para os endpoints da Task 1 e 2). Marcar base legal e controlador como pendentes.

- [ ] **Step 2: `DPA.md`** — template controlador/operador com as cláusulas usuais; todo campo de parte, prazo e foro como pendente.

- [ ] **Step 3: `SECURITY.md`** — versões suportadas, como reportar vulnerabilidade, SLA de resposta. Contato pendente.

- [ ] **Step 4: `security.txt`** — formato RFC 9116 (`Contact:`, `Expires:`, `Preferred-Languages:`). Precisa responder sem autenticação: conferir que o fallback de autorização (`o.FallbackPolicy = o.DefaultPolicy` no `Program.cs`) não bloqueia `/.well-known/*`, e abrir exceção explícita se bloquear.

**Verificação:** `GET /.well-known/security.txt` responde 200 **sem** cookie de sessão; os 3 `.md` existem e nenhum `<<PENDENTE>>` passou batido como se fosse fato.

---

### Task 5: Sanitização de PII em logs (spec 2.5)

**Files:**
- Create: `src/He.App/Observabilidade/PiiDestructuringPolicy.cs`
- Modify: `src/He.App/Program.cs` (registrar a policy no `UseSerilog`)
- Create: `tests/He.App.Tests/Observabilidade/PiiDestructuringPolicyTests.cs`

**Interfaces:**
- Consumes: `Serilog.Core.IDestructuringPolicy`
- Produces: entidades com PII logadas com campos mascarados

- [ ] **Step 1: Auditar o que hoje vaza**

Antes de escrever a policy, levantar os call sites: `grep -rn "LogInformation\|LogWarning\|LogError" src/He.App` e marcar os que passam `Nome`, `DisplayName`, `Chapa` ou entidade inteira. **Essa auditoria é a entrega real da task** — a policy só protege o que ela mapear. Registrar a lista no ledder antes de seguir.

- [ ] **Step 2: Implementar a policy**

Mascarar `Nome`, `DisplayNameAD`, `DisplayName`, `Funcao` nas entidades da tabela acima. Manter `SamAccountName` e `Chapa` legíveis: são necessários para correlacionar incidente e já constam da trilha de auditoria por exigência legal. Mascarar identificador de correlação tornaria o log inútil sem ganho real de privacidade.

- [ ] **Step 3: Corrigir os call sites achados no Step 1**

Trocar entidade inteira por campos explícitos onde a policy não alcança (string já interpolada no template não passa por destructuring — `LogInformation($"...{nome}")` vaza e a policy não vê).

- [ ] **Step 4: Testes**

Cobrir: (a) entidade logada sai com nome mascarado e sam legível; (b) campo não mapeado não é alterado; (c) `null` não quebra a policy.

**Verificação:** subir o container, provocar erro de import, e conferir que o arquivo em `/data/logs/` tem o stack trace completo e **nenhum** nome de colaborador.

---

## Critério de aceite da fase (da spec)

> LGPD export + anonimização funcionais, purge automático rodando, docs legais commitados

Concretamente, antes de considerar a Fase 2 fechada:

- [ ] Export devolve as 6 seções e baixa como arquivo; anonimização é idempotente e preserva agregados
- [ ] Purge rodou ao menos uma vez em container e logou as contagens
- [ ] `/.well-known/security.txt` responde sem autenticação
- [ ] Nenhum `<<PENDENTE>>` tratado como resolvido; os pendentes de negócio estão refletidos no `checklist-go-live.md`
- [ ] Build de produção via Docker limpo (0 warnings) e suíte verde
- [ ] Revisão adversarial do diff completo da fase com veredito APPROVE

## Fora de escopo desta fase

- Portal de autoatendimento do titular (requer visão colaborador — Fase 5.2)
- Criptografia em repouso do SQLite (decisão de infra, não de aplicação)
- Multi-tenancy no isolamento de dados pessoais (Fase 4.1)
- Consentimento granular (o tratamento aqui é por obrigação legal/contrato de trabalho, não consentimento)
