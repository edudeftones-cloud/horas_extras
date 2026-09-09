# Checklist de go-live — Painel de Horas Extras (homologação)

Checklist preenchível para o operador humano durante a homologação real. Nenhum dado sensível
aqui: credenciais, contas e nomes reais entram somente no `.env` (nunca versionado) ou em
canais seguros — este arquivo usa apenas placeholders.

- Referencia de passos de infra: `deploy/GUIA-DEPLOY-EASYPANEL.md`.
- Template de variáveis: `deploy/.env.exemplo`.
- Especificação e decisões de negócio: `docs/superpowers/specs/2026-09-09-painel-he-gestores-design.md`.
- Plano do projeto: `docs/superpowers/plans/2026-09-09-painel-he-gestores.md`.
- Baseline local já provado (Task 13): `docs/superpowers/plans/nota-ponta-a-ponta.md`.

## Como rodar este checklist

1. Preencher cada item `- [ ]`/`- [x]` conforme for executado; anotar observação/falha ao lado.
2. Itens marcados `PENDING-INFRA` dependem de infraestrutura de homologação (EasyPanel, AD
   real `chs.local`, contas reais) e não podem ser executados no ambiente de desenvolvimento.
3. `PENDING` indica item de negócio/contratação sem dono ainda.
4. Ao concluir cada bloco, registrar a data e o resultado (go/no-go) na caixa do bloco.
5. Manter este arquivo SEM dados sensíveis ao commitar.

---

## Step 1 — Subir o contêiner em homologação (EasyPanel)

**Status: PENDING-INFRA** (requer ambiente EasyPanel com acesso ao AD real — não executável localmente).

Data de execucao: ____

- [ ] Projeto EasyPanel criado a partir do repo (usa `deploy/Dockerfile`) com volume `he-data` em `/data` (GUIA secao 1).
- [ ] `/data` gravavel pelo uid nao-root da imagem (1654) — se preciso: `docker run --rm -v he-data:/data alpine chown -R 1654:1654 /data`.
- [ ] FQDN do app apontado para o servico na porta 8080; proxy TLS do EasyPanel encerrando HTTPS (GUIA secao 2).
- [ ] `ALLOWED_HOSTS` = FQDN exato (allowlist anti DNS-rebinding) (GUIA secao 2).
- [ ] `FORWARDED_PROXY_IP` = IP do proxy EasyPanel definido no `.env` (anti-spoofing de `X-Forwarded-*`) (GUIA secao 2).
- [ ] HSTS habilitado no proxy (se suportado) (GUIA secao 2).
- [ ] `.env` preenchido a partir de `deploy/.env.exemplo` com valores reais — NUNCA versionar (GUIA secao 3):
      `LDAP_SERVER=<dc>:636`, `LDAP_DOMAIN`, `LDAP_BASEDN`, `LDAP_SEARCH_USER`/`LDAP_SEARCH_PASSWORD`
      (conta de busca `svc-painel-he`), `LDAP_GRUPO_AUDITORES`, `ALLOWED_HOSTS`, `CONTATO_RH`, `FORWARDED_PROXY_IP`.
- [ ] CA raiz interna do AD montada/confiavel no contêiner (ex.: `SSL_CERT_FILE=/certs/ca-raiz.pem`) — sem isso o bind TLS falha (fail-closed) (GUIA secao 3).
- [ ] Servico reiniciado apos cada alteracao de `.env` (GUIA secao 3).

Observacoes: ____

Go/No-go (parcial): ____

---

## Step 2 — Smoke test com usuario real do AD (`chs.local`)

**Status: PENDING-INFRA** (requer DC real e contas AD reais — nao executavel localmente).

Data de execucao: ____

Conectividade LDAPS (go/no-go antes de abrir aos usuarios) — GUIA secao 4:

- [ ] De dentro do contêiner (ou do host de homologacao): `openssl s_client -connect <dc>:636` conecta.
- [ ] Certificado do DC valida com a CA raiz carregada (sem `verify error`) (GUIA secao 4).
- [ ] Se falhar LDAPS (cert/porta): registrar a falha aqui como bloqueio (go/no-go). ____

Fluxo de login (GUIA secao 5 e 8) — usar conta AD real e ativa; o DI em `Production` resolve SEMPRE o
`LdapLoginService` real (`Auth:DevLdap:Enable` e ignorado fora de Development):

- [ ] Abrir `https://<fqdn>/` → redireciona para `/login.html` (pede login).
- [ ] Login valido com conta do grupo auditor → painel abre; home do auditor mostra a area admin.
- [ ] Membro do grupo auditor ve Administracao (`/admin/...`).
- [ ] Gestor (auditor via grupo `CHS\Auditores_HE` OU usuario com papel auditor listado na config) autentica.
- [ ] Conta sem vinculo na competencia ativa ve `sem-acesso.html` (sem dados) — GUIA secao 8.
- [ ] Gestor autenticado so recebe dados da propria area (`no-store` nas respostas de dados) — GUIA secao 8.
- [ ] Trilha registra o login (auditoria). — GUIA secao 5.
- [ ] Logout funciona (sessao/cookie invalidados) — GUIA secao 8.
- [ ] `GET /api/admin/backup` gera arquivo SQLite em `/data/backups` e registra `AuditoriaAdmin` (Acao=backup); gestor nao-auditor recebe 403 (GUIA secao 7/8).

Observacoes: ____

Go/No-go: ____

---

## Step 3 — Importar a planilha real da competencia

**Status: PENDING-INFRA** (requer planilha real da competencia em homologacao e sessao de auditor).

Data de execucao: ____

Baseline local ja provado (Task 13, ambiente dev com a planilha real `Setembro/2026`):
64 secoes / 3.327 lancamentos / 0 erros / 0 avisos / 0 orfaos / 45 lideres no relatorio.
O import em homologacao deve reproduzir esses numeros (salvo competencia diferente — conferir).

- [ ] Pela UI admin (`/admin/import.html`), importar o `.xlsx` da competencia corrente (GUIA secao 6).
- [ ] Resumo do import confere com o esperado: ~64 secoes, ~3.327 lancamentos, 0 erros. Valor observado: secoes=____, lancamentos=____, erros=____, avisos=____, orfaos=____.
- [ ] Relatorio em `/admin/relatorio.html` lista ~45 lideres. Valor observado: ____.
- [ ] Status dos lideres corretos na competencia ativa (ex.: antes de qualquer vinculo, `Sem vinculo AD`).
- [ ] Exportar o relatorio `.xlsx` e conferir que baixa com as linhas esperadas (GUIA secao 8).
- [ ] Backup restaurado abre com `PRAGMA integrity_check` = `ok` (GUIA secao 7, teste de restore).

Observacoes: ____

Go/No-go: ____

---

## Step 4 — Suite completa de testes

**Status: DONE**

Data de execucao: 2026-09-09 (ambiente de desenvolvimento local).

Comando: `dotnet test HePainel.sln --nologo -v q` (`dotnet` 10.0.401; `$env:PATH = "$env:USERPROFILE\.dotnet;$env:PATH"`).

Resultado (1 projeto de teste, `He.App.Tests.dll`, net10.0):

- Total: 71 | Aprovados: 71 | Falhas: 0 | Ignorados: 0 | Duracao: ~3 s.
- Saida exata: `Aprovado!  - Com falha: 0, Aprovado: 71, Ignorado: 0, Total: 71, Duracao: 3 s - He.App.Tests.dll (net10.0)`.
- Warnings de build/teste: nenhum observado.

[ ] Suite verde confirmada no dia da homologacao (repetir o comando no ambiente de homologacao antes do go final): resultado ____.

---

## Step 5 — Checklist preenchido + commit final

**Status: DONE** (este documento foi criado e committado em 2026-09-09; blocos 1–3 e 6 permanecem abertos acima/abaixo).

- [x] Checklist criado em `docs/superpowers/plans/checklist-go-live.md` sem dados sensiveis (placeholders apenas).
- [x] Commit final registrado no git (historia do repo).
- [ ] Reabrir e preencher os blocos PENDING-INFRA/PENDING conforme a homologacao avancar; marcar datas e go/no-go.

---

## Step 6 — Resumo ao cliente e proximos passos (itens §15 do spec)

**Status: PENDING** (itens de negocio/TI sem dono resolvido; necessario cobrir antes do uso em cobranca).

Referencia: `2026-09-09-painel-he-gestores-design.md` secao 15 (Questoes em aberto).

- [ ] Grupo AD real `CHS\Auditores_HE` existe? Quem administra? (spec §15.1).
- [ ] Conta de busca `svc-painel-he` criada com permissao minima de leitura; senha no `.env` (spec §15.2).
- [ ] FQDN/dominio publico do app no EasyPanel definido e politica de VPN/remoto acordada (spec §15.3).
- [ ] Base DN/OU de usuarios otimizada; grupos aninhados relevantes mapeados (spec §15.4).
- [ ] Endereco LDAPS do DC e confianca do certificado AD no contêiner resolvidos (spec §15.5).
- [ ] Padrao displayName AD vs. planilha validado; campo estavel (ex.: employeeID/chapa) para casar; plano B definido (spec §15.6).
- [ ] Calendario de importacao definido: quem importa/ativa a competencia e quando (spec §15.7).
- [ ] Comunicado formal aos gestores + canal de duvidas (modelo em `deploy/MODELO-COMUNICADO.md`) (spec §15.8).
- [ ] LGPD/retencao: prazos, base legal e politica de backup validados com DP/DPO (spec §15.9).
- [ ] Volume persistente e politica de backup/retencao no EasyPanel acordados (spec §15.10).
- [ ] Resumo ao cliente entregue com estes proximos passos e donos nomeados.

Observacoes: ____
