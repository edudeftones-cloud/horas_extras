# Painel de Horas Extras (He.Painel)

Painel interno para gestão de horas extras: cada gestor autentica com o usuário do Active
Directory (login por formulário, bind LDAPS) e enxerga **somente** os dados da própria área.
A área administrativa (auditores) importa a planilha da competência, vincula gestores e
acompanha relatórios de acesso com trilha de auditoria.

## Stack

ASP.NET Core (.NET 10) minimal API + auth por cookie (LDAPS/AD), EF Core + SQLite (WAL),
ClosedXML (importação/exportação .xlsx), front SPA estático (HTML/CSS/JS) em `wwwroot`,
xUnit + TestServer nos testes. Deploy em contêiner Linux (Docker) atrás de proxy TLS.

## Estrutura

```
src/He.App/            aplicação web (API + SPA + admin)
  Api/                 endpoints (auth, painel do gestor, admin)
  Data/                EF Core (AppDbContext, HeStore, pragmas SQLite)
  Domain/              regras puras (normalização, importador, escopo, sessão)
  Identity/            login LDAPS, SID, revalidação de auditor
  Services/            importação e relatório
  wwwroot/             login/painel/sem-acesso + páginas admin
tests/He.App.Tests/    testes unitários e de API (TestServer + identidades simuladas)
deploy/                Dockerfile, docker-compose, .env.exemplo,
                       GUIA-DEPLOY-EASYPANEL.md, MODELO-COMUNICADO.md
docs/superpowers/      spec e plano de implementação
```

## Comandos

```powershell
# PATH do SDK (instalação por usuário, sem admin)
$env:PATH = "$env:USERPROFILE\.dotnet;$env:PATH"

# build e testes
dotnet build HePainel.sln --nologo
dotnet test HePainel.sln --nologo

# rodar local (Development + DevLdap sem DC): login "admin"/qualquer senha é auditor;
# em appsettings.Development.json Auth:Cookies:Secure=false (HTTP local)
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet run --project src/He.App --urls http://localhost:5080
# abrir http://localhost:5080/login.html
```

## Referências

- Spec (v3, aprovada): `docs/superpowers/specs/2026-09-09-painel-he-gestores-design.md`
- Plano de implementação: `docs/superpowers/plans/2026-09-09-painel-he-gestores.md`
- Deploy no EasyPanel: `deploy/GUIA-DEPLOY-EASYPANEL.md`
- Modelo de comunicado aos gestores (LGPD): `deploy/MODELO-COMUNICADO.md`

## Variáveis de ambiente

| Variável | Uso | Default |
| --- | --- | --- |
| `ConnectionStrings__He` | Connection string SQLite | `Data Source=/data/he.db` |
| `DataProtection__Path` | Persistência das chaves de sessão | `/data/keys` |
| `Backup__Dir` | Diretório do backup admin (`VACUUM INTO`) | `/data/backups` |
| `Auth__Ldap__Server` | DC LDAPS (host:porta) | `dc01.chs.local:636` |
| `Auth__Ldap__Domain` | Domínio (UPN) | `chs.local` |
| `Auth__Ldap__BaseDn` | Base DN de busca | `DC=chs,DC=local` |
| `Auth__Ldap__SearchUser` / `...SearchPassword` | Conta de busca (bind após validação) | — |
| `Auth__Ldap__AuditoresGroups__0` | Grupo AD de auditores | `CHS\Auditores_HE` |
| `Auth__Ldap__UseSsl` | Obriga TLS no LDAP (fail-closed) | `true` |
| `Auth__DevLdap__Enable` | Login fake de desenvolvimento (só Development) | `false` |
| `Auth__Cookies__Secure` | Cookie somente HTTPS | `true` |
| `AllowedHosts` | Allowlist de Host (anti DNS-rebinding) | `localhost` |
| `App__ContatoRh` | E-mail de contato exibido ao usuário | — |
| `ForwardedHeaders__KnownProxy` | IP do proxy TLS confiável (liga forwarded headers restritos) | vazio (desligado) |
| `ForwardedHeaders__KnownNetwork` | Sub-rede CIDR do proxy (ex.: rede Docker do Traefik); alternativa ao `KnownProxy`. Nunca `0.0.0.0/0` | vazio (desligado) |

## Segurança

- **Cookie TLS:** por padrão `Auth:Cookies:Secure=true` (cookie só em HTTPS). Em dev sobre
  HTTP use `Auth:Cookies:Secure=false`; sessão com teto absoluto de 8h e sliding de 30min.
- **Forwarded headers restritos (anti-spoofing):** o app **não** usa
  `ASPNETCORE_FORWARDEDHEADERS_ENABLED`. Só confia em `X-Forwarded-*` quando
  `ForwardedHeaders__KnownProxy` é um IP válido (o do proxy TLS do EasyPanel), evitando
  forjar `RemoteIpAddress`/scheme e burlar lockout/origem.
- **LDAPS obrigatório:** `Auth:Ldap:UseSsl` precisa ser `true`; em produção nunca há login de
  desenvolvimento (DI resolve o serviço LDAP real).
- **Autorização por revalidação:** papel de auditor é revalidado contra o AD por request com
  cache curto e comportamento fail-closed (falha = nega). Dados de outra área nunca saem do
  servidor; respostas de dados usam `Cache-Control: no-store`.
- **Backup:** `GET /api/admin/backup` (auditor) gera snapshot SQLite consistente
  (`VACUUM INTO`) em `Backup:Dir`, com trilha em `AuditoriaAdmin`. Ver guia de deploy para
  agendamento, retenção (LGPD) e teste de restore.
