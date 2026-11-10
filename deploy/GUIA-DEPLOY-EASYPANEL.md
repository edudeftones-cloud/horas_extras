# Guia de deploy no EasyPanel — Painel de Horas Extras

Runbook passo a passo (checável) para subir o painel em contêiner Docker no EasyPanel,
atrás do proxy TLS. Em produção NÃO existe LDAP de desenvolvimento: o login valida contra o
Active Directory real via LDAPS (636) usando a conta de busca `svc-painel-he`.

Pré-requisitos de infra (spec §15): FQDN/domínio público do app, acesso ao DC `chs.local`
pela porta 636 a partir do host do contêiner, grupo AD `Auditores_HE`, conta de busca com
permissão de leitura, contato de RH e política LGPD/retenção validada com o DPO.

---

## 1. Criar o projeto e o volume persistente

- No EasyPanel, criar um projeto a partir deste repositório (usa o `deploy/Dockerfile`) ou
  enviar a imagem publicada.
- Criar o volume persistente `he-data` e montá-lo em `/data`.
- A imagem `aspnet:10` roda como usuário **não-root** (uid 1654). Garanta que `/data` seja
  gravável por esse uid — se o EasyPanel não permitir definir dono, rode uma vez:
  `docker run --rm -v he-data:/data alpine chown -R 1654:1654 /data`.

## 2. Configurar domínio e HTTPS (proxy TLS)

- Apontar o FQDN do app (ex.: `he.chs.local`) para o serviço na porta **8080**; o proxy TLS
  do EasyPanel encerra o HTTPS.
- `ALLOWED_HOSTS` deve conter exatamente o FQDN (allowlist anti DNS-rebinding; o app rejeita
  Host fora da lista com 400).
- **Forwarded headers restritos (importante):** o app NÃO usa `ASPNETCORE_FORWARDEDHEADERS_ENABLED`.
  Para o Kestrel confiar em `X-Forwarded-Proto`/`X-Forwarded-For` vindo do proxy, defina no
  `.env` ou o IP do proxy (`FORWARDED_PROXY_IP=<IP do proxy do EasyPanel>`) ou a sub-rede CIDR
  do proxy (`FORWARDED_NETWORK=<CIDR>`). Basta um dos dois: o `Program.cs` liga
  `UseForwardedHeaders` quando `KnownProxy` ou `KnownNetwork` é válido (anti-spoofing — spec A13). Sem
  isso, atrás do proxy o cookie pode não ser marcado `Secure`/a origem pode divergir.
- **Limite de login por IP (importante):** `/api/login` tem limite por IP
  (`Auth:Login:LimitePorIpPorMinuto`, padrão 60/min). Com `FORWARDED_PROXY_IP` (ou `FORWARDED_NETWORK`)
  preenchido, o `Program.cs` liga os forwarded headers e o limite é por cliente real. Sem nenhum dos
  dois, o app registra um aviso no startup ("limite de login por IP é global...") e o limite vira
  global para todo o painel. No EasyPanel, as variáveis equivalentes são
  `ForwardedHeaders__KnownProxy` (IP do proxy) e `ForwardedHeaders__KnownNetwork` (sub-rede CIDR).
  Use a sub-rede Docker do Traefik no `KnownNetwork`, nunca `0.0.0.0/0`, que aceitaria
  `X-Forwarded-For` forjado de qualquer origem.
- Habilitar HSTS no proxy, se suportado.

## 3. Preencher o `.env`

Copiar `deploy/.env.exemplo` para `.env` e preencher:
`LDAP_SERVER`, `LDAP_DOMAIN`, `LDAP_BASEDN`, `LDAP_SEARCH_USER`/`LDAP_SEARCH_PASSWORD`
(conta de busca `svc-painel-he`), `LDAP_GRUPO_AUDITORES`, `ALLOWED_HOSTS`, `CONTATO_RH`,
`FORWARDED_PROXY_IP`. **Nunca versionar o `.env`.** Reiniciar o serviço após alterar.

**Certificado LDAPS (CA interna).** Se o DC usa CA interna, o bind TLS falha até o contêiner
confiar na CA raiz. Montar a CA raiz como volume e instruir o app a confiar, por exemplo
definindo `SSL_CERT_FILE=/certs/ca-raiz.pem` (aponta para o bundle/CA) ou adicionando a CA ao
truststore do sistema no contêiner. Sem a confiança correta o login não funciona (fail-closed).

## 4. Verificar a conectividade LDAPS do contêiner

- De dentro do contêiner, testar a porta 636 até o DC (go/no-go antes de abrir aos usuários):
  `openssl s_client -connect dc01.chs.local:636` (se o contêiner tiver `openssl`) ou
  equivalente a partir do host.
- Confirmar que a CA raiz carregada valida o certificado do DC (sem `verify error`).

## 5. Primeira subida — login com conta real

- **Não** usar usuário de desenvolvimento: em `Production` o DI resolve sempre o
  `LdapLoginService` real (`Auth:DevLdap:Enable` é ignorado fora de Development).
- Acessar o FQDN e logar com uma **conta AD real e ativa que pertença ao grupo auditor**
  configurado. Verificar que a home do auditor abre e que a trilha registra o login.

## 6. Importar a planilha da competência e conferir o relatório

- Pela UI admin (`/admin/import.html`), importar o `.xlsx` da competência corrente.
- Conferir em `/admin/relatorio.html` que as seções/líderes casaram e exportar o relatório
  `.xlsx` (baixa com as linhas esperadas).

## 7. Backup diário + retenção + teste de restore

- **Mecanismo agendado (recomendado):** snapshot do volume `he-data` no próprio EasyPanel
  (cópia consistente do SQLite WAL) — agendar diariamente.
- O endpoint `GET /api/admin/backup` gera um snapshot íntegro via `VACUUM INTO` em
  `/data/backups/he_<timestamp>_<guid>.db` e baixa o arquivo. Ele exige sessão de **auditor**
  (cookie + o endpoint é da área admin); não há automação com credencial de serviço, então o
  uso típico é disparo manual por auditor ou a partir da UI/ferramenta que já possua sessão.
- **Retenção (LGPD):** definir política (ex.: manter N dias) e um job que apague backups
  antigos de `/data/backups` (e snapshots antigos no EasyPanel). Dados pessoais em repouso:
  volume criptografado se o host suportar.
- **Teste de restore:** pelo menos uma vez, abrir um backup gerado e conferir integridade —
  `PRAGMA integrity_check` deve devolver `ok` e o arquivo deve abrir com as tabelas/competência.

## 8. Smoke test (checklist)

- [ ] Abrir o FQDN → redireciona para `/login.html` (página pede login).
- [ ] Login real contra o AD funciona (auditor autentica).
- [ ] Auditor vê a área admin (`/admin/...`) com competência importada.
- [ ] Gestor sem vínculo na competência ativa vê `sem-acesso.html` (sem dados).
- [ ] Gestor autenticado só recebe dados da própria área (`no-store` nas respostas de dados).
- [ ] Relatório exporta `.xlsx` com as linhas esperadas.
- [ ] `/api/admin/backup` gera arquivo SQLite em `/data/backups` e registra `AuditoriaAdmin`
      (Acao = `backup`); gestor não-auditor recebe 403.
- [ ] Backup restaurado abre com `PRAGMA integrity_check` = `ok`.

## 9. Backup contínuo com Litestream (S3-compatível)

> Status em 10/11/2026: não configurado em produção — nenhum serviço Litestream no projeto.
> Ver `docs/PRIVACY.md` §4.

Opção documentada, não em uso. Se configurada, poderia complementar ou substituir o snapshot manual: replicação contínua do SQLite (WAL) para um bucket
S3-compatível, com restore point-in-time.

- **Subir com o sidecar** (inclui `deploy/docker-compose.backup.yml`):

  ```bash
  docker compose -f deploy/docker-compose.yml -f deploy/docker-compose.backup.yml up -d
  ```

- **Variáveis** no `.env`: `LITESTREAM_BUCKET`, `LITESTREAM_ENDPOINT` (vazio = AWS S3; MinIO = URL),
  `LITESTREAM_REGION`, `LITESTREAM_ACCESS_KEY_ID`, `LITESTREAM_SECRET_ACCESS_KEY`.
  Retenção padrão em `deploy/litestream.yml` = 720h (30 dias) — alinhar com o DPO.
- **Restore (point-in-time):**

  ```bash
  docker compose -f deploy/docker-compose.yml stop he-painel
  docker compose -f deploy/docker-compose.yml -f deploy/docker-compose.backup.yml run --rm \
    litestream restore -config /etc/litestream.yml -o /data/he-restore.db /data/he.db
  # valide: PRAGMA integrity_check = ok; depois troque o arquivo do volume e suba o app
  ```

- **Verificação:** `docker compose ... logs litestream` sem erros de replicação.
- O endpoint `GET /api/admin/backup` (VACUUM INTO) continua disponível para snapshots sob demanda.

## 10. Saúde (health checks)

- `GET /health/live` — processo vivo (sem auth).
- `GET /health/ready` — SQLite + alcançabilidade do LDAPS (sem auth; detalhes só em Development).
- Configure a sonda de prontidão do EasyPanel para `/health/ready`.

## 11. Deploy no EasyPanel como App service (via API) — executado

Instalação feita via API do EasyPanel (v2.33.2). Configuração final:

- **Projeto** `horas_extras` · **serviço** `he-painel` (App).
- **Fonte:** Git/SSH `git@github.com:edudeftones-cloud/horas_extras.git`, branch `main`, path `/`.
  - **Deploy key SSH read-only** por serviço (o token do GitHub do servidor não tem acesso ao repo
    privado). Gerar com `generateKey`/`getPublicKey` e adicionar a pública no repo como deploy key.
- **Build:** Dockerfile `deploy/Dockerfile` (multi-stage). A imagem runtime instala
  `libldap2` + `ca-certificates` (LDAPS no Linux) e a CA do AD via `update-ca-certificates`
  (arquivo `deploy/ad-ca.pem`).
- **Storage:** volume `he-data` em `/data`.
- **Domínio:** `horas-extras.chs.local` → serviço `he-painel`, porta **8080**, HTTP (`https:false`).
- **Env** (chaves ASP.NET): `AllowedHosts`, `Auth__Cookies__Secure=false` (HTTP),
  `Auth__Ldap__Server=srv-ad01.chs.local:636`, `Auth__Ldap__Domain`, `Auth__Ldap__BaseDn`,
  `Auth__Ldap__SearchUser=svc-painel-he@chs.local` (**UPN** — bind simple exige UPN ou `DOMÍNIO\user`),
  `Auth__Ldap__SearchPassword`, `Auth__Ldap__AuditoresGroups__0=horas-extras`,
  `Auth__Ldap__UseSsl=true`, `LDAPTLS_CACERT=/etc/ssl/certs/ad-ca.pem`,
  `ConnectionStrings__He=Data Source=/data/he.db`, `DataProtection__Path=/data/keys`,
  `Backup__Dir=/data/backups`, `App__ContatoRh`.
- **DNS:** criar registro **A** `horas-extras` → `172.16.1.27` na zona `chs.local` do **AD**
  (configurar no servidor/hosts não propaga para os clientes).
- **Backup:** o app roda `VACUUM INTO` agendado (24 h, retenção 30 dias) em `/data/backups`;
  o off-site é o **backup de volume do EasyPanel → S3** (configurar provider S3 + agendamento).
  **Status em 10/11/2026: não configurado em produção** — nenhum backup de volume agendado no
  EasyPanel e nenhum serviço Litestream; ver `docs/PRIVACY.md` §4.

Validação: `/health/ready` = Healthy (sqlite + ldap); páginas 200; CSP/headers presentes.

### Deploy de nova versão

- O deploy no EasyPanel é **manual** (não há publicação automática a partir do CI).
- Só fazer o deploy **depois que o CI estiver verde no commit** que será publicado
  (jobs `dotnet`, `e2e`, `secrets` e `image-scan`). Se o scan de imagem acusar CRITICAL, o
  job falha e o deploy não deve ser feito até a correção.

## 12. LDAPS no Linux (armadilhas resolvidas)

`System.DirectoryServices.Protocols` no Linux usa a **libldap nativa (OpenLDAP)**, o que exige:

1. **`libldap.so.2`** — ausente na `aspnet:10.0`. Instalar `libldap2` no Dockerfile
   (`RUN apt-get update && apt-get install -y --no-install-recommends libldap2 ca-certificates`).
2. **CA interna** — o OpenLDAP **não** usa o trust store do sistema por padrão e o callback
   `VerifyServerCertificate` do .NET é ignorado no Linux. Solução: instalar a CA na imagem
   (`COPY deploy/ad-ca.pem /usr/local/share/ca-certificates/ad-ca.crt` + `update-ca-certificates`)
   **e** apontar `LDAPTLS_CACERT=/etc/ssl/certs/ad-ca.pem` no ambiente.
3. **`ReferralChasing = None`** — o AD devolve referrals (ForestDnsZones/DomainDnsZones/Configuration)
   e o `SearchRequest` lança `DirectoryOperationException` ao tentar segui-los.
4. **Usuário de busca em UPN** — bind simple exige `svc-painel-he@chs.local` (o `sAMAccountName` puro
   dá "credencial inválida").

Diagnóstico: com `Diagnostico__ExporErros=true`, o 503 do `/api/login` inclui a exceção (usar só
durante troubleshooting; remover depois).

