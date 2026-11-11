# Ledger de execução — até o Gate de 15/11/2026

> Fonte de decisão: `STATUS.md` (raiz do projeto). Ordem da auditoria: `specs/2026-11-01-auditoria-agencia-melhores-praticas-2026-2027.md` §6.
> Fluxo: sequencial, um implementador `haiku-implementer` (Haiku 5.5) por tarefa, gate de revisão do orquestrador (Opus) antes da próxima.
> Hospedagem: **Vercel** (decisão do operador, 01/11; conferir termos do plano para uso comercial).

| ID | Tarefa | Quem | Status | Evidência / gate |
|---|---|---|---|---|
| T1 | `STATUS.md` fonte única + banner "superado" nos docs contraditórios | Opus | **done** | `STATUS.md` + 9 banners |
| T2 | Calculadora: restaurar `b40bb5a` como versão canônica (66/66 testes, 0 erros no worktree) | Opus (git, sem código) | **done** | `f39cd43`: vitest 66/66, check 0, build ok, e2e 5/5 |
| T3 | Calculadora: campo `origem` (UTM/src) no lead + checkbox de consentimento de marketing separado + link de privacidade | Haiku | **done** | calculadora `e87718e`: npm test 82/82, astro check 0 erros (gate Opus revisou o diff) |
| T4 | Calculadora: política de privacidade completa (controlador, base legal, Resend/Vercel, art. 33, retenção, canal) + "blindagem" no vocabulário proibido + guarda e2e usando a lista completa | Haiku | **done** | calculadora `cadacd9`: npm test 109/109, e2e 6/6; placeholders [RAZÃO SOCIAL], [CNPJ], [CANAL DE CONTATO] pendentes do operador; revisão jurídica pendente |
| T5 | Calculadora: headers de segurança/CSP (vercel.json) + honeypot e limite simples em `/api/lead` | Haiku | **done** | calculadora `8f2cc9f` + correção `d179653` (limite usa último x-forwarded-for): npm test 128/128, build ok, e2e 6/6. Pendente: hashes de script na CSP precisam ser regenerados a cada upgrade do Astro/Preact; header não testado na Vercel real |
| T6 | Calculadora: GitHub Actions (build, check, vitest, e2e) — arquivo pronto; remote é ação do operador | Haiku | **done** | calculadora `f94e0aa` (.github/workflows/ci.yml, validado por YAML); não executado no GitHub (sem remote) |
| T7 | Mockup estático do Kit com dados fictícios (modelos Luminous/Volta/GenLabs) — para entrevistas e pré-venda | Haiku | **done** | horas_extras `7891d01` (docs/produto/mockup-kit/index.html): 0 termos proibidos, html-validate ok, renderiza em 390px e 1280px. Pendente: decisão Inter vs. regra taste-skill "sem Inter" |
| T8 | `_venda/`: remover promessas indevidas (lista da síntese §6.4) | Haiku | **done** | horas_extras `2a15348`. Sobraram, fora da lista: "Relatório PDF 48h" e "PDF em 2 dias úteis" (PROPOSTA), "Reembolso 100%" (FAQ), "ajuste grátis"; operador decide a redação |
| T9 | Kit de validação: roteiro de entrevista, sequência pós-compra, convite beta tester, checklist fiscal e de titularidade | Opus | **done** | `docs/produto/KIT-VALIDACAO-GATE-15-11.md` |

## Ações do operador (não automatizáveis)
- Confirmar preço (proposta: R$ 67) e gate G1 (proposta: 10 cadastros com origem + 3 respostas qualificadas).
- Titularidade do He.App e origem do `calculo.ts`: declaração datada + leitura do contrato.
- Fiscal: quem emite nota e de que tipo (Sebrae/prefeitura); taxa oficial da Kiwify.
- Criar repo privado no GitHub + `git remote add` + push; projeto Vercel + env do Resend; conta Kiwify.
- Fazer 6–8 entrevistas (roteiro em T9).

## Log
- 01/11 21:41 — Worktree `b40bb5a`: vitest 66/66, astro check 0 erros. Decidido: `b40bb5a` é canônica; reescrita `5741ddc..721e241` descartada.
- 01/11 21:45 — T2 feita pelo Opus via git (restauração, sem programação). Remendos guardados em `stash@{0}`.
- 01/11 21:50 — `haiku-implementer` criado em `.claude/agents/`; só carrega após reiniciar a sessão. T3–T8 aguardam.
- Nota: calculadora usa **Preact**; shadcn/ui é React+Radix → avaliar shadcn só no build do Kit (se feito em React), não na isca.

## ESTADO (02/11/2026, após execução T3–T8)
- Todas as tarefas de código T1–T9 estão **done**, cada uma com gate de revisão do orquestrador (diff lido + testes reexecutados).
- Calculadora-ec141 (master): `e87718e` T3 → `cadacd9` T4 → `8f2cc9f` + `d179653` T5 → `f94e0aa` T6. Testes: 128 unitários, 6 e2e, astro check 0 erros, build ok.
- horas_extras (docs/parecer-agencia-cenario-c): `7891d01` T7 (mockup) → `2a15348` T8 (_venda).
- Stash `stash@{0}` na calculadora ("remendos-sessao-2026-11-01"): NÃO aplicado, intacto. Descartar só com aprovação do operador.
- Não feito, por ser ação do operador: push/remote no GitHub (T6 não rodou no CI), projeto Vercel, env Resend, conta Kiwify, titularidade (B5), decisão fiscal (B6), entrevistas.

## Pendências técnicas abertas (não bloqueiam a isca, mas precisam de decisão)
- CSP com hashes fixos de script (`vercel.json`): regenerar a cada upgrade de Astro/Preact, ou o site para de hidratar em produção. Considerar automatizar.
- Headers de segurança não foram testados na Vercel real (e2e não aplica `vercel.json`).
- Limite de taxa por IP é por instância serverless: teto real é maior que 5/10min. Exige armazenamento compartilhado para ser efetivo.
- Revisão jurídica da política de privacidade pendente; placeholders `[RAZÃO SOCIAL DO CONTROLADOR]`, `[CNPJ]`, `[CANAL DE CONTATO]` a preencher pelo operador.
- Mockup: fontes Bricolage/Inter/Space Mono não embutidas (fallback offline). Conflito Inter vs. regra "sem Inter" do taste-skill não decidido.
- `_venda/PROPOSTA-COMERCIAL.md` e `FAQ-CLIENTE.md` ainda trazem "Relatório PDF 48h", "PDF em 2 dias úteis", "Reembolso 100%", "ajuste grátis": decisão do operador sobre a redação.
- Preço R$ 67 e meta do gate de 15/11 seguem como propostas pendentes de confirmação.
