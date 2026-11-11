# Política de Privacidade — Painel de Horas Extras

> **STATUS: MINUTA TÉCNICA, NÃO VIGENTE.**
> As seções de dados, finalidade, retenção e direitos refletem o que o sistema realmente
> faz — foram levantadas do código, não redigidas por analogia. Tudo marcado
> `<<PENDENTE>>` depende de decisão do controlador / DPO e **não pode ser preenchido por
> inferência**: política de privacidade com dado errado é pior que política ausente,
> porque cria obrigação que o sistema não cumpre.
>
> Itens pendentes correspondem a `docs/superpowers/plans/checklist-go-live.md` §6.

> Revisar com o DPO (versão técnica de 10/11/2026).

**Última atualização técnica:** 2026-11-10

---

## 1. Partes

- **Controlador:** `<<PENDENTE: razão social e CNPJ da entidade que decide o tratamento>>`
- **Operador:** `<<PENDENTE: definir se o fornecedor do painel atua como operador>>`
- **Encarregado (DPO):** `[PREENCHER: nome/contato]`

## 2. Dados pessoais tratados

Levantado das entidades persistidas (verificável em `src/He.App/Domain/Modelos.cs`,
`FolhaModelos.cs` e `DivergenciaModelos.cs`).

| Origem | Dados | Finalidade |
|---|---|---|
| Planilha de extras | matrícula (chapa), nome, função, seção, data, minutos | apurar horas extras por gestor |
| Extrato de folha | matrícula, nome, função, seção, evento, horas, valor | conferir o apurado contra a folha |
| Relatório de divergências | matrícula, nome, função, seção, data, turno, horário de jornada, batidas, tipo de divergência | identificar divergência de jornada (CLT) |
| Active Directory | `sAMAccountName`, nome de exibição, `objectSid`, grupos | autenticar e definir o escopo de acesso do gestor |
| Base de gestores do RH (`BASE_GESTOR`) | matrícula, nome, função de confiança, seção, situação (só a categoria Ativo / Afastado / Desligado) | definir quem é titular de função de confiança e o escopo hierárquico de acesso ao painel |
| Acessos temporários (admin) | nome, seções, motivo, data de fim, quem concedeu | liberar acesso a substituto (férias, licença) com prazo e trilha |
| Exclusões manuais de titular (admin) | matrícula (chave), nome normalizado, data da exclusão, quem excluiu | impedir que a próxima importação da BASE devolva o acesso de titular excluído a mão |
| Uso do painel | usuário, data/hora, página, recorte consultado | trilha de acesso |
| Operações administrativas | usuário, data/hora, ação, detalhe | trilha de auditoria |

**Não há** coleta de CPF, dado biométrico, geolocalização ou dado sensível na acepção do
art. 5º, II da LGPD.

A situação do titular na BASE_GESTOR é gravada **só como categoria** (Ativo, Afastado,
Desligado ou vazio). O texto original da planilha é lido na importação, porque a decisão de
acesso depende dele, mas não é persistido: ele pode revelar dado sensível (ex.: licença
maternidade).

## 3. Base legal

`<<PENDENTE: confirmar com o jurídico.>>` A leitura técnica é que o tratamento decorre da
**execução de contrato de trabalho** e do **cumprimento de obrigação legal** (CLT, controle
de jornada), não de consentimento — e por isso o sistema **não** implementa fluxo de
consentimento nem de revogação. Se o jurídico divergir dessa leitura, o sistema precisa
mudar, não só o documento.

## 4. Retenção

- Trilha de acesso (`EventoAcesso`) e trilha de operação administrativa
  (`AuditoriaAdmin`): **`Lgpd:RetencaoDias`**, padrão **365 dias**. Purga automática diária
  às `Lgpd:HoraPurgeUtc` (padrão 03:00 UTC), em `src/He.App/Services/RetencaoAgendada.cs`.
  Valor inválido ou acima de 3650 dias volta a 365, com aviso no log.
- **Exceção:** os registros de atendimento a direito do titular (ações com prefixo `lgpd-`:
  `lgpd-export`, `lgpd-anonimizar` e `lgpd-eliminacao-pedido`) **não são purgados**. São a prova de que o direito foi atendido, e a
  LGPD exige que o controlador consiga demonstrá-la; purgá-los junto com o resto da trilha
  deixaria a operação indefensável numa fiscalização. `<<PENDENTE: prazo próprio para esses
  registros, a definir pelo DPO.>>`
- **Exclusões manuais de titular** (`TitularesExcluidosManual`): mantidas enquanto a exclusão
  estiver em vigor, inclusive entre importações da BASE de gestores. São removidas quando o
  admin **reativa** o titular (`POST /api/admin/titulares/{id}/reativar`) ou quando a pessoa é
  anonimizada. Não passam por purga automática.
- Lançamentos de horas, folha e divergências: **sem purga automática**. São objeto do
  contrato de trabalho e o prazo é `<<PENDENTE: prazo de guarda definido pelo jurídico,
  considerando a prescrição trabalhista>>`.
- **Backups:** `VACUUM INTO` diário (`Backup:IntervaloHoras`, padrão 24 h) em `Backup:Dir`
  (`/data/backups`), **no mesmo volume do banco**. Retenção por `Backup:RetencaoDias`, padrão
  30 dias; a poda só remove arquivos `he_*.db`. Cada cópia passa por `PRAGMA integrity_check`;
  cópia reprovada é renomeada `.corrompido` (fora da poda, preservada para análise) e a
  execução falha com erro no log.
  - A chave correta é `Backup:RetencaoDias`. A antiga, `Backup:RetercaoDias` (typo herdado),
    segue aceita como alias, então ambientes existentes não precisam mudar.
  - **Não há cópia fora do servidor hoje.** Verificado no painel de hospedagem (EasyPanel) em
    10/11/2026: nenhum backup de volume agendado no projeto `horas_extras`, e nenhum serviço
    Litestream. Confirmado pelo operador: a instituição não tem armazenamento fora do
    servidor. O caminho S3 descrito no guia de deploy é opção documentada, não em uso. Perda
    do volume leva banco e backups juntos. `<<PENDENTE: decidir se haverá cópia externa e, se
    houver, seu prazo de guarda, com o DPO.>>`
  - Backup gerado **antes** de uma anonimização mantém o dado original até ser podado (até
    30 dias). A anonimização não alcança cópias já feitas.

## 5. Direitos do titular

Atendidos por endpoints administrativos (auditor autenticado), não por autoatendimento —
o titular exerce o direito via RH, que opera o painel:

| Direito | Como | Observação |
|---|---|---|
| Acesso / portabilidade | `GET /api/admin/dados/exportar?sam=` ou `?chapa=` | JSON com o histórico de todas as competências: lançamentos, folha, divergências, vínculo AD, trilha de acesso, funções de confiança, acessos temporários, exclusões manuais de titular e as entradas de `AuditoriaAdmin` sobre o titular: as gravadas com o SAM dele (inclusive vinculação e desvinculação de conta feitas por auditor, com o autor em `por=`) e as gravadas com o SAM de outro operador que identificam o titular nos segmentos iniciais do detalhe (`norm=`, `sam=` ou `chapa=` — p. ex. `conceder-acesso`, `revogar-acesso`, `excluir-titular`, `reativar-titular` e pedidos LGPD). O casamento é por segmento inteiro, então homônimo parcial (`norm=PAULO` × `norm=PAULO SILVA`) não entra; e campos livres posteriores (`motivo=`) não contam, para que um `; norm=OUTRO` digitado no motivo não atribua a linha a outra pessoa |
| Eliminação / anonimização | `POST /api/admin/dados/anonimizar` | exige `motivo`; preserva agregados e a trilha de auditoria; remove também as exclusões manuais de titular |
| Confirmação de tratamento | mesmo endpoint de acesso | 404 quando não há dado do titular |

Portal de autoatendimento do titular está fora do escopo atual (dependeria da visão
colaborador, Fase 5 da remediação).

### O que a anonimização faz e o que ela não faz

- **Substitui** nome e função por pseudônimo estável (`ANON-` + 12 hex) em extras, folha e
  divergências.
- **Apaga** a jornada individual nas divergências: horário contratual, as quatro marcações
  de ponto (`Batida1..4`) e as horas trabalhadas. O *fato* da divergência (tipo e data)
  permanece, porque é o que sustenta o indicador.
- **Remove** o vínculo com a conta AD (nome de exibição, `objectSid`, SAM), inclusive
  quando a anonimização é pedida por matrícula.
- **Remove** a linha da pessoa na base de gestores do RH (`Titulares`) e os acessos
  temporários concedidos a ela (`AcessosManuais`). Se uma BASE_GESTOR reimportada depois
  ainda listar a pessoa como titular, ela volta: é dado novo enviado pelo RH, e o pedido de
  eliminação precisa ser repassado ao RH para não reaparecer.
- **Pseudonimiza** os eventos de acesso do próprio titular (`EventoAcesso`, por SAM): SAM e
  nome de exibição. O SAM do AD costuma ser `nome.sobrenome`, então mantê-lo deixaria a
  pessoa identificada justamente nos registros de uso do painel.
- **Pseudonimiza o `Recorte`** de qualquer evento (inclusive de outros usuários) cujo
  conteúdo seja exatamente um dos nomes do titular, por comparação normalizada do valor
  inteiro. Os nomes considerados são as variantes que aparecem nas linhas de extras, folha e
  divergência do titular e nos vínculos AD.
  **Resíduo:** um recorte em que o nome aparece junto de outro texto não é tratado e
  permanece como está.
- **Preserva** matrícula, minutos, horas, valores e datas — sem isso o histórico de horas
  extras da seção mudaria retroativamente e os relatórios já emitidos deixariam de fechar.
- **Preserva** a trilha de operação administrativa (`AuditoriaAdmin`), que tem base legal
  própria — a prova de quem fez o quê, inclusive a própria anonimização. A base legal exata
  (obrigação legal / exercício regular de direitos) `<<PENDENTE: confirmar com o jurídico>>`.
- **Registra o pedido** de eliminação em `AuditoriaAdmin` (`lgpd-eliminacao-pedido`, só com
  os identificadores informados, sem o nome do titular) **mesmo quando a função está
  desligada**. Nesse caso a resposta é 503 e nenhum dado é alterado.
- **Consequência honesta:** por manter a matrícula, o resultado é **pseudonimização**, não
  anonimização irreversível no sentido do art. 12 da LGPD. Quem tiver acesso à base de RH
  consegue re-identificar pela matrícula. `<<PENDENTE: validar com o DPO se esse nível
  atende ao pedido de eliminação no contexto trabalhista, ou se é preciso um modo que
  descarte também a matrícula — o que inviabilizaria o histórico agregado.>>`

### Limites de identificação do titular

O vínculo AD guarda o **nome normalizado**, não a matrícula. Isso gera dois casos que o
sistema trata explicitamente em vez de adivinhar:

- **Homônimos / múltiplos contratos:** quando mais de uma matrícula corresponde ao usuário
  consultado, export e anonimização respondem **409** listando as matrículas e exigem que a
  operação seja repetida com `chapa`. Sem isso, o export entregaria o histórico de outra
  pessoa e a anonimização — que é irreversível — atingiria o registro errado.
- **Mudança de nome:** se a mesma pessoa tem matrículas com grafias diferentes, a busca por
  nome acha apenas uma. O export sai **incompleto** e a anonimização fica **parcial**, sem
  que o sistema tenha como detectar. Mitigação atual: a resposta de ambas as operações
  informa quais matrículas foram cobertas, para conferência pelo operador. Solução
  definitiva depende de um identificador estável vindo do AD (`employeeID`/chapa),
  pendência já registrada no `checklist-go-live.md` §6 (spec §15.6).

## 6. Compartilhamento

Não há compartilhamento com terceiros, subprocessador ou serviço externo: a aplicação roda
em infraestrutura própria e o banco é local (SQLite em volume persistente).
`<<PENDENTE: confirmar se o provedor de hospedagem é considerado subprocessador.>>`

## 7. Segurança

- Autenticação exclusivamente via Active Directory sobre LDAPS (TLS obrigatório,
  *fail-closed*: sem TLS a aplicação não sobe).
- Autorização por escopo hierárquico — o gestor só recebe dados da própria área.
- Respostas de dado pessoal com `Cache-Control: no-store`.
- CSP estrita, antiforgery em toda operação de escrita, *rate limit* em upload e busca AD.
- Sessão com inatividade de 30 min e teto absoluto de 8 h.
- Backup com verificação de integridade (`PRAGMA integrity_check`) e quarentena da cópia
  reprovada (ver §4, inclusive sobre a ausência de cópia externa).
- SQLite com `secure_delete=ON`: o conteúdo apagado é zerado nas páginas livres do arquivo do
  banco. Não alcança backups já gerados. Com WAL ativo, o conteúdo apagado pode permanecer no
  arquivo `-wal` até o próximo checkpoint.

### Limitação conhecida

O endpoint de exportação recebe o identificador do titular na *query string*
(`?sam=...`), conforme especificado. URL costuma aparecer em log de proxy, histórico de
navegador e cabeçalho `Referer`. A aplicação não registra a query em log (log de request do
ASP.NET Core está em `Warning`), mas a infraestrutura à frente dela pode. `<<PENDENTE:
decidir se o proxy do ambiente registra query string; se registrar, mover o parâmetro para
corpo de requisição.>>`

## 8. Incidente de segurança

Incidente é qualquer acesso não autorizado, vazamento, perda ou alteração de dado pessoal
do painel, inclusive em backup ou em log. O procedimento:

1. **Contenção:** suspender o acesso envolvido (conta AD, sessão, credencial de serviço).
   **Não existe bloqueio automático de retenção:** a purga diária (`RetencaoAgendada`) e a
   poda de backups (`BackupAgendado`) continuam rodando durante o incidente. Para preservar
   evidência é preciso agir manualmente: ajustar `Lgpd:RetencaoDias` e `Backup:RetencaoDias`
   para um valor que não apague o período investigado (o teto de `Lgpd:RetencaoDias` é
   3650; acima disso o sistema volta a 365), e copiar os backups para fora do volume antes
   que a poda os remova. Registrar a decisão tomada.
2. **Levantamento:** identificar dados, titulares, período e causa, cruzando as trilhas
   acima. O levantamento define o que é comunicado.
3. **Comunicação:** o Controlador comunica o incidente à ANPD e aos titulares em até
   **3 dias úteis** contados do conhecimento do incidente, conforme a Resolução CD/ANPD
   nº 15/2024. O fornecedor do painel, quando atua como operador, comunica o Controlador
   no prazo do DPA (cláusula 9).
4. **Registro:** todo incidente é registrado internamente, inclusive os que não exigem
   comunicação, com fatos, efeitos, medidas e justificativa.

- **Responsável pelo incidente:** `[PREENCHER: cargo/nome]`
- **Encarregado (DPO):** `[PREENCHER: nome/contato]`

## 9. Contato

`<<PENDENTE: canal para o titular exercer direitos — e-mail e prazo de resposta.>>`
