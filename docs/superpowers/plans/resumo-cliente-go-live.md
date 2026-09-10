# Resumo ao cliente — Painel de Horas Extras (pré go-live)

- **Data:** 2026-09-10
- **Estado:** desenvolvimento concluído e testado; pendente **homologação** (EasyPanel + AD real) e
  **decisões de negócio/TI**.
- **Referências:** `checklist-go-live.md`, `2026-09-09-painel-he-gestores-design.md` (§15).

## 1. O que está pronto

- **Login por AD (LDAPS)** com sessão por cookie seguro; papel de auditor revalidado no AD (fail-closed).
- **Painel do gestor escopado por área** (diretoria/gerência/supervisão) — dados de outra área nunca
  saem do servidor.
- **Área administrativa (auditoria):** importação da planilha `.xlsx`, vínculo de gestores ao AD,
  relatório de acessos com trilha de auditoria e exportação `.xlsx`/CSV.
- **Régua de competência + "Painel do Dia"**: clique num dia abre um dashboard (KPIs, quebras por
  supervisão/gerência, tabela de colaboradores) para análise do gestor.
- **Rankings por nível** (diretoria/gerência/supervisão) sem duplicar líderes entre níveis.
- **Identidade visual 2026** (tokens, tipografia fluida, tema claro/escuro, logo CHS+AGIR), fontes
  próprias (sem CDN) e acessibilidade AA.
- **Segurança:** CSP estrita, headers de segurança, HTTPS/allowlist de host, backup.
- **Backup/DR:** snapshot `VACUUM INTO` sob demanda **e** replicação contínua com **Litestream** (S3).
- **Qualidade:** 71 testes de unidade/API e 26 testes E2E (Playwright + axe, sem falhas de a11y).
- **Observabilidade:** `/health/live` e `/health/ready` (banco + LDAP) para o EasyPanel.
- **CI:** pipeline no GitHub Actions (build, testes, E2E, varredura de segredos e de imagem).

## 2. O que falta (e de quem depende)

### 2.1 Homologação — infraestrutura (TI)
1. Subir o contêiner no **EasyPanel** (volume `he-data`, FQDN→8080, TLS, variáveis do `.env`).
2. Montar a **CA raiz do AD** no contêiner (sem isso o LDAPS falha por certificado).
3. Configurar **sonda de prontidão** para `/health/ready`.
4. **Smoke test** com usuário real do AD (login, escopo, logout, backup, relatório).
5. **Importar a planilha real** da competência e **testar o restore** (Litestream e/ou snapshot).
6. Provisionar o **bucket S3** e as credenciais do Litestream.

### 2.2 Negócio/TI (decisões e cadastros) — §15 do spec
- Grupo AD `CHS\Auditores_HE` (existe? quem administra?).
- Conta de serviço `svc-painel-he` (leitura mínima) e senha no `.env`.
- FQDN/domínio público e política de acesso remoto/VPN.
- Base DN/OU de usuários e grupos aninhados.
- Endereço LDAPS do DC e confiança do certificado.
- Padrão `displayName` (AD) × planilha; campo estável de casamento (ex.: chapa).
- Calendário de importação (quem importa/ativa e quando).
- **Comunicado aos gestores** + canal de dúvidas (`deploy/MODELO-COMUNICADO.md`).
- **LGPD/retenção**: prazos, base legal e política de backup (com o DP/DPO).

## 3. Próximos passos sugeridos (com dono)

| # | Ação | Dono sugerido | Depende de |
|---|---|---|---|
| 1 | Provisionar bucket S3 + credenciais | TI | — |
| 2 | Preencher `deploy/.env` de homologação | TI | itens §15 |
| 3 | Subir no EasyPanel + CA raiz + `/health/ready` | TI | 1, 2 |
| 4 | Smoke com AD real | TI + Gestão de Pessoas | 3 |
| 5 | Importar competência real + teste de restore | Gestão de Pessoas + TI | 4 |
| 6 | Comunicado aos gestores | Gestão de Pessoas | 4 |
| 7 | Validação LGPD/retenção | DP/DPO | 2 |
| 8 | Rodar suíte completa no dia do go-live | TI | 4 |

## 4. Critérios de go-live

- Login real no AD funciona; escopo por área comprovado; auditoria registrando acessos.
- Import da competência com os números esperados; relatório exportável.
- `/health/ready` saudável; backup replicando e **restore testado**.
- Itens de LGPD/retenção validados e comunicado enviado.

## 5. Riscos e mitigação

- **LDAPS/certificado:** falha de TLS bloqueia login — mitigado montando a CA raiz e validando
  `openssl s_client` antes de liberar.
- **Casamento de nomes (AD × planilha):** validar na homologação; plano B = casar por chapa.
- **Perda do host:** mitigado pelo Litestream (replicação externa).
