# Política de Segurança

## Versões suportadas

| Versão | Suporte |
|---|---|
| `main` (deploy corrente) | sim |
| branches de feature | não |

## Como reportar uma vulnerabilidade

Reporte **em canal privado**, nunca abrindo issue pública:

- **Contato:** `<<PENDENTE: e-mail de segurança>>`
- **Prazo de primeira resposta:** `<<PENDENTE: definir SLA>>`

Inclua, se possível: versão/commit, passos de reprodução, impacto observado e se a falha
exige sessão autenticada.

Não é necessário comprovar exploração em produção — descrição suficiente para reproduzir em
ambiente de teste basta. Pedimos que não execute teste que degrade o serviço ou acesse dado
real de colaborador.

## Escopo

Em escopo: autenticação e autorização, escopo hierárquico de dados, importação de planilha,
endpoints administrativos, endpoints de dado pessoal (LGPD), trilha de auditoria.

Fora de escopo: Active Directory e infraestrutura de rede do cliente, configuração do proxy
reverso, e achado que exija acesso administrativo prévio ao servidor.

## Decisões de segurança já tomadas

Registradas aqui para evitar relatório duplicado do que é comportamento deliberado:

- **LDAP sem TLS é proibido** — a aplicação lança na inicialização se `Auth:Ldap:UseSsl`
  for falso (*fail-closed*).
- **`X-Forwarded-*` não é confiado por padrão** — só quando
  `ForwardedHeaders:KnownProxy` ou `KnownNetwork` é configurado (anti-spoofing).
- **`AllowedHosts` é allowlist obrigatória** — mitiga DNS rebinding.
- **Detalhe de exceção nunca vaza ao cliente** fora de Development, mesmo com
  `Diagnostico:ExporErros=true`; o flag é ignorado em runtime e o startup avisa.
- **Matrícula é preservada na anonimização**, de propósito, para não corromper o histórico
  agregado — o resultado é pseudonimização, não anonimização irreversível. Ver
  `docs/PRIVACY.md` §5.
- **`sAMAccountName` e matrícula permanecem legíveis em log** — são o identificador de
  correlação de incidente e já constam da trilha por exigência legal. Nome, função e
  horário de jornada são mascarados
  (`src/He.App/Observabilidade/PiiDestructuringPolicy.cs`).
