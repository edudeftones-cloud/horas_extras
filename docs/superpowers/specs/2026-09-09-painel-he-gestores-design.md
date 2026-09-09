# Design — Painel de Horas Extras com login AD e rastreabilidade de gestores

> **Status:** rascunho v3 — incorpora decisão de infraestrutura (Docker/EasyPanel) e troca da autenticação para login AD por formulário (LDAPS). Aguardando aprovação.
> **Data:** 2026-09-09
> **Projeto:** `horas_extras` — transformar um painel HTML estático de horas extras em site interno com autenticação por Active Directory e auditoria de acesso dos gestores.

## 0. Registro de decisões

**v2 (auditoria da agência)** — ver §16. Correções: métrica "acessou" com prova de servidor e heartbeat; matriz de status; vínculo por SID; modelo sem `PessoaGestor` reconstruída; importador tratando rodapé/siglas; segurança (CSRF prático, backup consistente, busca AD endurecida); fatos da planilha corrigidos (64 seções + rodapé TOTAL; 45 líderes).

**v3 (infraestrutura — 2026-09-09):** o cliente confirmou que **não há Windows Server no domínio disponível** — a hospedagem disponível é **Docker/EasyPanel (Linux)**, com **acesso ao AD `chs.local` via LDAPS (636)**. Decisões:
- Deploy: **1 contêiner** ASP.NET Core (Kestrel) atrás do proxy TLS do EasyPanel; SQLite em volume persistente.
- Autenticação: **login AD por formulário** (usuário do AD + senha) validado por **bind LDAPS**; sessão por cookie seguro. Substitui a abordagem de Windows Authentication/IIS (que exigia Windows Server no domínio). Rastreabilidade/escopo/importação/relatório **inalterados**.
- Papel auditor: associação a grupo AD resolvida via LDAP (na busca do usuário), com revalidação cacheada (fail-closed).
- Dev local: identidade fake (`Auth:DevLdap` só em Development, com teste de regressão p/ Production) para UI; testes de login usam LDAP fake.
- **Revalidação de segurança do delta v3 (agência):** aplicada — §5/§12 e plano Tasks 8/9/14 agora exigem bind-then-search, LDAPS fixo, filtro escapado, associação por CN, sessão com teto absoluto, `Secure` sempre, forwarded headers restritos, allowlist primeiro, backup com `Backup:Dir`/trilha e contêiner não-root.

## 1. Objetivo e problema de negócio

A organização registra alto volume de horas extras (competência atual: 3.327 lançamentos, 1.297 colaboradores) e suspeita que **gestores não estão acessando** o painel de acompanhamento. Hoje o painel é um **HTML estático autossuficiente** (dados embutidos, sem autenticação nem registro) gerado a partir de planilha Excel. Não há como provar quem acessou.

**Resultado desejado (MVP):**
1. Site interno com o mesmo painel, com **login AD** (usuário/senha do domínio).
2. Cada gestor **vê somente a sua área** (seções em que é nomeado como supervisor/gerente/diretor), com filtragem **no servidor**.
3. **Registro de auditoria** de acesso por gestor (quem, quando, o quê, tempo de sessão) que resista a contestação.
4. **Relatório para RH/auditoria**: por competência, gestores com nº acessos, último acesso, minutos e **quem não acessou**, separando "sem vínculo AD" de "não acessou".
5. **Importação de planilha** (.xlsx) por auditores (cria/atualiza a competência vigente).
6. **Comunicado aos gestores** (URL, finalidade, aviso de registro de uso — LGPD) antes do uso em cobrança.

**Decisões de negócio confirmadas (2026-09-09):** leitura passiva conta como acesso (heartbeat 60 s visível); relatório lista todos os líderes com coluna "nº de extras na área"; comunicado faz parte do MVP.

**Definição de pronto:** 100% das pessoas-líder da competência com status determinável; todo gestor recebe só dados do seu escopo (verificado por matriz de teste); nenhuma ação de admin sem trilha.

## 2. Contexto verificado

### 2.1 Painel atual
- `Painel_Horas_Extras_20-08-26_ate_07-09-2026.html` (405 linhas, ~295 KB; HTML+CSS+JS inline). `DATA.collabs` = `[chapa,nome,supervisor,gerencia,diretoria]`; `DATA.rows` = `[idx,'dd/mm',dia da semana,minutos]`. Front reaproveitado: KPIs, rankings com drill-down, filtros em cascata, evolução diária, tabela paginada, detalhamento por colaborador. Hierarquia exibida `Diretoria → Gerência → Supervisão` por **nome de pessoa-líder**.

### 2.2 Planilha-fonte (validada)
- `EXTRAS` (3.327 × 9): `CHAPA, NOME, FUNCAO, DESCRICAO SEÇÃO, SUPERVISOR, GERENCIA, DIRETORIA, DATA (dd/mm/aaaa), EXTRAEXECUTADO (HH:MM)`. Tudo texto (CHAPA 6 dígitos zero-à-esquerda), sem acentos, sem dia da semana. Dados limpos: 1.297 CHAPAs, 0 multi-seção, 0 (chapa,dia) duplicado, 0 colisão de `NormNome`, cadeia 100% consistente.
- `GESTORES POR SEÇÃO` (65 linhas de dados): **64 seções** + rodapé `TOTAL` (cadeia vazia). 45 líderes; 22 acumulam níveis. `Nº DE EXTRAS`/`TIPO DE CORRESPONDÊNCIA` ignorados (snapshots inconsistentes; há casos "sigla divergente"). **Cadeia do mapa é a autoridade.**

### 2.3 Ambiente (v3)
- AD **on-premises** `chs.local` (netbios `CHS`); máquinas dos usuários no domínio; **não há Windows Server web disponível**.
- Hospedagem: **Docker/EasyPanel (Linux)** com acesso ao DC por **LDAPS 636**.
- .NET 10 LTS, ASP.NET Core em Kestrel atrás de proxy TLS; SQLite em volume.
- Dev local: Windows + .NET SDK 10; identidade fake para UI; login real testado com LDAP fake (sem depender de DC em CI).

## 3. Abordagem escolhida

**ASP.NET Core (.NET 10 LTS) em contêiner Linux (Kestrel)** + **login AD por formulário validado por bind LDAPS** + sessão por cookie seguro. Front SPA reaproveitado; API JSON filtrada por escopo; **SQLite**; telas admin (login, importar, vincular, relatório).

Biblioteca `.xlsx`: **ClosedXML (MIT)**. Acesso LDAP: **`System.DirectoryServices.Protocols`** (LdapConnection — multiplataforma, suportado no Linux/.NET).

## 4. Arquitetura

```
[Browser — gestor/auditor]          HTTPS (proxy EasyPanel)
        │
        ▼
[Contêiner: He.App (Kestrel, aspnet:10)]
   ├─ GET /login  → formulário (usuário AD + senha)
   │    └─ bind LDAPS em chs.local (636)  →  cookie de sessão (secure)
   ├─ wwwroot/painel.html|css|js   → SPA do painel (front atual)
   ├─ wwwroot/admin/*              → páginas admin
   ├─ /api/*                       → JSON (contratos §8)
   ├─ Escopo: sam → vínculo → NormNome → seções lideradas (server-side)
   ├─ Auditoria: eventos de acesso + trilha de admin (append-only)
   └─ SQLite (WAL) em volume /data
```

Princípios: DRY/YAGNI; app única em 1 contêiner; dados sensíveis só saem filtrados; rastreabilidade por **eventos de aplicação**; segredos via variáveis de ambiente (senha de conta de busca LDAP, chaves de proteção de dados nunca no código).

## 5. Atores, papéis e autorização

| Papel | O que vê/faz |
|---|---|
| `Gestor` | Painel só da própria área. Registrado em auditoria. |
| `Auditor` (admin) | Painel completo + admin (importar, vincular, relatório). |
| `Sem vínculo` | Tela "acesso não liberado" com **canal de recurso** (e-mail RH). |

- **Login:** formulário envia `usuário` (aceita `CHS\sam` ou `sam` ou `sam@chs.local`) e senha. **Bind primeiro** com as credenciais do usuário (via `sam@chs.local`), **depois** leitura de atributos (`sAMAccountName`, `objectSid`, `displayName`, `memberOf`) com conta de busca — sem oráculo de existência por tempo; senha errada e usuário inexistente seguem o mesmo caminho (401 genérico); **nunca** logar subcódigos LDAP (49/525/52e); filtro LDAP escapado e `sam` do claim vindo do atributo, nunca do input. **LDAPS 636 obrigatório** (`UseSsl` fixo; config insegura aborta o boot, nunca degrada para Basic em claro).
- **Papel auditor:** **uma única regra** de associação (parse de CN sobre `memberOf`, ex. `CN=Auditores_HE,OU=...`) usada pelo revalidador por request (cache curto, TTL ≤ 5 min) **fail-closed** (falha/timeout ⇒ não-auditor). `/api/me` calcula o papel pelo mesmo revalidador (não pelo claim). Bootstrap por lista em config (remover quando o grupo existir; nunca versionar).
- **Proteção de login:** trava por **usuário normalizado + IP** após 5 falhas/15 min (cache; inaplicável a `CHS\edu` vs `edu` como baldes separados); toda tentativa (sucesso/falha) vira evento de auditoria; mensagens genéricas; runbook p/ lockout de conta no próprio AD por falhas em lote.
- **Sessão:** cookie `SameSite=Lax`, `HttpOnly`, **`Secure` sempre** (app só existe atrás de TLS); `ExpireTimeSpan` 30 min de inatividade (sliding) **com teto absoluto de 8 h** (revalidação de principal no `OnValidatePrincipal`); logout explícito; Data Protection com anel de chaves persistido em volume (`/data/keys`).

## 6. Modelo de dados (SQLite)

Entidades EF:
- `Competencia` — `Id, Nome, PeriodoInicio, PeriodoFim, ImportadaEm, Ativa, UsuarioImportacao`. Índice único parcial `(Ativa) WHERE Ativa=1`; unique `(Nome, PeriodoInicio)`. **Refresh preserva `Id`**; `EventoAcesso`/`AuditoriaAdmin` `ON DELETE RESTRICT`.
- `Secao` — `Id, CompetenciaId, Descricao, NormDescricao, Supervisor, Gerencia, Diretoria, NormSupervisor, NormGerencia, NormDiretoria`; `UNIQUE (CompetenciaId, NormDescricao)`.
- `Lancamento` — `Id, CompetenciaId, SecaoId, Chapa(string), Nome, Funcao, Data(DateOnly), Minutos(int)`; índice `(CompetenciaId, SecaoId)`.
- `Vinculo` — `Id, ObjectSid(string, unique), SamAccountName, DisplayNameAD, NormNome(unique), VinculadoEm, VinculadoPor`. **Sem FK** para catálogo volátil; órfão mantido e reportado (relink na próxima importação).
- `EventoAcesso` — `Id, Utc, SamAccountName, DisplayName, Tipo(open|heartbeat|tab|filter|view|tentativa), CompetenciaId?, Pagina, Recorte`; índice `(CompetenciaId, SamAccountName, Utc)`.
- `AuditoriaAdmin` (append-only) — `Id, Utc, SamAccountName, Acao, Detalhe(JSON)`.
- `TentativaLogin` (opcional, p/ lockout) — cache em memória basta na v1 (single instance).

SQLite: pragmas por **connection string** (`Foreign Keys=True;Journal Mode=WAL;Busy Timeout=5000;Synchronous=Normal`) — aplicam a toda conexão do pool (não apenas a do boot). Volume ~ dezenas de MB/ano.

## 7. Regra de escopo

> Escopo = **união de seções em que a pessoa é nomeada** (Supervisor OU Gerencia OU Diretoria) na competência ativa. Não é "subárvore": o gestor vê exatamente as seções em que seu `NormNome` aparece.

- Visibilidade por `SecaoId` do **lançamento**. Dedupe `DISTINCT`.
- Invariante de importação: 1 chapa ↔ 1 seção (violação = erro reportado).
- Payload `/api/dados` filtrado **reindexa** `collabs`/`rows`; agrega minutos por (pessoa,dia); modelo guarda linhas originais.
- Auditor vê todas. Sem vínculo → 403 amigável sem dados. Cálculo sempre no servidor.

## 8. API (contratos principais)

| Endpoint | Método | Acesso | Descrição |
|---|---|---|---|
| `/api/login` | POST | anônimo | `{usuario, senha}` → 200 cookie de sessão + papel; 401 genérico; antiforgery. |
| `/api/logout` | POST | autenticado | Encerra sessão. |
| `/api/me` | GET | autenticado | `sam, displayName, papel(auditor/gestor/semVinculo), area, competencia ativa`. |
| `/api/dados` | GET | gestor/auditor | Payload da ativa filtrado por escopo (formato legado). **Servidor grava `open`** ao entregar 200 a gestor. `no-store`. |
| `/api/competencias` | GET | auditor | Lista de competências. |
| `/api/audit` | POST | autenticado | Eventos do SPA (`heartbeat/tab/filter/view`); servidor carimba identidade/UTC/competência ativa; throttle. |
| `/api/admin/import` | POST | auditor | Upload `.xlsx` → cria/refresh da competência (preserva Id); retorna resumo/erros/avisos/órfãos. |
| `/api/admin/pessoas` | GET | auditor | Pessoas-líder da competência (derivadas das `Secao`) com status de vínculo. |
| `/api/admin/ad/search` | GET `?q=` | auditor | Busca no AD (LDAP) — `q`≥3, Top-25, atributos mínimos, timeout; logada; rate-limit. |
| `/api/admin/vinculos` | POST/DELETE | auditor | Vincular/desvincular (SID ↔ NormNome), confirmação em homônimo. |
| `/api/admin/relatorio` | GET `?competenciaId=` | auditor | Relatório por gestor (§9); exportação `.xlsx` e CSV. |

Autorização: rotas exigem autenticação; `/api/admin/*` exige policy `Auditor` (handler LDAP fail-closed). Mutações: antiforgery + checagem de origem (§12).

## 9. Auditoria e relatório (semântica)

- **Eventos:** `open` (prova de servidor ao entregar `/api/dados` a gestor); beacon `heartbeat` (60 s visível), `tab`, `filter`, `view`; `pagehide` via `sendBeacon`; `tentativa` (403/sem vínculo/falha conhecida).
- **Sessão:** eventos do mesmo usuário com gap ≤ 20 min; duração ≈ último−primeiro; **cap 4 h/sessão**; sessões que atravessam ativação de competência são fatiadas.
- **Atribuição:** evento carimbado com a competência ativa no momento; relatório de X = eventos com `CompetenciaId=X`; cabeçalho mostra janela de disponibilidade (importada em vs. período); eventos sem competência listados à parte.
- **Status (matriz — só o 2 é "cobrável"):**
  1. `Acessou` — sessão com `open` + ≥1 `heartbeat`/interação na sessão.
  2. `Não acessou` — tinha vínculo e janela; não atingiu o critério.
  3. `Sem vínculo AD` — líder não vinculado (responsabilidade de RH).
  4. `Nome não localizado no AD` — busca não achou displayName (plano B: lote da TI).
  5. `Tentou sem sucesso` — há `tentativa` no período.
- **Relatório (linhas = pessoas-líder derivadas das `Secao`):** `pessoa, níveis, nº seções/área, nº extras na área, vínculo(sam), sessões, eventos, duração, primeiro/último acesso, status`. Ordem: status 2/5 primeiro. Legenda + exportação `.xlsx`/CSV.

## 10. Front (adaptação mínima)

- `painel.html|css|js` em `wwwroot` (extraído do HTML atual; funções/ids preservados). `painel.js`: verifica `/api/me` (401 → vai p/ `/login.html`; `semVinculo` → `/sem-acesso.html`); carrega `/api/dados` montando `C`/`R`; beacons (`heartbeat` via `setInterval` visível; `tab`/`filter`/`view` nas ações; `pagehide`). Não registrar em `render()`.
- `login.html` (form, envia antiforgery; erros genéricos; senha via campo `password`; sem store de credenciais). `sem-acesso.html` (canal de recurso). Admin: `import.html`, `gestores.html`, `relatorio.html` reusando o CSS do painel.
- Auditor vê links de administração; usuário autenticado vê identidade + botão Sair.

## 11. Importação (regras)

1. `.xlsx` via **ClosedXML**; exigir 2 abas e cabeçalhos exatos (listar ausências).
2. `CHAPA` como string (zero à esquerda). `DATA`: texto `dd/mm/aaaa` ou data real (parse pt-BR); dia da semana derivado.
3. `EXTRAEXECUTADO`: `HH:MM` ou número; `minutos=H*60+M`; ≤0/MM>59 = erro de linha.
4. Mapa: ignorar rodapé `TOTAL` (cadeia vazia); não hardcodar contagem; casar seção em 3 passadas (`NormDescricao` → sigla com aviso → criação com cadeia da linha + aviso). Nunca fallback silencioso.
5. Invariantes reportadas: chapa multi-seção; nome divergente por chapa; (chapa,dia) duplicado; cadeia da linha ≠ mapa (mapa é a autoridade); data fora do período = aviso.
6. Duplicidade `(Nome, PeriodoInicio)` = **refresh em transação preservando `Id`**. `Nº DE EXTRAS`/`TIPO` ignorados.
7. Pós-import: relink por `NormNome`; órfãos mantidos e reportados; catálogo derivado das `Secao`.
8. Resumo: válidas/inválidas + amostra; seções criadas; líderes novos/sumidos (alerta de quase-igual, distância ≤ 2).

## 12. Segurança

- **Credenciais:** nunca armazenadas; **LDAPS 636 obrigatório** (`UseSsl` fixo; config insegura aborta o boot); conta de busca com privilégio mínimo (subárvore de usuários); senha por variável de ambiente; **bind-then-search** e subcódigos LDAP nunca logados (§5). Lockout por falhas; log de tentativas; mensagens genéricas.
- **RBAC auditor:** associação a grupo por parse de CN (`memberOf`), regra única, revalidada por request (cache ≤ 5 min) **fail-closed**; bootstrap por config (não versionar); logar auditor por config.
- **Transporte:** HTTPS obrigatório (proxy TLS do EasyPanel); cookies `Secure` sempre; HSTS se o proxy suportar.
- **Sessão/Data Protection:** anel de chaves persistido em volume (`/data/keys`); cookie assinado/criptografado, `SameSite=Lax`, `HttpOnly`; teto absoluto de 8 h + sliding 30 min (§5).
- **Proxy/forwarded headers:** `UseForwardedHeaders` com `KnownNetworks` restrito ao proxy (nunca confiar em `X-Forwarded-*` arbitrário — protege lockout/`RemoteIpAddress`/scheme); host-allowlist como **primeiro** middleware.
- **CSRF/antiforgery:** token via `GET /api/antiforgery` + header `X-XSRF-TOKEN`; checagem estrita de `Origin` em POST **rejeitando ausência e `Origin: null`**; CORS desligado; `AllowedHosts`.
- **Contêiner:** usuário **não-root**; volume `/data` restrito; CA raiz do DC montada + `VerifyServerCertificate` (sem CA ⇒ fail-closed); NTP do host em dia.
- **Vínculo por SID** (rename não quebra; reuso de chapa não herda escopo). Alerta se displayName divergir do AD.
- **Busca AD:** `q`≥3, Top-25, atributos mínimos, timeout, rate-limit, log de toda busca.
- **Cache:** `no-store` em `/api/dados` e admin.
- **SQLite/backup:** WAL via connection string; backup consistente por **`VACUUM INTO`** em `Backup:Dir` configurado (endpoint admin com trilha em `AuditoriaAdmin`); retenção definida + teste de restore; dados pessoais em repouso (volume criptografado se o host suportar).
- **LGPD/transparência:** finalidade declarada; minimização (recorte mínimo); comunicado formal aos gestores (registro de uso); validar base legal com DP/DPO.

## 13. Qualidade, testes e entrega

- Fixtures `.xlsx` (rodapé, sigla divergente, data/hora numérica, linha inválida) + contrato de `/api/dados`.
- Matriz de escopo (dir/ger/sup, acumulado, homônimo, chapa multi-seção, sem vínculo = 403).
- Sessão/status com séries sintéticas (gap, cap 4 h, meia-noite, multijanela, troca de competência).
- **Login:** LDAP fake (sucesso/falha/bloqueio) e TestServer (cookie de sessão, logout, 401 sem sessão, auditor por request fail-closed).
- Regressão: 0 divergência cadeia mapa×EXTRAS; 0 colisão `NormNome`.
- Metodologia: TDD, commits frequentes, `writing-plans`; **smoke test em contêiner** (subir, logar contra DC real de homologação, importar planilha, conferir relatório); guia de deploy Docker/EasyPanel.

## 14. Fora de escopo (MVP v1 — YAGNI)

- Notificações automáticas; navegação do gestor entre competências passadas; PWA/mobile dedicado; analytics avançado; multi-instância/scale-out (lockout/Data Protection desenhados para 1 réplica); gesto de "ciência/confirmei" (avaliar em v2); instrumentação de exportação `download`.

## 15. Questões em aberto (inputs de TI/negócio)

1. Grupo auditor real: `CHS\Auditores_HE` existe? Quem administra?
2. Conta de serviço de busca LDAP (`svc-painel-he`) com permissão mínima de leitura — quem cria/senha (env `Auth__Ldap__SearchPassword`).
3. FQDN/domínio público do app no EasyPanel e política de VPN/remoto (login por formulário funciona de qualquer lugar — ok).
4. Base DN/base de usuários (`OU`) p/ otimizar busca; grupos aninhados relevantes?
5. Endereço LDAPS do DC (ex.: `dc01.chs.local:636`) e se certificado AD é confiável no contêiner (pode exigir adicionar a CA raiz como volume).
6. Padrão do displayName no AD vs. planilha (acentos/ordem); campo estável (ex.: `employeeID`/chapa) para casar; plano B: lote de logins da TI.
7. Calendário operacional: quem importa/ativa a competência e quando.
8. Comunicado formal aos gestores + canal de dúvidas.
9. LGPD/retenção: prazos e base legal (DP/DPO).
10. Volume persistente e política de backup no EasyPanel (onde montar `/data`).

## 16. Anexo — auditoria (v2) + decisão v3

| Fonte | Verdicto | Correções absorvidas |
|---|---|---|
| Arquitetura | Aprovado com ressalvas | open server-side; ciclo de vida Vinculo; ClosedXML; invariante chapa↔seção; backup; .NET 10. |
| Identidade/Segurança | Aprovado com ressalvas | SID; colisão NormNome; auditor fail-closed; CSRF; busca AD endurecida; backup. |
| Dados/Importação | Precisa revisão | NormDescricao+índice; rodapé TOTAL/siglas; relatório por Secao; refresh preserva Id; heartbeat; pragmas/FK. |
| Produto | Precisa revisão | janela de disponibilidade; matriz de status; cadeia canônica do mapa; tentativas; trilha de admin; comunicado; critérios de aceite. |
| **v3 — infra (cliente)** | — | Hospedagem Docker/EasyPanel; **login AD por formulário (LDAPS)**; sem IIS/Windows Auth; sessão por cookie; auditor por `memberOf` revalidado fail-closed. |
| **v3 — revalidação de segurança (agência)** | Aprovado com ressalvas | A1 associação por CN (uma regra); A2 filtro LDAP escapado + sam do atributo; A3/A4 LDAPS fixo + bind-then-search (sem oráculo); A5 lockout normalizado + trilha de tentativas; A6/A7 sessão com teto absoluto 8 h + Secure sempre; A9 `/api/me` pelo revalidador; A13 forwarded headers restritos + allowlist primeiro; A14/15 exceção 49 vs 503; A16 pragmas na connection string; backup em `Backup:Dir` com trilha; contêiner não-root. |
