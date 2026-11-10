# Correções da revisão da Agency (P1/P2) — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Corrigir os defeitos de escopo, cálculo, LGPD, operação e segurança confirmados na revisão, sem recusar dado real hoje válido.

**Architecture:** Mudanças cirúrgicas nos importadores (`Domain/`), serviços (`Services/`), endpoints (`Api/`) e SPA (`wwwroot/`). Schema novo só por DDL idempotente no padrão de `Data/SchemaAcessos.cs`. Cada tarefa = um ciclo TDD + commit na branch `fix/p0-config-retencao-devldap`.

**Tech Stack:** .NET 10 minimal API, EF Core 10.0.14 + SQLite, ClosedXML, xUnit + `WebApplicationFactory`, SPA JS estático.

**Spec:** `docs/superpowers/specs/2026-11-10-correcoes-revisao-agencia-design.md`

**Ordem de execução:** Task 4 primeiro (produz `Texto.ChaveChapa`, usada por 1, 3 e 9); depois 1, 2, 3, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16. Sequencial — todas tocam o mesmo repositório.

**Desvio consciente da spec:** spec 3.2 pedia limpar o nome do titular também em `AuditoriaAdmin.Detalhe`. O código documenta (topo de `AnonimizacaoService`) que `AuditoriaAdmin` é preservada por ter base legal própria e provar quem fez o quê; o plano mantém isso e só registra no `PRIVACY.md` (Task 10).

## Global Constraints

- Host sem .NET SDK. Teste = `MSYS_NO_PATHCONV=1 docker run --rm -v "$(pwd -W):/src" -w /src mcr.microsoft.com/dotnet/sdk:10.0 dotnet test HePainel.sln --nologo` (Git Bash, na raiz do repo). Filtro: acrescentar `--filter "FullyQualifiedName~<Classe>"`. Sintaxe JS: `node --check <arquivo>`.
- Sem migrações EF: schema novo só com `CREATE TABLE/INDEX IF NOT EXISTS` em `Data/Schema*.cs`.
- CSP bloqueia atributo `style` inline: em JS usar classes CSS ou `element.style.x`, nunca `style="..."` em string HTML nova.
- Leitura numérica de config sempre via `ConfigSeguro.Inteiro` (`src/He.App/ConfigSeguro.cs`), nunca `GetValue<int>`.
- Nenhum `catch` silencioso; funções < 50 linhas; código novo sem mutar entrada.
- Valor gravado de chapa não muda; normalização (`Texto.ChaveChapa`) só para comparar.
- Planilhas reais em `referencias/` não são versionadas e não entram em teste automatizado (contêm dado pessoal). Testes usam `tests/He.App.Tests/XlsxBuilder.cs`.
- Não fazer push, merge nem deploy. Commits locais na branch.

## Review Focus

1. Planilha real do mês com formatos medidos (folha: REF/VALOR numéricos, textos `hh:mm`, dígitos, `-`) → import continua aceito sem erro novo. Teste em Task 5 (`-` e `R$ 1.234,56` aceitos).
2. Gestor legítimo com acúmulo interino (mesmo nome, 2 matrículas) → continua vendo as duas áreas; só recebe aviso. Teste em Task 1.
3. Reimportação da BASE do RH depois de exclusão manual → excluído continua excluído e a prévia diz isso. Teste em Task 3.
4. Upload unificado com extras recusado + divergências → divergências não gravam. Teste em Task 6.
5. Health com AD fora ou senha da conta de busca errada → `/health/ready` não fica Unhealthy por causa da credencial (Degraded), app continua na rotação. Teste em Task 11.

---

## Lote 1 — Escopo e identidade

### Task 1: Homônimos na BASE do RH e na sugestão de vínculo

**Files:**
- Create: `src/He.App/Domain/Homonimos.cs`
- Modify: `src/He.App/Domain/BaseGestorImportador.cs` (após ler titulares, ~linha 117)
- Modify: `src/He.App/Api/AcessosEndpoints.cs` (sugestão de vínculo em lote, bloco que monta `sugestoes` com `status == "exato"`, ~linha 240-275)
- Modify: `src/He.App/wwwroot/admin/acessos.js:161-175`
- Test: `tests/He.App.Tests/Domain/HomonimosTests.cs`, `tests/He.App.Tests/Api/AcessosApiTests.cs`

**Interfaces:**
- Produces: `public static IReadOnlyDictionary<string, IReadOnlyList<Titular>> Homonimos.Agrupar(IEnumerable<Titular> titulares)` — chave = `NormNome`; só nomes com ≥ 2 `Texto.ChaveChapa` distintas (Task 4 move `ChaveChapa` para `Texto`; até lá, implemente esta task depois da Task 4 **ou** use a função privada atual de `PlanilhaImportador` e troque na Task 4 — ordem recomendada: executar Task 4 antes desta).

- [ ] **Step 1: Testes que falham**
  - `Agrupar_dois_titulares_mesmo_nome_chapas_diferentes_vira_um_grupo`: 2 titulares `NormNome="ANDERSON X"`, chapas `"000182"` e `"000178"` → 1 grupo com 2 itens.
  - `Agrupar_mesma_chapa_com_e_sem_zero_nao_e_homonimo`: chapas `"021975"` e `"21975"` → 0 grupos.
  - `Importar_base_com_homonimo_avisa_e_nao_aborta` (BaseGestorImportador via XlsxBuilder ou fixture existente de `AcessoTitularesTests`): `Abortar == false`, `Avisos` contém `"ANDERSON X"` e `"2 matrículas"`, ambos titulares com `Excluido == false`.
  - API: `Sugestao_de_vinculo_marca_homonimo` — com 2 titulares homônimos e um candidato AD de mesmo nome, o item de sugestão tem `homonimo == true`.
- [ ] **Step 2:** rodar filtro `Homonimos|AcessosApiTests` → FAIL.
- [ ] **Step 3:** implementar `Homonimos.Agrupar`; em `BaseGestorImportador`, para cada grupo: `res.Avisos.Add($"{nome}: {n} matrículas (finais {..}) com o mesmo nome — confirme se é a mesma pessoa (ex.: acúmulo interino).")` — finais = 2 últimos dígitos, nunca a chapa inteira; nas sugestões, campo `homonimo` (bool); em `acessos.js`, item com `s.homonimo` não vem pré-marcado e mostra rótulo `['warn-st', 'Mesmo nome, 2+ matrículas — confirme']`.
- [ ] **Step 4:** suíte inteira verde; `node --check src/He.App/wwwroot/admin/acessos.js`.
- [ ] **Step 5:** commit `fix(escopo): avisar homônimos na BASE e não pré-marcar vínculo de homônimo`.

### Task 2: Nome vazio nunca concede escopo

**Files:** Modify `src/He.App/Domain/EscopoService.cs:31-45` · Test `tests/He.App.Tests/Domain/EscopoServiceTests.cs` (criar se não existir; senão acrescentar)

- [ ] **Step 1:** testes `SecoesDe_nome_vazio_retorna_vazio_mesmo_com_secao_sem_lider` (seção com `NormSupervisor == ""`, `pessoaNorm == ""` → vazio) e `Calcular_nome_vazio_retorna_escopo_vazio` (inclui fontes de titulares/acessos com `NormNome == ""`).
- [ ] **Step 2:** FAIL.
- [ ] **Step 3:** guarda `if (string.IsNullOrWhiteSpace(pessoaNorm)) return <vazio>` no início de `SecoesDe` e `Calcular`.
- [ ] **Step 4:** verde. **Step 5:** commit `fix(escopo): nome vazio é fail-closed`.

### Task 3: Exclusão manual de titular sobrevive à reimportação

**Files:**
- Modify: `src/He.App/Data/SchemaAcessos.cs` (DDL), `src/He.App/Domain/Modelos.cs` (entidade), `src/He.App/Data/AppDbContext.cs` (DbSet), `src/He.App/Data/AcessoStore.cs:18-50`, `src/He.App/Api/AcessosEndpoints.cs:82-108`, `src/He.App/wwwroot/admin/base-gestores.js:~48`
- Test: `tests/He.App.Tests/Api/AcessosApiTests.cs`

**Interfaces:**
- Produces: tabela `TitularesExcluidosManual (Id INTEGER PK AUTOINCREMENT, ChaveChapa TEXT NOT NULL, NormNome TEXT NOT NULL, ExcluidoEm TEXT NOT NULL, Por TEXT NOT NULL)` + índice em `ChaveChapa`; entidade `TitularExcluidoManual`; `AcessoStore.ExcluidosManualAsync() : Task<List<TitularExcluidoManual>>`.
- Consumes: `Texto.ChaveChapa` (Task 4).

- [ ] **Step 1:** teste `Exclusao_manual_persiste_apos_reimportar_base`: importa BASE (confirmar=true) → `DELETE` do titular X → reimporta a mesma BASE com `confirmar=false` (prévia): JSON tem `excluidosManualmenteMantidos == 1`; reimporta com `confirmar=true`: titular X tem `Excluido == true` e `GET /api/dados` logado como X → 403.
- [ ] **Step 2:** FAIL.
- [ ] **Step 3:** `ExcluirTitularAsync` grava também em `TitularesExcluidosManual` (ChaveChapa da chapa; se chapa vazia, chave `""` e casa por `NormNome`). `SubstituirBaseAsync` marca `Excluido = true` em titulares cuja `ChaveChapa` (ou `NormNome` quando a chapa é vazia) está na tabela. Prévia: novo campo `excluidosManualmenteMantidos` (int); `base-gestores.js` mostra a frase `"N titular(es) excluído(s) manualmente continuam excluídos"`. Reativação não faz parte desta task.
- [ ] **Step 4:** verde + `node --check`. **Step 5:** commit `fix(acesso): exclusão manual de titular persiste na reimportação da BASE`.

## Lote 2 — Corretude da importação

### Task 4: `Texto.ChaveChapa`, NBSP/tab e cruzamento por chapa

**Files:** Modify `src/He.App/Domain/Texto.cs`, `src/He.App/Domain/PlanilhaImportador.cs` (remover a privada `ChaveChapa`, usar `Texto.ChaveChapa`), `src/He.App/Services/TitularService.cs:30-85`, `src/He.App/Services/EvolucaoService.cs:97` · Test `tests/He.App.Tests/Domain/TextoTests.cs` (criar/acrescentar), `tests/He.App.Tests/Api/DadosPessoaisApiTests.cs`

**Interfaces:**
- Produces: `public static string Texto.ChaveChapa(string? chapa)` — trim; remove zeros à esquerda; só zeros → `"0"`; vazio → `""`.

- [ ] **Step 1:** testes: `Norm_trata_nbsp_e_tab_como_espaco` (`"JOAO DA\tSILVA"` → `"JOAO DA SILVA"`); `ChaveChapa` com `"021975"`/`"21975"` iguais, `"000"` → `"0"`, `" "` → `""`; API `Exportar_por_chapa_sem_zero_encontra_folha_gravada_com_zero` (folha gravada com chapa `"021975"`, export `?chapa=21975` traz a folha).
- [ ] **Step 2:** FAIL. **Step 3:** `Norm` divide por qualquer `char.IsWhiteSpace`; `TitularService` expande a lista de chapas para todas as grafias gravadas com a mesma `ChaveChapa` (consulta distinta das três tabelas, comparação em memória) antes de devolver `ResolucaoTitular`; `EvolucaoService` agrupa por `Texto.ChaveChapa(l.Chapa)`.
- [ ] **Step 4:** verde. **Step 5:** commit `fix(import): chapa comparada sem zeros e NBSP normalizado`.

### Task 5: Folha e duração — ilegível vira erro, nunca zero

**Files:** Modify `src/He.App/Domain/FolhaImportador.cs:84-85,218-245`, `src/He.App/Domain/PlanilhaImportador.cs:216-235` (`MinutosDeTexto`) · Test `tests/He.App.Tests/Domain/FolhaImportadorTests.cs`, `tests/He.App.Tests/Domain/PlanilhaImportadorTests.cs`

**Interfaces:**
- Produces: `internal static bool FolhaImportador.TentarDecimal(IXLCell c, out decimal valor)` — true para: célula vazia (0), numérica, texto `-`/`--` (0), texto só dígitos, decimal pt-BR com milhar `.`, vírgula decimal, prefixo `R$`, espaços/NBSP (`"R$ 1.234,56"` → 1234.56). Qualquer outro texto → false.

- [ ] **Step 1:** testes `Folha_valor_texto_ilegivel_vira_erro_de_linha` (VALOR = `"abc"` → linha fora de `Lancamentos`, `Erros` cita a linha); `Folha_aceita_formatos_reais` (VALOR `"-"` → 0, `"R$ 1.234,56"` → 1234.56, numérico 12.5 → 12.5, vazio → 0); `Extras_duracao_decimal_em_texto_e_erro` (`"2,5"` → linha desprezada, erro com `"use hh:mm"`).
- [ ] **Step 2:** FAIL. **Step 3:** linha da folha com `TentarDecimal == false` em Horas ou Valor → `res.Erros.Add($"Linha {row}: valor ilegível '{texto}' — linha desprezada.")` e `continue`. `MinutosDeTexto` rejeita texto com `,` ou `.` decimal (`"formato de duração ambíguo; use hh:mm"`).
- [ ] **Step 4:** verde. **Step 5:** commit `fix(import): valor ilegível vira erro de linha, nunca zero`.

### Task 6: Sigla ambígua e divergências na competência certa

**Files:** Modify `src/He.App/Domain/PlanilhaImportador.cs:100-130`, `src/He.App/Api/AdminEndpoints.cs` (bloco DIVERGÊNCIAS de `/import`, ~linha 405-430, e de `/import-unificado`) · Test `tests/He.App.Tests/Domain/PlanilhaImportadorTests.cs`, `tests/He.App.Tests/Api/AdminApiTests.cs`

- [ ] **Step 1:** testes `Sigla_que_casa_com_duas_secoes_nao_casa` (mapa `UTI - ADULTO` e `UTI - NEONATAL`, linha com seção `UTI` → lançamento fica em seção nova `UTI` e `Avisos` contém `"ambígua"`); API `Upload_com_extras_recusado_nao_grava_divergencias` (planilha com extras conflitante — reusar fixture do teste `Import_com_chapa_conflitante...` — + aba de divergências: `divergencias.sucesso == false`, nenhuma `DivergenciaCompetencia` gravada); API `Divergencia_de_periodo_sem_sobreposicao_e_recusada` (competência ativa 20/08–19/09, divergência de 20/10–19/11 → `sucesso == false`, `erro` cita o período).
- [ ] **Step 2:** FAIL. **Step 3:** dicionário de siglas guarda contagem; sigla com > 1 seção sai do mapa de casamento e gera aviso `"Linha {row}: sigla '{sigla}' ambígua ({n} seções) — não casada."`. No endpoint: se extras foi processado e `sucesso == false`, divergências retornam `{ sucesso = false, erro = "Divergências não importadas: a planilha de extras do mesmo envio foi recusada." }`; antes de `impDiv.ImportarAsync`, comparar período lido (`DivergenciaImportador` já lê) com `PeriodoInicio/Fim` da ativa — sem sobreposição → recusar. Se o período não estiver acessível antes do import, mover a checagem para dentro de `DivergenciaImportacaoService.ImportarAsync` recebendo `(DateOnly ini, DateOnly fim)` da competência.
- [ ] **Step 4:** verde. **Step 5:** commit `fix(import): sigla ambígua não casa; divergência só na competência certa`.

### Task 7: Excluir competência com divergência e teto da retenção

**Files:** Modify `src/He.App/Data/HeStore.cs:174-190`, `src/He.App/Services/RetencaoAgendada.cs` (`LerConfiguracao`) · Test `tests/He.App.Tests/Api/AdminApiTests.cs`, `tests/He.App.Tests/RetencaoAgendadaConfigTests.cs`

- [ ] **Step 1:** testes `Excluir_competencia_com_divergencia_funciona` (seed competência + divergência; `DELETE` → 204; nenhuma `DivergenciaCompetencias`/`DivergenciaLancamentos` restante dessa competência); `Dias_acima_de_3650_usa_365_com_aviso` (`"99999"` → 365 + aviso com `"Lgpd:RetencaoDias"`).
- [ ] **Step 2:** FAIL. **Step 3:** `ExcluirCompetenciaAsync` remove `DivergenciaCompetencias` da competência antes da competência (cascade cuida dos lançamentos). Retenção: `> 3650` → 365 com aviso `"Lgpd:RetencaoDias acima de 3650 (recebido {d}) — usando 365."` (constante `DiasMaximo = 3650`).
- [ ] **Step 4:** verde. **Step 5:** commit `fix: excluir competência com divergência; teto da retenção LGPD`.

## Lote 3 — LGPD

### Task 8: Situação do titular só como categoria

**Files:** Modify `src/He.App/Domain/BaseGestorImportador.cs:96-115`, `src/He.App/Data/SchemaAcessos.cs` (UPDATE idempotente), testes existentes que assertam `Situacao` cru · Test `tests/He.App.Tests/Domain/AcessoTitularesTests.cs`

**Interfaces:**
- Produces: `internal static string BaseGestorImportador.CategoriaSituacao(string bruto, bool desligado)` → `"Desligado"` se `desligado`; `"Ativo"` se `Texto.Norm(bruto) == "ATIVO"`; `""` se vazio; senão `"Afastado"`.

- [ ] **Step 1:** testes `Licenca_maternidade_vira_Afastado_e_nao_aparece_em_aviso` (`"Licença Mater."` → `Situacao == "Afastado"`, `Excluido == false`, nenhum aviso contém `"Mater"`); `Ferias_vira_Afastado`; `Ativo_continua_Ativo`; `Vazio_fica_vazio`; `Demitido_vira_Desligado_sem_acesso`. Atualizar o teste existente que usa `"Afast. Doença"` para esperar `"Afastado"`.
- [ ] **Step 2:** FAIL. **Step 3:** a decisão de acesso (`desligado`) continua usando o texto cru, como hoje; só o valor gravado e os avisos mudam (avisos citam a categoria, nunca o texto). DDL acrescenta: `UPDATE "Titulares" SET "Situacao" = 'Afastado' WHERE "Situacao" NOT IN ('Ativo','Afastado','Desligado','') AND "Excluido" = 0; UPDATE "Titulares" SET "Situacao" = 'Desligado' WHERE "Situacao" NOT IN ('Ativo','Afastado','Desligado','') AND "Excluido" = 1;`
- [ ] **Step 4:** verde. **Step 5:** commit `fix(lgpd): situação do titular gravada só como categoria`.

### Task 9: Anonimização e export completos; pedido registrado; secure_delete

**Files:** Modify `src/He.App/Services/AnonimizacaoService.cs:115-130`, `src/He.App/Api/DadosPessoaisEndpoints.cs:125-140`, `src/He.App/Data/PragmaConnectionInterceptor.cs:32-35` · Test `tests/He.App.Tests/Api/DadosPessoaisApiTests.cs`

**Interfaces:** Consumes `TitularService` expandido (Task 4) — o caminho por SAM já passa a cobrir folha e divergências se a expansão também buscar as chapas por nome em `FolhaLancamentos` e `DivergenciaLancamentos` (fazer aqui se a Task 4 não cobriu o caminho por SAM).

- [ ] **Step 1:** testes `Anonimizar_limpa_nome_do_titular_no_recorte_de_outros_gestores` (evento de outro SAM com `Recorte == "JOAO DA SILVA"` → após anonimizar JOAO, `Recorte` = pseudônimo); `Exportar_por_sam_inclui_folha_sem_extra` (titular vinculado sem `Lancamentos`, com `FolhaLancamentos` → export traz a folha); `Pedido_de_eliminacao_com_flag_desligada_fica_registrado` (flag off → 503 **e** 1 linha em `AuditoriaAdmin` com acao `"lgpd-eliminacao-pedido"`); `Conexao_tem_secure_delete_ligado` (`PRAGMA secure_delete` → 1).
- [ ] **Step 2:** FAIL. **Step 3:** em `AnonimizarAsync`, além dos eventos do próprio SAM, `EventosAcesso` cujo `Texto.Norm(Recorte)` ∈ nomes normalizados do titular recebem `Recorte = pseudo`. `AuditoriaAdmin` **não** é alterada (decisão já documentada no topo da classe: trilha com base legal própria — registrar isso no `PRIVACY.md` na Task 10). Na rota de anonimizar: mover antiforgery + validação de entrada para antes da checagem da flag e gravar `AuditoriaAdmin` (`"lgpd-eliminacao-pedido"`, detalhe `sam=...;chapa=...;flag=off`) antes do 503. Pragma `secure_delete=ON`.
- [ ] **Step 4:** verde. **Step 5:** commit `fix(lgpd): anonimização alcança recorte, export por SAM cobre folha, pedido registrado`.

### Task 10: Documentos = código

**Files:** Modify `docs/PRIVACY.md`, `docs/DPA.md`

- [ ] **Step 1:** grep de verificação antes: `grep -n "integrity_check\|terceiros\|subprocessador\|sensível\|Situa" docs/PRIVACY.md docs/DPA.md`.
- [ ] **Step 2:** editar: (a) backup — descrever o que existe (VACUUM INTO diário no mesmo volume + `integrity_check` da Task 13; sem réplica externa hoje); (b) situação gravada só como Ativo/Afastado/Desligado; (c) `AuditoriaAdmin` preservada na anonimização, com base legal; `EventoAcesso.Recorte` pseudonimizado; (d) pedido de eliminação registrado mesmo com a função desligada; (e) seção "Incidente de segurança": contenção, levantamento, comunicação à ANPD e titulares em 3 dias úteis (Resolução CD/ANPD nº 15/2024), Responsável `[PREENCHER: cargo/nome]`, Encarregado (DPO) `[PREENCHER: nome/contato]`; marcar o documento com `> Revisar com o DPO (versão técnica de 10/11/2026).`
- [ ] **Step 3:** re-rodar o grep do Step 1 e conferir que nenhuma frase contradiz o código.
- [ ] **Step 4:** commit `docs(lgpd): PRIVACY e DPA alinhados ao código; plano de incidente`.

## Lote 4 — Operação

### Task 11: Health que detecta senha da conta de busca rejeitada

**Files:**
- Create: `src/He.App/Identity/IContaBuscaVerificador.cs`, `src/He.App/Health/ContaBuscaHealthCheck.cs`
- Modify: `src/He.App/Identity/AdSearchService.cs` (implementa a interface), `src/He.App/Program.cs:148-151` (registro)
- Test: `tests/He.App.Tests/Health/ContaBuscaHealthCheckTests.cs`

**Interfaces:**
- Produces: `public enum ContaBuscaStatus { Ok, CredencialRejeitada, Indisponivel }`; `public interface IContaBuscaVerificador { Task<ContaBuscaStatus> VerificarAsync(CancellationToken ct); }` — `AdSearchService` faz `NovaConexao(SearchUser, SearchPassword).Bind()`; `LdapException` com `ErrorCode == 49` → `CredencialRejeitada`; outra falha → `Indisponivel`.
- `ContaBuscaHealthCheck(IContaBuscaVerificador v, IMemoryCache cache, IConfiguration cfg, ILogger<ContaBuscaHealthCheck> log)`: DevLdap ligado ou `Auth:Ldap:Server` vazio → Healthy; resultado em cache 5 min; `CredencialRejeitada` → `Degraded` + `LogError("LDAP: credencial da conta de busca rejeitada (Auth:Ldap:SearchPassword). Login de todos os usuários vai falhar.")`; `Indisponivel` → `Degraded` (o TCP check existente já cobre DC fora); `Ok` → Healthy. Registrado com tag `"ready"`.

- [ ] **Step 1:** testes com fake `IContaBuscaVerificador`: `Credencial_rejeitada_e_Degraded_e_loga_erro`; `Ok_e_Healthy`; `Resultado_fica_em_cache_5_min` (2 chamadas → verificador chamado 1 vez); `DevLdap_e_Healthy_sem_chamar_verificador`; API `Health_ready_com_credencial_rejeitada_responde_200_degraded` (status HTTP de Degraded no mapeamento atual de `/health/ready` deve ser 200 — conferir `HealthCheckOptions.ResultStatusCodes` em `Program.cs:353`; se Degraded mapear para 503, mapear explicitamente para 200).
- [ ] **Step 2:** FAIL. **Step 3:** implementar conforme Interfaces. **Step 4:** verde. **Step 5:** commit `feat(ops): health detecta senha da conta de busca rejeitada sem tirar o app da rotação`.

### Task 12: Portão de CI e versão fixa do ClosedXML

**Files:** Modify `.github/workflows/ci.yml:68-80`, `src/He.App/He.App.csproj` (ClosedXML), `deploy/GUIA-DEPLOY-EASYPANEL.md`

- [ ] **Step 1:** descobrir a versão resolvida hoje: `docker run ... dotnet list src/He.App/He.App.csproj package` → anotar a versão de ClosedXML.
- [ ] **Step 2:** `He.App.csproj`: `Version="<versão exata anotada>"`. `ci.yml`: remover `continue-on-error: true` do job de scan; Trivy `severity: CRITICAL`, `exit-code: '1'`. Guia: seção "Deploy" diz que o deploy no EasyPanel é manual e só depois do CI verde no commit.
- [ ] **Step 3:** suíte inteira verde (restore com versão fixa). Validar YAML: `python -I -c "import yaml,sys;yaml.safe_load(open(sys.argv[1]))" .github/workflows/ci.yml`.
- [ ] **Step 4:** commit `ci: scan de imagem bloqueia CRITICAL; ClosedXML com versão fixa`.

### Task 13: Integridade do backup

**Files:** Modify `src/He.App/Services/BackupService.cs:14-40` · Test `tests/He.App.Tests/Services/BackupServiceTests.cs` (criar)

**Interfaces:** `BackupService.ExecutarAsync` mantém a assinatura; após o `VACUUM INTO`, abre a cópia (`SqliteConnection` só-leitura), roda `PRAGMA integrity_check`; ≠ `"ok"` → renomeia para `<arquivo>.corrompido` e lança `InvalidOperationException("Backup gerado falhou no integrity_check.")` (o `BackupAgendado` já loga a exceção).

- [ ] **Step 1:** teste `Backup_gera_copia_integra_e_com_mesmas_linhas` (banco em arquivo temporário com 3 lançamentos → cópia abre, `integrity_check == "ok"`, `COUNT(*)` de `Lancamentos` == 3). (Corrupção não é simulável de forma estável; cobrir só o caminho feliz + revisão do código do caminho de erro.)
- [ ] **Step 2:** FAIL (o teste de contagem passa hoje; o que falha é a ausência da checagem — escrever o teste chamando um `internal static Task<string> BackupService.VerificarIntegridadeAsync(string caminho)` que ainda não existe).
- [ ] **Step 3:** implementar `VerificarIntegridadeAsync` e usá-la em `ExecutarAsync`. **Step 4:** verde. **Step 5:** commit `feat(backup): integrity_check em cada cópia gerada`.

## Lote 5 — Segurança

### Task 14: XSS e fórmula em CSV

**Files:** Modify `src/He.App/wwwroot/painel.js:131-135` (`options()`) e demais `innerHTML` com dado de planilha em `wwwroot/*.js` e `wwwroot/admin/*.js`; `src/He.App/wwwroot/admin/relatorio.js:127`, `src/He.App/wwwroot/evolucao.js:234` · Test `tests/He.App.E2E/specs/` (novo spec) ou verificação manual documentada

- [ ] **Step 1:** varredura: `grep -n "innerHTML" src/He.App/wwwroot/*.js src/He.App/wwwroot/admin/*.js` e listar cada interpolação `${...}`/concatenação sem `esc(`. Corrigir todas que recebem dado vindo de planilha/API.
- [ ] **Step 2:** `options()`: `'<option>' + esc(v) + '</option>'` e `value` comparado ao valor cru. CSV: função `seguroCsv(v)` em cada arquivo que prefixa `'` quando `String(v)` começa com `=`, `+`, `-`, `@`, `\t` ou `\r`, aplicada antes do escape de aspas. (xlsx gerado por ClosedXML grava texto como string, não fórmula: sem mudança.)
- [ ] **Step 3:** `node --check` nos arquivos tocados; E2E: spec `xss-nomes.spec.ts` que importa extras com diretoria `"<img src=x onerror=alert(1)>"` e verifica que `document.querySelectorAll('#fDir img').length === 0` (se o setup E2E não suportar import customizado, registrar verificação manual no laboratório e seguir).
- [ ] **Step 4:** commit `fix(sec): escape de nomes da planilha no painel; CSV sem fórmula`.

### Task 15: Zip bomb, limite de login e headers

**Files:** Modify `src/He.App/Api/AdminEndpoints.cs` (`ValidarMagicBytesAsync` ou nova `ValidarPacoteXlsxAsync` chamada nos mesmos pontos), `src/He.App/Api/AuthEndpoints.cs:22-40`, `src/He.App/Program.cs` (rate limiter + headers) · Test `tests/He.App.Tests/Api/AdminApiTests.cs`, `tests/He.App.Tests/Api/AuthApiTests.cs` (ou o arquivo de testes de login existente)

**Interfaces:**
- Produces: `internal static async Task<string?> AdminEndpoints.ValidarPacoteXlsxAsync(IFormFile arq)` — erro se soma de `ZipArchiveEntry.Length` > 200 MB (`MaxDescomprimidoBytes = 200_000_000`) ou alguma entrada com `Length / CompressedLength > 100` (`MaxRazaoCompressao = 100`).
- Rate limiter: policy `"login"` = janela fixa por IP, `Auth:Login:LimitePorIpPorMinuto` (padrão 20, via `ConfigSeguro`); lockout por usuário independente do IP: chave `"lockuser:" + SamDe(usuario)`, 10 falhas em 15 min → 429 (constante `MaxFalhasPorUsuario = 10`).

- [ ] **Step 1:** testes `Upload_com_razao_de_compressao_absurda_e_400` (xlsx válido + entrada extra de 50 MB de zeros → 400 com `erro` citando "descompactado"); `Login_21_tentativas_do_mesmo_ip_com_usuarios_diferentes_da_429`; `Login_11_falhas_mesmo_usuario_ips_diferentes_da_429` (IP via `X-Forwarded-For` se o host de teste usar KnownProxy; senão, testar a função de chave diretamente); `Resposta_tem_permissions_policy_e_coop` (header `Permissions-Policy` contém `camera=()` e `Cross-Origin-Opener-Policy: same-origin`).
- [ ] **Step 2:** FAIL. **Step 3:** implementar; headers via `.AddPermissionsPolicy(...)` (câmera, microfone, geolocalização, pagamento vazios) e `.AddCrossOriginOpenerPolicy(x => x.SameOrigin())` da `NetEscapades.AspNetCore.SecurityHeaders` 1.3.1 — conferir os nomes exatos dos métodos na versão instalada (Context7) antes de escrever.
- [ ] **Step 4:** verde. **Step 5:** commit `fix(sec): limite de descompressão, limite global de login, headers COOP e Permissions-Policy`.

## Lote 6 — Testes que faltam

### Task 16: Matriz de negação, sessão de 8 h

**Files:** Create `tests/He.App.Tests/Api/MatrizAutorizacaoTests.cs`

- [ ] **Step 1:** `Gestor_recebe_403_em_todas_as_rotas_admin`: obtém `EndpointDataSource` do host, filtra `RouteEndpoint` com padrão começando em `/api/admin`, para cada um monta a URL (parâmetros de rota → `1`), chama com o método HTTP declarado (`HttpMethodMetadata`) logado como gestor (DevLdap/fake: usuário ≠ `admin`) com token antiforgery válido; espera 403 (aceitar 401). Lista de falhas agregada na mensagem do assert. `Cookie_com_9_horas_da_401`: emitir login, avançar o relógio (`TimeProvider` fake se o app usar; senão forjar o carimbo de emissão no ticket via `IDataProtectionProvider` do host) e chamar `/api/dados` → 401.
- [ ] **Step 2:** rodar. Se alguma rota admin responder 200 para gestor → isso é bug real: parar e reportar ao coordenador (não "corrigir o teste").
- [ ] **Step 3:** commit `test: matriz de negação gestor × rotas admin; teto de sessão de 8 h`.

---

## Encerramento

- [ ] Suíte inteira verde via Docker.
- [ ] Regressão manual no laboratório Docker (espelho da produção) com as planilhas de `referencias/`: extras de agosto, 6 folhas `REL HORAS EXTRAS`, BASE de 10/2026, divergências de setembro → nenhuma recusa nova; avisos de homônimo do caso GEOP aparecem.
- [ ] Revisão do branch inteiro por revisor com contexto fresco antes de pedir OK de merge/deploy ao operador.
