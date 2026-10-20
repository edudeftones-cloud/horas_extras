# Acordo de Tratamento de Dados (DPA) — Template

> **STATUS: TEMPLATE, NÃO ASSINADO E NÃO REVISADO POR JURÍDICO.**
> Este arquivo é um esqueleto técnico para acelerar a redação do contrato — **não é peça
> jurídica**. Toda cláusula marcada `<<PENDENTE>>` exige decisão das partes. Os anexos I e
> II, sim, refletem o sistema real e foram levantados do código.
>
> Não submeta este documento a um cliente sem revisão jurídica.

**Base:** Lei nº 13.709/2018 (LGPD)

---

## 1. Partes e papéis

- **Controlador:** `<<PENDENTE: razão social, CNPJ, endereço>>`
- **Operador:** `<<PENDENTE: razão social, CNPJ, endereço>>`
- **Vigência:** `<<PENDENTE>>` · **Foro:** `<<PENDENTE>>`

O Controlador decide as finalidades e os meios do tratamento; o Operador trata os dados
pessoais exclusivamente conforme instrução documentada do Controlador.

## 2. Objeto

Operação do Painel de Horas Extras: apuração de horas extras, conferência contra folha de
pagamento e identificação de divergência de jornada, a partir de planilhas fornecidas pelo
Controlador e de identidade provida pelo Active Directory do Controlador.

## 3. Obrigações do Operador

1. Tratar os dados apenas para as finalidades do Anexo I.
2. Manter as medidas de segurança do Anexo II.
3. Não compartilhar com terceiro sem autorização escrita do Controlador.
4. Comunicar incidente de segurança ao Controlador em até `<<PENDENTE: prazo, usualmente
   24h ou 48h>>` da ciência.
5. Auxiliar o Controlador no atendimento a requisição de titular e de autoridade.
6. Eliminar ou devolver os dados ao fim da vigência, conforme cláusula 7.
7. Manter registro das operações de tratamento.

## 4. Subprocessadores

`<<PENDENTE: listar, ou declarar que não há.>>` Hoje a aplicação não envia dado a serviço
externo; o banco é local, em volume persistente. Resta definir se o provedor de hospedagem
é considerado subprocessador.

## 5. Transferência internacional

Não há. `<<PENDENTE: confirmar que a hospedagem é no Brasil.>>`

## 6. Direitos do titular

O Operador disponibiliza ao Controlador os mecanismos de exportação e anonimização
descritos no Anexo II. Prazo de atendimento: `<<PENDENTE>>`.

## 7. Término

Ao fim da vigência o Operador `<<PENDENTE: eliminar | devolver>>` os dados em até
`<<PENDENTE>>` dias, salvo guarda obrigatória por lei.

## 8. Auditoria

`<<PENDENTE: periodicidade e forma — o sistema mantém trilha de acesso e de operação
administrativa, que pode servir de evidência.>>`

---

## Anexo I — Dados e finalidades

Ver `docs/PRIVACY.md` §2, levantado das entidades persistidas. Em resumo: identificação
funcional (matrícula, nome, função, seção), dados de jornada, dados de remuneração de hora
extra, identidade AD e trilhas de acesso/auditoria. **Sem** dado sensível, biométrico,
financeiro pessoal ou de geolocalização.

**Categorias de titulares:** colaboradores com hora extra apurada na competência e gestores
usuários do painel.

## Anexo II — Medidas de segurança

Implementadas e verificáveis no código:

| Medida | Onde |
|---|---|
| Autenticação AD via LDAPS, TLS obrigatório (*fail-closed*) | `Identity/LdapLoginService.cs`, `Program.cs` |
| Autorização por escopo hierárquico (gestor vê só a própria área) | `Domain/EscopoService.cs` |
| Antiforgery em toda escrita | `Api/AdminEndpoints.cs` (`ValidarAntiforgery`) |
| Validação de upload: tamanho, content-type e *magic bytes* | `Api/AdminEndpoints.cs` |
| *Rate limit* em upload e busca AD | `Api/AdminEndpoints.cs` |
| CSP estrita, sem inline | `Program.cs` |
| Sessão: 30 min de inatividade, teto absoluto de 8 h | `Program.cs` |
| `no-store` em resposta com dado pessoal | endpoints de dados |
| Trilha de acesso e de operação administrativa | `EventoAcesso`, `AuditoriaAdmin` |
| Purga automática por retenção | `Services/RetencaoAgendada.cs` |
| Exportação e anonimização de dado pessoal | `Api/DadosPessoaisEndpoints.cs` |
| Mascaramento de PII em log | `Observabilidade/PiiDestructuringPolicy.cs` |
| Backup com verificação de integridade | `Services/BackupService.cs` |

**Limitações declaradas** (não omitir em negociação): o banco **não** é criptografado em
repouso — a proteção é do volume e do sistema de arquivos; e a anonimização preserva a
matrícula, sendo portanto pseudonimização. Ver `docs/PRIVACY.md` §5 e §7.
