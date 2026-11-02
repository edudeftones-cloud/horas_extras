# Ledger de execução — até o Gate de 15/11/2026

> Fonte de decisão: `STATUS.md` (raiz do projeto). Ordem da auditoria: `specs/2026-11-01-auditoria-agencia-melhores-praticas-2026-2027.md` §6.
> Fluxo: sequencial, um implementador `haiku-implementer` (Haiku 5.5) por tarefa, gate de revisão do orquestrador (Opus) antes da próxima.
> Hospedagem: **Vercel** (decisão do operador, 01/11; conferir termos do plano para uso comercial).

| ID | Tarefa | Quem | Status | Evidência / gate |
|---|---|---|---|---|
| T1 | `STATUS.md` fonte única + banner "superado" nos docs contraditórios | Opus | **done** | `STATUS.md` + 9 banners |
| T2 | Calculadora: restaurar `b40bb5a` como versão canônica (66/66 testes, 0 erros no worktree) | Opus (git, sem código) | **done** | `f39cd43`: vitest 66/66, check 0, build ok, e2e 5/5 |
| T3 | Calculadora: campo `origem` (UTM/src) no lead + checkbox de consentimento de marketing separado + link de privacidade | Haiku | todo | testes novos verdes |
| T4 | Calculadora: política de privacidade completa (controlador, base legal, Resend/Vercel, art. 33, retenção, canal) + "blindagem" no vocabulário proibido + guarda e2e usando a lista completa | Haiku | todo | testes verdes |
| T5 | Calculadora: headers de segurança/CSP (vercel.json) + honeypot e limite simples em `/api/lead` | Haiku | todo | testes verdes |
| T6 | Calculadora: GitHub Actions (build, check, vitest, e2e) — arquivo pronto; remote é ação do operador | Haiku | todo | yaml válido |
| T7 | Mockup estático do Kit com dados fictícios (modelos Luminous/Volta/GenLabs) — para entrevistas e pré-venda | Haiku | todo | abre em file://, sem vocabulário proibido |
| T8 | `_venda/`: remover promessas indevidas (lista da síntese §6.4) | Haiku | todo | grep limpo |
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

## PONTO DE RETOMADA (01/11/2026, fim da sessão)
- Repo horas_extras: limpo. Último commit `18381a8` (isolamento Kit x He.App).
- Repo calculadora-ec141: limpo em `f39cd43` (versão canônica b40bb5a, 66/66 testes, e2e 5/5).
- Stash `stash@{0}` na calculadora ("remendos-sessao-2026-11-01"): remendos antigos, NÃO aplicar. Descartar só com aprovação do operador.
- Próximo passo: T3 (origem + consentimento), com `haiku-implementer`, uma tarefa por vez, com revisão do orquestrador antes da próxima.
- Pendências do operador: preço R$ 67 e meta de 15/11; titularidade (B5); fiscal e taxa Kiwify (B6); repo GitHub + Vercel + Resend; entrevistas.
