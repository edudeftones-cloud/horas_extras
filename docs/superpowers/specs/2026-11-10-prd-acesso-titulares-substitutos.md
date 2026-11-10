# PRD — Acesso de todos os titulares de confiança + substitutos temporários

> **Status:** aguardando aprovação do operador · **Data:** 10/11/2026
> **Branch:** `feat/acesso-titulares-substitutos` (a partir de `e978738`, commit em produção)
> **Ambiente de validação:** laboratório Docker local (`C:/tmp/he-lab-config`, http://localhost:8080), espelho da produção

## 1. Problema

Hoje o painel de horas extras só libera dados para quem aparece como **Supervisor, Gerência ou
Diretoria** na aba `GESTORES POR SEÇÃO` da planilha mensal, e só depois que o admin vincula a conta
AD dessa pessoa ao nome. Isso deixa de fora quem também responde pelas horas extras da equipe:

- **Encarregados** nunca aparecem nessas colunas (ex.: os 8 encarregados do SEHIG).
- **Coordenadores** e alguns supervisores e gerentes também não aparecem, porque o mapa lista um
  nome por seção.
- **Substitutos de férias e licença** não têm como ganhar acesso sem que a planilha mensal seja
  editada.

Medição feita com `referencias/Gestores/BASE_GESTOR_ATUALIZADA_10.2026.xlsx` contra o mapa de
setembro: dos **81 titulares de função de confiança**, **37 não têm acesso hoje**. São 19
encarregados, 7 coordenadores, 7 supervisores, 2 gerentes e 2 secretários.

## 2. Objetivo

1. Todo titular de função de confiança da planilha do RH vê as horas extras (e as divergências e a
   evolução) **da própria seção e das seções subordinadas**.
2. O admin pode **adicionar e excluir** um acesso pela tela (substituto, encarregado ou caso pontual),
   com **data de fim opcional**.
3. O admin vincula as contas AD dos titulares **em lote**, sem fazer 81 buscas manuais.

### Métricas de aceite
- Os 81 titulares da base de 10/2026 aparecem na aba Gestores com a área calculada.
- Os 37 que hoje ficam sem acesso passam a ver ≥ 1 seção após o vínculo.
- Nenhum gestor que tem acesso hoje perde seção (a regra nova é **união**, nunca substitui).
- Um substituto com data de fim D deixa de ver dados em D+1, às 00:00 no fuso do hospital, sem
  ação manual.

## 3. Decisões já tomadas (operador, 09–10/11/2026)

| # | Tema | Decisão |
|---|---|---|
| D1 | Escopo do titular | A própria seção **e as subordinadas**, pela hierarquia do código de seção |
| D2 | Vínculo AD | **Sugestão em lote + confirmação** do admin (sem vínculo automático) |
| D3 | Origem dos titulares e da hierarquia | **Importação própria no admin** (BASE_GESTOR), válida para todas as competências até a próxima importação |
| D4 | Laboratório | Docker local espelhando a produção, com dados das planilhas de `referencias/` |
| D5 | Fim do acesso manual | **Data de fim opcional**. Sem data, vale até ser excluído |
| D6 | Titular em férias | **Continua com acesso**. O substituto se soma, não substitui |

## 4. Escopo funcional

### 4.1 Importar a base de gestores (admin → Importar)
- Novo tipo de importação: **"Base de gestores (RH)"**. Aceita o formato `BASE_GESTOR_*.xlsx`.
- Abas usadas (nomes exatos, comparados após normalização de acento e caixa, como já acontece hoje):
  - `BASE SEÇÃO`: `Seção` (código), `Descrição Seção`, `NÍVEL`, que formam o catálogo e a hierarquia.
  - `TITULARES_CONFIANÇA`: `Chapa`, `Nome`, `Seção` (código), `Descrição Seção`,
    `Função de Confiança`, `Situação`, que formam os titulares.
  - As abas `BASE_GESTOR` e `BASE_GESTOR(SEÇÃO)` são **ignoradas**. O mapa mensal continua vindo
    da planilha da competência.
- A importação **substitui por inteiro** a base anterior (o RH é a fonte da verdade) e grava trilha
  na `AuditoriaAdmin` (`importar-base-gestores`, contagens).
- Validações que **abortam**: aba ausente, cabeçalho ausente, código de seção do titular inexistente
  na `BASE SEÇÃO`.
- Validações que geram **aviso** (não abortam): titular com `Situação` diferente de Ativo, Férias ou
  Licença (é importado, mas listado), e seções da competência ativa sem correspondência na
  `BASE SEÇÃO`. Na planilha de setembro isso acontece em 2 casos (ex.: `SEEUTI`), que ficam sem
  escopo por titular.
- Uma prévia antes de confirmar mostra quantos titulares e seções serão importados, quantos são
  novos e quantos saem.

### 4.2 Regra de escopo (D1)
- O código da seção tem 7 segmentos (`16.0.1.02.02.01.00`). O **prefixo** de um titular é o código
  dele sem os segmentos finais `00`. O titular vê toda seção da `BASE SEÇÃO` cujo código é igual ao
  dele ou começa com `prefixo + "."`.
  - Ex.: SUAT `16.0.1.02.02.01.00` → prefixo `16.0.1.02.02.01` → vê SUAT e SEAGT.
  - Ex.: Encarregado do SEHIG (seção folha) → vê só o SEHIG.
- A seção da BASE é ligada à seção da competência pela **descrição normalizada** (`Texto.Norm`).
- **Escopo final de uma pessoa** = união de três fontes:
  1. mapa mensal (regra atual: Supervisor, Gerência ou Diretoria);
  2. titular (regra acima);
  3. acessos manuais **vigentes** (§4.3).
- Uma única função de domínio calcula esse escopo e é usada em **todos** os pontos que hoje filtram
  por pessoa:
  - `/api/me` (papel e rótulo da área)
  - `/api/dados`
  - `/api/divergencias`
  - `/api/admin/evolucao` (passa a filtrar a folha por `NormSecao ∈ escopo`, em vez de
    sup/ger/dir por nome)
- A identidade continua sendo o **vínculo AD (SID) → NormNome**, sem mudança no login. Pessoa
  vinculada com escopo vazio recebe a tela "sem acesso" de hoje.

### 4.3 Acessos manuais: adicionar e excluir (D5, D6)
Na aba **Gestores** do admin, um botão **"Adicionar acesso"** abre um formulário com:
- **Pessoa:** busca no AD (endpoint já existente) **ou** um titular da base.
- **Seções:** seleção múltipla a partir das seções da competência ativa, com a opção
  "incluir subordinadas".
- **Motivo:** obrigatório, texto curto (ex.: "Substitui Fulano nas férias").
- **Válido até:** data opcional. É inclusiva: expira às 00:00 do dia seguinte, no fuso
  `App:FusoHorario` (padrão `America/Manaus`, UTC−4, **a confirmar**).

Ao salvar:
- Se a pessoa ainda não tiver vínculo, ele é criado na mesma operação.
- Os acessos ficam listados com o status Vigente ou Expirado, a data de fim e quem criou.
- **Excluir** remove o acesso manual na hora. O vínculo AD só é removido se a pessoa não tiver
  nenhuma outra fonte de escopo.
- A expiração é avaliada **a cada requisição**, então não depende de job agendado.
- Toda criação, exclusão ou expiração (no primeiro acesso negado) gera trilha na `AuditoriaAdmin`.

**Excluir um titular** que veio da base é possível na mesma tela (ex.: saiu da função antes da
próxima planilha do RH). A exclusão vale até a próxima importação da base. A tela avisa disso
explicitamente.

### 4.4 Vínculo em lote (D2)
- A aba Gestores passa a listar a **união** de pessoas do mapa mensal, dos titulares e dos acessos
  manuais, com as colunas Origem, Função, Área, Nº de seções e Status do vínculo.
- O botão **"Sugerir contas AD"** pesquisa no AD, para cada pessoa sem vínculo, pelo `displayName`.
  A busca é feita no servidor, em lote, respeitando o limite de consultas por minuto (rate limit).
  O resultado de cada pessoa é:
  - **match único exato** (nome normalizado igual): pré-selecionado;
  - **vários candidatos ou match parcial**: o admin escolhe;
  - **nenhum**: fica para busca manual.
- O botão **"Confirmar selecionados"** cria os vínculos (`POST /api/admin/vinculos` em lote, com
  uma trilha de auditoria por vínculo). **Nada é vinculado sem confirmação.**

## 5. Modelo de dados (SQLite, criação idempotente no padrão `SchemaFolha` e `SchemaDivergencia`)

| Tabela | Campos principais | Observação |
|---|---|---|
| `SecoesBase` | `Codigo` (único), `Descricao`, `NormDescricao`, `Nivel` | Substituída a cada importação |
| `Titulares` | `Chapa`, `Nome`, `NormNome`, `CodigoSecao`, `Funcao`, `Situacao`, `Excluido` (bool) | Substituída a cada importação |
| `BaseGestorImportacao` | `ImportadaEm`, `Usuario`, `Arquivo`, contagens | Histórico |
| `AcessosManuais` | `NormNome`, `Nome`, `NormSecoes` (lista), `IncluiSubordinadas`, `Motivo`, `ValidoAte` (date, nulo), `CriadoEm`, `CriadoPor` | Excluir = remover a linha |

A tabela `Vinculos` fica sem mudança (continua com SID único e NormNome único).

## 6. Arquivos envolvidos

- **Domínio:** `Domain/EscopoService.cs` (função única de escopo), novo `Domain/BaseGestorImportador.cs`,
  novo `Domain/HierarquiaSecao.cs` (regra do prefixo).
- **Dados:** novo `Data/SchemaAcessos.cs`, `Data/AppDbContext.cs` e `Data/HeStore.cs`.
- **API:** `Api/PainelEndpoints.cs` (`me`, `dados`, `divergencias`) e `Api/AdminEndpoints.cs`
  (`pessoas`, importação da base, acessos, sugestão e vínculo em lote, `evolucao`).
- **Serviços:** `Services/EvolucaoService.cs` e `Services/RelatorioService.cs` (catálogo e relatório
  de acesso, com a nova origem).
- **Front:** `wwwroot/admin/gestores.(html|js)` e `wwwroot/admin/import.(html|js)`.
- **Testes:** `tests/He.App.Tests` (unidade e API) e `tests/He.App.E2E` (fluxo do admin).

## 7. Fora de escopo
- Mudar o login, os papéis ou o grupo de auditores do AD.
- Vínculo automático no primeiro login (rejeitado em D2).
- Suspender o titular durante as férias (rejeitado em D6).
- Ler o mapa `BASE_GESTOR` (por nome de pessoa) para substituir o mapa mensal.
- Notificar o substituto por e-mail.
- Deploy em produção. Só acontece depois da validação no laboratório e do seu "ok" explícito.

## 8. Riscos e casos de borda
- **Seções sem correspondência entre o mês e a BASE** (2 em setembro): ficam visíveis só pela regra
  do mapa mensal. A prévia e a tela listam esses casos.
- **Homônimos:** a sugestão nunca vincula sozinha. Com vários candidatos, a escolha é obrigatória.
- **NormNome único em `Vinculos`:** se dois titulares tiverem o mesmo nome normalizado, o segundo
  vínculo dá conflito (409). Isso é tratado com mensagem clara. Na base atual há 0 casos.
- **DG:** o prefixo `16.0.0` cobre só o ramo da Diretoria Geral (12 seções), não a DIT. Esse é o
  comportamento esperado pela hierarquia. Se a DG precisar ver tudo, deve estar no grupo de
  auditores.
- **LGPD:** a expansão dá acesso a dado pessoal de mais pessoas, mas dentro da finalidade (gestão da
  própria equipe). Toda concessão manual exige motivo e fica auditada. As novas tabelas não guardam
  dado de colaborador além do nome e da chapa do titular. Vale atualizar `docs/PRIVACY.md` (bases de
  acesso).

## 9. Verificação de ponta a ponta (laboratório)
1. `dotnet test` verde no contêiner do SDK. Testes novos para:
   - a regra do prefixo (casos SUAT, SEHIG, DG, código inválido);
   - a união das três fontes;
   - a expiração em D e D+1 no fuso configurado;
   - o importador (formato válido, aba ausente, código inexistente);
   - os endpoints (403 para expirado, sem vazamento entre seções).
2. Reconstruir o laboratório a partir da branch e importar, nesta ordem:
   - a competência `EXTRAS_COM_GESTORES.xlsx`;
   - a folha (REL 03 a 08);
   - as divergências;
   - a `BASE_GESTOR_ATUALIZADA_10.2026.xlsx`.
3. Aba Gestores: 81 titulares listados, "Sugerir contas AD" e confirmação de pelo menos 1 encarregado
   e 1 coordenador reais.
4. Login com a conta desse encarregado. `/api/dados`, `/api/divergencias` e a evolução mostram **só**
   o SEHIG (ou a seção dele). O coordenador vê a própria seção e as subordinadas.
5. Criar um acesso manual com fim ontem: negado. Com fim hoje: liberado. Excluir: negado na próxima
   requisição.
6. Regressão: um gestor que já tinha acesso vê exatamente as mesmas seções de antes (comparar as
   contagens antes e depois).
7. Revisão adversarial do diff (subagente com contexto limpo) antes de pedir o deploy.

## 10a. Ajustes feitos na implementação (10/11/2026)
- **Excluir acesso manual não remove o vínculo AD.** A pessoa sem nenhuma fonte de escopo cai
  em "sem acesso" (`/api/me` → `semVinculo`, `/api/dados` → 403). Isso é mais simples e evita
  apagar um vínculo que outra fonte (mapa de outro mês, titular) ainda use.
- **A expiração não gera evento próprio na auditoria.** A lista mostra Vigente/Expirado e a
  concessão (com data de fim) já fica auditada.
- **Data de fim no passado é recusada** na criação (400). O passo 9.5 é validado com relógio
  controlado nos testes (D e D+1), não criando acesso já vencido.
- **"Adicionar acesso" seleciona a pessoa pela busca no AD.** Titular da base sem conta usa o
  vínculo em lote.
- **Desligado na planilha** (situação com DEMIT/DESLIG/RESCI/EXONER) entra marcado como
  excluído, sem acesso (fail-closed), com aviso.
- **Evolução:** o escopo por seção vale só para titular e acesso temporário. Para gestor do mapa
  mensal continua a regra por nome em cada linha da folha, para não herdar linhas antigas de
  outro supervisor (regressão apontada na revisão adversarial).
- **LGPD:** a exportação e a anonimização passaram a cobrir `Titulares` e `AcessosManuais`
  (`docs/PRIVACY.md` atualizado).
- **Sugestão AD:** a listagem é fatiada pelo prefixo do login, porque no Linux o AD corta em
  1.000 contas sem erro. Tem rate limit por auditor e uma única listagem concorrente, com cache
  de 10 minutos.
- **Relatório de acesso:** inclui titulares e acessos temporários vigentes. Nº de seções e
  extras na área seguem o escopo efetivo (mesma regra do painel). Os níveis ganham
  "Titular (RH)" e "Temporário".
- **AD (10/11/2026):** a conta de serviço `svc-painel-he` foi removida do grupo de auditores
  `horas-extras`. Ela só consulta o AD e não deve conseguir entrar como auditor. Também saíram
  duas contas desativadas.

## 10. Confirmado pelo operador (10/11/2026)
- **Fuso do hospital:** UTC−4 (`America/Manaus`) para a data de fim.
- **Secretários (2):** entram como titulares, com acesso à própria seção (SEGER).
- PRD aprovado para implementação.
