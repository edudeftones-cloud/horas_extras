# Nota de execução — Fase 2 (LGPD & Compliance)

- **Data:** 2026-10-20
- **Plano executado:** `docs/superpowers/plans/2026-10-20-fase2-lgpd-compliance.md`
- **Spec de origem:** `docs/superpowers/specs/2026-10-07-auditoria-comercial-design.md`, seção "Fase 2"
- **Commits:** `39abbfc` (fase completa) e `e255939` (anonimização atrás de flag)

Esta nota registra o **porquê** das decisões, que as mensagens de commit cobrem só em
parte: os desvios do plano e seus motivos, os achados da revisão adversarial, e o que foi
deliberadamente **não** corrigido. Segue o padrão de `nota-ponta-a-ponta.md` e
`nota-validacao-docker-local.md`.

## Progresso por task

Task 1 (export de dados pessoais): complete
  - src/He.App/Api/DadosPessoaisEndpoints.cs (novo), registrado no Program.cs
  - tests/He.App.Tests/Api/DadosPessoaisApiTests.cs (novo, 14 testes)
  - Build limpo (0 warnings), 129/129 testes
  - Decisao: aceita `sam` OU `chapa`, exatamente um. Colaborador sem vinculo AD so e
    alcancavel por chapa; exigir sam deixaria a maioria dos titulares sem direito de acesso.
  - Decisao: 404 para titular inexistente (nao 200 vazio) — confirma inexistencia sem ambiguidade.
  - Decisao: export cobre TODAS as competencias, nao so a ativa (teste cobre).
  - Seguranca: Sanitizar() no nome de arquivo — alvo vem de query string e vai para header
    HTTP (CRLF injection / path traversal). 4 casos testados.
  - Trilha: AuditoriaAdmin Acao="lgpd-export" com quem/de-quem, nunca o conteudo.

Task 2 (anonimizacao): complete
  - src/He.App/Services/AnonimizacaoService.cs + SalLgpd.cs (novos), endpoint POST /anonimizar
  - 11 testes. Transacao unica (anonimizacao parcial e pior que nenhuma).
  - DESVIO DO PLANO (deliberado): o plano mandava FALHAR O STARTUP sem Lgpd:HashSalt. Em vez
    disso o sal e auto-gerado e persistido em DataProtection:Path (/data/keys/lgpd-sal.bin,
    0600). Motivo: variavel de ambiente nova esquecida no deploy quebraria a ESTABILIDADE do
    pseudonimo em silencio (linhas ja anonimizadas deixam de agrupar com as novas) — e esse
    diretorio ja e volume persistente e ja guarda segredo da app. Config explicita
    (Lgpd:HashSalt) continua vencendo se o operador quiser controlar.
  - Aquecimento no startup: sal resolvido no boot e erro LOGADO (app nao cai). Sem isso uma
    config quebrada so apareceria na primeira anonimizacao, em producao, no momento em que
    alguem tenta atender pedido legal.
  - Verificado em container: sal 0600, 44 bytes, IDENTICO apos restart.
  - Limitacao documentada e testada: anonimizar por chapa NAO alcanca EventoAcesso (indexado
    por SAM). Teste explicito assegura eventos=0 nesse caminho.
  - Preserva matricula/minutos/horas/valor e a trilha AuditoriaAdmin de proposito. Resultado
    e PSEUDONIMIZACAO, nao anonimizacao irreversivel — declarado em docs/PRIVACY.md secao 5
    com <<PENDENTE>> para o DPO validar se atende ao pedido de eliminacao.

Task 3 (retencao automatica): complete
  - src/He.App/Services/RetencaoService.cs + RetencaoAgendada.cs (novos), 10 testes
  - AteProximaHora e funcao pura testada (incl. virada de mes e instante exato do alvo):
    delay fixo de 24h faria o horario derivar a cada restart do conteiner.
  - Guard: dias < 1 lanca (0 apagaria a trilha inteira). Teste confirma que nada e apagado.
  - Lancamentos de horas NAO entram no purge: objeto do contrato de trabalho, prazo e
    decisao de negocio (marcado <<PENDENTE>> em PRIVACY.md).

Task 4 (docs legais): complete, com bloqueio de negocio explicito
  - docs/PRIVACY.md, docs/DPA.md, SECURITY.md (novos) + endpoint /.well-known/security.txt
  - Tabela de dados levantada das ENTIDADES do codigo, nao redigida por analogia.
  - Todo campo que depende do controlador/DPO esta como <<PENDENTE: ...>>, nao inventado.
  - DESVIO DO PLANO (necessario): security.txt e ENDPOINT mapeado, nao arquivo em
    wwwroot/.well-known/. O PhysicalFileProvider exclui diretorio com prefixo "." por padrao
    (ExclusionFilters.Sensitive) — o arquivo estatico simplesmente nao seria servido.
  - Sem Security:Contact devolve 404 de proposito: security.txt com contato placeholder manda
    o pesquisador escrever para ninguem. 3 testes.

Task 5 (sanitizacao de PII em logs): complete
  - ACHADO DA AUDITORIA (Step 1, a entrega real da task): NENHUM dos ~30 call sites de log do
    projeto vaza PII hoje. Os logs registram linha/coluna, nome de competencia, IDs e caminhos.
    A policy e PREVENTIVA, nao remediativa — nao havia vazamento para corrigir.
  - src/He.App/Observabilidade/PiiDestructuringPolicy.cs (novo), 7 testes
  - Um teste documenta de proposito o LIMITE: string ja interpolada nao passa pela policy e
    vaza. Por isso template com placeholder e obrigatorio, nao estilo.
  - SamAccountName e Chapa ficam legiveis: identificador de correlacao de incidente, ja
    constam da trilha por exigencia legal.

## Verificacao (Docker)
- Build de producao: limpo, 0 warnings
- Testes: 160/160 (eram 115 no fim da Fase 1)
- Container: security.txt 200 sem autenticacao; /api/admin/dados/* -> 401 sem sessao;
  log em /data/logs; sal 0600 estavel entre restarts
- health/ready da 503 nesse container por LDAP inacessivel (sem AD) — comportamento
  fail-closed esperado, nao regressao

## Revisao adversarial da fase (veredito inicial: BLOCK) — correcoes aplicadas

O revisor com contexto limpo achou 6 HIGH. Todos tratados:

1. HOMONIMOS (wrong-person) — PROCEDIA. A resolucao por `sam` casava NOME normalizado
   (o vinculo AD nao guarda matricula), entao duas pessoas homonimas caiam no mesmo
   titular: export entregava dado de B a quem pediu o de A, e a anonimizacao (irreversivel)
   atingia o registro errado. Causa raiz agravante: a logica estava DUPLICADA em
   DadosPessoaisEndpoints e AnonimizacaoService.
   Correcao: extraido TitularService (resolucao unica, usada pelos dois) devolvendo
   ResolucaoTitular com flag Ambiguo. Export e anonimizacao respondem 409 listando as
   matriculas. 2 testes novos, incluindo um que confere que NADA foi alterado no 409.

2. Pseudonimo nao-deterministico — PROCEDIA. `chapas[0]` vinha de Distinct sem OrderBy.
   Corrigido com OrderBy no TitularService.

3. Colisao de pseudonimo — PROCEDIA. 6 hex = 24 bits; com ~10 mil pessoas a expectativa
   era ~3 colisoes, e colisao funde pessoas distintas em agregado por nome (o pseudonimo
   vai para o campo Nome). Agora 12 hex (48 bits). Teste assere o tamanho.

4. Chapa-only nao removia o vinculo AD nem alcancava eventos — PROCEDIA. Anonimizar por
   matricula deixava DisplayNameAD/ObjectSid/SAM intactos: a pessoa seguia identificada.
   O teste anterior ENSHRINAVA a limitacao em vez de cobri-la. Corrigido no TitularService
   (resolucao por chapa agora acha os vinculos pelo NormNome dos lancamentos). Mesmo fix
   resolve o export por chapa, que saia sem vinculo/eventos/auditoria.

5. SAM mantido em EventoAcesso — PROCEDIA. SAM do AD e quase sempre "nome.sobrenome",
   entao pseudonimizar so o DisplayName nao escondia a pessoa. Reavaliado: EventoAcesso e
   log de NAVEGACAO, nao trilha de obrigacao legal (essa e AuditoriaAdmin, preservada).
   Agora pseudonimiza SAM tambem. Teste invertido.

6. Purge apagava a trilha LGPD — PROCEDIA, e meus proprios docs se contradiziam
   (PRIVACY.md dizia 365 dias na secao 4 e "preservada" na secao 5). Purge agora exclui
   `Acao LIKE 'lgpd-%'`: e a prova de que o direito do titular foi atendido, que a LGPD
   exige o controlador poder demonstrar. Teste novo; nao havia cobertura nenhuma.

MEDIUM tratados:
- Batida1..4 e HTrab nao eram apagados, so `Horario` — incoerente com a propria
  justificativa ("jornada individual e dado pessoal"), sendo que as batidas SAO a jornada
  minuto a minuto. Agora apagados. Teste novo.
- Leitura fora da transacao: movida para dentro (reimportacao entre leitura e escrita
  poderia repor nome real em linhas nao visitadas).
- SalLgpd sobrescrevia em silencio um sal existente curto, destruindo o segredo que originou
  todos os pseudonimos gravados. Agora LANCA com mensagem acionavel e preserva o arquivo.
  Teste novo. Tambem: arquivo criado e chmod 0600 ANTES de escrever o segredo (janela de
  exposicao).
- security.txt tinha Expires recalculado por request (= "sempre agora+1 ano", nunca expira,
  anulando o campo na RFC 9116). Fixado no boot. Verificado em container: identico entre
  requests.
- PiiDestructuringPolicy ampliada: LancamentoDados, FolhaLancamentoDados,
  DivergenciaLancamentoDados (DTOs de import, caminho mais provavel de log de depuracao
  vazar) + Batidas/HTrab.

NAO corrigido, por ser decisao de negocio e nao defeito:
- Chapa preservada na anonimizacao => o resultado e PSEUDONIMIZACAO, nao anonimizacao
  irreversivel (art. 12). Mantido de proposito: a chapa e a chave que mantem os agregados
  coerentes. Declarado em PRIVACY.md secao 5 e SECURITY.md com <<PENDENTE>> para o DPO.
- Mesma pessoa com matriculas de grafia diferente (mudanca de nome): o sistema nao tem como
  detectar sem identificador estavel do AD (employeeID). O 409 NAO cobre esse caso, como o
  revisor corretamente observou. Mitigacao: as respostas de export e anonimizacao agora
  informam quais matriculas foram cobertas, para conferencia do operador. Documentado em
  PRIVACY.md secao 5 "Limites de identificacao do titular"; depende da pendencia spec 15.6.
- Plano pedia FALHAR O STARTUP sem sal. Mantida a divergencia (erro logado, app sobe) com
  aquecimento no boot, por decisao ja registrada acima.

Uma afirmacao do revisor que NAO procede: ele disse que a minha afirmacao de que nenhum call
site loga PII "precisa de grep antes de ser dada como fato". O grep foi executado (todos os
~30 call sites de Log* do src) antes da afirmacao, e e o que esta registrado na Task 5.

## Estado final
- Build de producao: limpo, 0 warnings
- Testes: 166/166
- Container: Expires estavel entre requests; sal 0600, 44 bytes; sem erro de startup

## Estado ao fim da fase

- Implantado em produção; `health/ready` com `sqlite` e `ldap` saudáveis.
- **Anonimização desligada** (`Lgpd__AnonimizacaoHabilitada=false`): é a única operação
  irreversível do sistema e a pergunta que define se ela está correta — se preservar a
  matrícula atende ao pedido de eliminação no contexto trabalhista — depende do DPO
  (`docs/PRIVACY.md` §5). Com a flag desligada o endpoint responde 503; o export não é
  afetado, por ser leitura.
- **`/.well-known/security.txt` responde 404** porque `Security__Contact` não foi definido.
  É deliberado: publicar com contato placeholder manda o pesquisador escrever para ninguém.
- 25 itens `<<PENDENTE>>` nos documentos legais aguardam jurídico/DPO. Correspondem a
  `checklist-go-live.md` §6.

## O que fica para a próxima fase

- **Identificador estável do AD (`employeeID`)**, pendência da spec §15.6. É o que resolve
  de vez a resolução de titular por nome: hoje homônimos caem num 409 que empurra o trabalho
  para o operador, e mudança de nome gera export incompleto que o sistema não detecta.
- **Índice por `Utc` em `EventoAcesso` e `AuditoriaAdmin`**: o purge faz varredura. Irrelevante
  no volume atual e o projeto usa `EnsureCreated` com patch idempotente, então mexer no schema
  sem necessidade traz mais risco que ganho. Registrado para quando o volume crescer.
