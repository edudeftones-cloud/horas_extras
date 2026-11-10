# Correções da revisão da Agency (P1/P2) — design

> **Status:** aguardando aprovação do operador · **Data:** 10/11/2026 · **Base:** branch `fix/p0-config-retencao-devldap` (commit `6954dd1`, sobre `e7bb9a3` = produção)
> **Origem:** revisão de 7 lentes (identidade, AppSec, LGPD, arquitetura, banco, SRE, testes). Relatório consolidado e relatórios por lente ficaram no scratchpad da sessão de 10/11; os IDs abaixo (ARQ-02, LGPD-03…) referem-se a eles. Este documento é autossuficiente: o builder não precisa dos relatórios.

## 1. Por quê

O painel está em produção com dados de RH (LGPD). A revisão confirmou no código defeitos que fazem **um número sair errado**, **um gestor ver área que não é dele**, **a LGPD prometida nos documentos não ser cumprida** e **o sistema falhar sem ninguém perceber**. O P0 (config da retenção, DevLdap fora do publish, horas em dobro por linha repetida) já está no commit `6954dd1`. Este design cobre o restante que é corrigível em código, em lotes independentes.

## 2. Critério de sucesso

- Cada lote entra com testes que falham antes e passam depois (TDD), suíte inteira verde via Docker (`mcr.microsoft.com/dotnet/sdk:10.0`; o host não tem SDK).
- Nenhuma mudança altera o escopo legítimo de quem já tem acesso hoje (gestor continua vendo exatamente o que via, salvo os vazamentos corrigidos).
- Nenhuma importação real hoje válida passa a ser recusada. Referência: `referencias/EXTRAS_COM_GESTORES.xlsx` (3.327 linhas, 0 duplicatas, 0 durações decimais em texto), `referencias/REL HORAS EXTRAS - GESTOR 0x-2026.xlsx`, `referencias/Gestores/BASE_GESTOR_ATUALIZADA_10.2026.xlsx` — rodar o importador nessas planilhas como teste de regressão **manual** no laboratório Docker antes do merge. `referencias/` não é versionado (contém dado pessoal real) e **não** entra no CI; os testes automatizados usam `XlsxBuilder` reproduzindo os formatos medidos.
- Validação no laboratório Docker local (espelho da produção) antes de qualquer deploy. Deploy só com OK do operador.

## 3. Anti-objetivos (falha mesmo que "funcione")

- Bloquear o fechamento mensal por regra nova que dispara em dado real legítimo.
- Trocar o modelo de escopo inteiro para matrícula (o mapa da planilha só tem nomes; mudança grande, fora deste trabalho).
- Introduzir dependência de infraestrutura nova (S3, Prometheus, Sentry, outro banco). O hospital não tem armazenamento fora do servidor além do RM TOTVS.
- Tirar o app da rotação quando só o AD está fora (gestores logados continuam usando).

## 4. Lotes

Ordem = ordem de execução. Cada lote é um commit (ou poucos) na mesma branch, revisado antes do próximo.

### Lote 1 — Escopo e identidade
1. **Homônimos (ARQ-04, IAM-01).** Ao importar a BASE do RH (`BaseGestorImportador`) e o mapa de gestores (`PlanilhaImportador`), detectar nome normalizado igual com matrículas diferentes (na BASE) e emitir **aviso** explícito ("nome X com 2 matrículas: …final 82 GERENTE…, …final 78 SUPERVISOR…; confirme se é a mesma pessoa"). **Não bloquear** — caso real confirmado pelo operador: o gerente da GEOP aparece com duas matrículas porque assumiu interinamente a Supervisão de Almoxarifado (vaga sem titular); é a mesma pessoa, e a seção do segundo cargo é subordinada à GEOP. Acúmulo interino é legítimo e recorrente em hospital.
   No vínculo de conta AD por sugestão automática "exato" (`AcessosEndpoints`, vínculo em lote), marcar o candidato homônimo como "requer confirmação" (não vincular em lote sem confirmação individual). *Decisão do builder:* forma exata do sinal na UI, desde que visível antes de confirmar.
2. **Nome vazio nunca concede escopo (ARQ-05).** `EscopoService.Calcular`/`SecoesDe` com `pessoaNorm` vazio retorna escopo vazio (fail-closed), independentemente da guarda na entrada.
3. **Exclusão manual de titular sobrevive à reimportação (IAM-02).** Titular excluído pelo admin continua excluído quando a BASE do RH é reimportada e ainda o lista; a prévia da importação mostra explicitamente "N titulares excluídos manualmente continuam excluídos". Reativação só por ação explícita do admin. *Verificar no código* como `Excluido` é tratado hoje em `AcessoStore`/import da BASE antes de implementar; se já persistir, só adicionar a informação na prévia + teste.

### Lote 2 — Corretude da importação
1. **Sigla ambígua (ARQ-02).** `PlanilhaImportador`: se a sigla casa com mais de uma seção do mapa, **não** casar por sigla; tratar como seção não encontrada (fluxo existente: usa a cadeia da própria linha + aviso), com aviso que cite a ambiguidade.
2. **Divergências na competência certa (ARQ-03).** No upload (`/api/admin/import` e `/import-unificado` em `AdminEndpoints.cs`): (a) se extras foi enviado no mesmo upload e falhou, não importar divergências (resultado `sucesso=false` com motivo); (b) se o período lido do arquivo de divergências não se sobrepõe ao período da competência ativa, recusar com motivo claro.
3. **Valor ilegível não vira zero (ARQ-08, TST-04).** `FolhaImportador` (`DecimalDe`/`ParseDecimal`): célula de valor/horas presente mas não interpretável → erro de linha (linha desprezada e listada em `Erros`), nunca 0 silencioso.
   **Formatos aceitos** (medidos nas 6 planilhas `REL HORAS EXTRAS - GESTOR 0x-2026.xlsx`; texto numérico real encontrado: `hh:mm` ~70 mil, só dígitos ~60 mil, `-` 1.215; o resto são células numéricas): célula numérica; célula vazia → 0; texto `-` ou `--` → 0; texto só com dígitos; `hh:mm` onde o campo é de horas; decimal pt-BR com vírgula, milhar com ponto, prefixo `R$` e espaços/NBSP opcionais (`R$ 1.234,56`). Qualquer outro texto → erro de linha. *Decisão do coordenador, a partir do dado medido.*
4. **Duração ambígua (ARQ-07).** `MinutosDeTexto` (extras): texto com vírgula/ponto decimal (ex.: "2,5") → erro de linha "formato de duração ambíguo; use hh:mm". Hoje vira 2h50. Dado real não tem esse formato.
5. **Normalização (ARQ-06, TST-05).** `Texto.Norm` trata NBSP (U+00A0) e tab como espaço. Chapa comparada sem zeros à esquerda nos cruzamentos entre extras, folha e divergências (reusar a mesma função `ChaveChapa` do P0, movida para `Texto`/domínio compartilhado). Valor gravado não muda.
6. **Excluir competência com divergências (DB-05).** `HeStore.ExcluirCompetenciaAsync` remove `DivergenciaCompetencias` (cascade remove os lançamentos) antes da competência.
7. **Teto da retenção.** `Lgpd:RetencaoDias` > 3650 → usa 365 com aviso (fecha a ressalva da revisão do P0).

### Lote 3 — LGPD
1. **Situação do titular (LGPD-03).** A BASE real traz "Ativo", "Férias", "Licença Mater." — licença-maternidade revela gravidez (dado de saúde, art. 5º II). Nenhuma regra usa `Situacao` (só exibição/export). Gravar só a categoria: `Ativo` quando o texto normalizado é "ATIVO", vazio quando a célula está vazia (sem dado não se inventa categoria), `Afastado` para qualquer outro valor. *Decisão do coordenador.* Avisos de importação não ecoam o texto original. Migração dos dados existentes: no startup, valores ≠ Ativo/Afastado são convertidos (idempotente).
2. **Anonimização completa (LGPD-01, TST-06).** `AnonimizacaoService` também limpa o nome do titular em `EventoAcesso.Recorte` (de qualquer usuário) e em `AuditoriaAdmin.Detalhe` quando o detalhe contém o nome normalizado do titular.
3. **Export/anonimização por conta AD cobre folha e divergências (LGPD-04).** `TitularService` resolve as chapas por SAM também a partir de `FolhaLancamentos` e `DivergenciaLancamentos` (mesmo critério de nome usado para `Lancamentos`).
4. **Pedido de eliminação com a flag desligada (LGPD-02).** A rota continua 503 sem a flag, mas antes registra em `AuditoriaAdmin` o pedido (quem, quando, titular por SAM/chapa) — depois da validação de antiforgery e de entrada.
5. **Apagar de verdade (LGPD-07).** `PRAGMA secure_delete=ON` nos pragmas da conexão.
6. **Documentos = código (LGPD-05, DB-03, LGPD-13).** Atualizar `docs/PRIVACY.md` e `docs/DPA.md`: remover a promessa de `integrity_check` no backup (ou implementá-la — ver Lote 4.3), declarar que não há réplica externa hoje (sem S3), declarar a categoria Ativo/Afastado, e acrescentar seção curta de incidente (prazo de comunicação à ANPD conforme Resolução CD/ANPD nº 15/2024: 3 dias úteis; passos técnicos de contenção e de levantamento do que vazou). Responsável e Encarregado (DPO) ficam como campos `[PREENCHER: cargo/nome]` — o builder não inventa nomes. O conteúdo jurídico final é do DPO; o builder escreve a versão técnica fiel ao código e marca "revisar com DPO".

### Lote 4 — Operação
1. **Detectar senha da conta de busca rejeitada (SRE-01, IAM-04).** Health check novo de LDAP que faz bind com a conta de busca (cache de 5 min para não martelar o DC). Bind falho com credencial inválida (LDAP 49) → status **Degraded** (não Unhealthy, para não tirar o app da rotação — SRE-06) + `LogError` com texto fixo pesquisável ("LDAP: credencial da conta de busca rejeitada"). Exposto em `/health/ready` como Degraded; `/health/live` inalterado.
2. **Portão de CI (SRE-05, SEC-08).** `.github/workflows/ci.yml`: remover `continue-on-error` do scan de imagem e trocar o `exit-code` do Trivy para `1` com severidade `CRITICAL` (só tirar o `continue-on-error` não basta: com `exit-code: '0'` o job nunca falha), e documentar em `deploy/GUIA-DEPLOY-EASYPANEL.md` que o deploy no EasyPanel é manual e só depois do CI verde. Fixar `ClosedXML` em versão exata (hoje `0.105.*`).
3. **Integridade do backup (DB-03).** `BackupAgendado`: após o `VACUUM INTO`, abrir a cópia e rodar `PRAGMA integrity_check`; resultado ≠ "ok" → `LogError` e a cópia é renomeada com sufixo `.corrompido`.

### Lote 5 — Segurança
1. **XSS (SEC-04).** `wwwroot/painel.js` função `options()` e demais `innerHTML` com dado vindo da planilha: escapar com o `esc()` existente. Varre também `wwwroot/admin/*.js`.
2. **Zip bomb (SEC-01).** Antes de abrir com ClosedXML, inspecionar o pacote (`ZipArchive`): soma de `Length` descomprimido > 200 MB ou razão de compressão de alguma entrada > 100 → recusar com 400.
3. **Limite global de login (SEC-02, IAM-03).** Rate limiter do ASP.NET Core (`AddRateLimiter`) na rota de login: janela por IP independente do usuário (ex.: 20/min) e limite por usuário independente do IP (ex.: 10/15 min), além do lockout atual. Valores em config com `ConfigSeguro`.
4. **Fórmula em export (SEC-07, IAM-11).** Exports .xlsx/.csv: célula de texto que começa com `=`, `+`, `-`, `@`, tab ou CR recebe prefixo `'`.
5. **Headers (SEC-11).** `Permissions-Policy` restritiva e `Cross-Origin-Opener-Policy: same-origin` via `NetEscapades.AspNetCore.SecurityHeaders` já usado.

### Lote 6 — Testes que faltam
1. **Matriz de negação (TST-01).** Teste que enumera todas as rotas `/api/admin/*` via `EndpointDataSource` e verifica 403 (ou 401) para um gestor autenticado. Rota nova sem proteção quebra o teste.
2. **Sessão de 8 h no cookie (TST-08).** Cookie com carimbo de 9 h → 401 via HTTP, não só na função pura.
3. **Backup e restauração (TST-09).** Teste que gera backup com `BackupService`, abre a cópia e confere `integrity_check` e contagem de linhas.

## 5. Fora deste trabalho (registrado, não esquecido)
- **Cópia do banco fora do servidor (DB-01/SRE-04, CRÍTICO).** Sem destino disponível. Proposta ao operador: pedir pasta de rede em outro servidor à TI; até lá, auditor baixa o backup semanal; risco formalmente aceito. Perde-se sem backup: vínculos AD, acessos temporários, exclusões manuais, trilha de auditoria (lançamentos são reimportáveis do RM TOTVS).
- Migrações versionadas do EF (DB-06), cifra das chaves DataProtection (SEC-05), failover de DC (SRE-09), métricas/OTel (SRE-13), sessão que reflete desligamento no AD (IAM-05), retenção de heartbeat (LGPD-09). Viram próximo ciclo.
- Pasta vazia criada por engano em `C:\AppData\Local\Temp\claude\...` e token do EasyPanel em texto no arquivo de memória — ação do operador.

## 6. Restrições técnicas
- .NET 10 minimal API, EF Core 10.0.14 + SQLite, ClosedXML, SPA estático; CSP bloqueia atributo `style` inline (usar classes CSS ou `element.style` via CSSOM).
- Sem migrações: mudança de schema só por SQL idempotente no startup, no padrão de `SchemaAcessos.cs`/`SchemaDivergencia.cs`.
- Imutabilidade preferida em código novo; funções < 50 linhas; nenhum `catch` silencioso.
- Testes: xUnit + `WebApplicationFactory` (`tests/He.App.Tests`), `XlsxBuilder` para planilhas.
