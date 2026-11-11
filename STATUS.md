# STATUS — Fonte única da verdade do produto

> **Regra:** se outro documento contradiz este, **este vale**. Atualizar aqui primeiro; os demais são histórico.
> **Última atualização:** 01/11/2026 · Ledger de execução: `docs/superpowers/LEDGER-execucao-2026-11.md`

## Decisões vigentes

| Tema | Decisão | Fonte |
|---|---|---|
| Rota | Produto low-ticket como **instrumento de teste de canais**, validado antes de construir | auditoria §6 |
| Isca grátis | Calculadora do Choque 5x2 (`_PROJETOS/calculadora-ec141`), versão canônica `b40bb5a` restaurada em `f39cd43` | ledger T2 |
| Front-end | **Kit Choque 5x2 por Setor** (agregado, sem dado pessoal, web estática) | síntese §1 |
| Preço do Kit | **R$ 67** — *proposta, aguarda confirmação do operador*. Testes R$ 47 / R$ 97 em janelas sequenciais | síntese §2 |
| Order bump | Planilha mensal por setor, R$ 19 | síntese §2 |
| Upsell | Diagnóstico R$ 490, CTA contextual pós-relatório (≥ R$ 25k/mês ou > 100 colab.; nunca para jornada ≤ 40h) | síntese §2 |
| Topo | Implantação He.App sob proposta — **bloqueado por titularidade** | síntese §6.2 |
| Plataforma / hospedagem | Kiwify / **Vercel** (conferir termos do plano para uso comercial) | operador 01/11 |
| Tráfego pago | R$ 0 | operador 01/11 |
| Visual | Luminous (escuro) + Volta (grade) + GenLabs (relatório claro); Bricolage Grotesque + Inter + Space Mono | pesquisa visual §7.1 |
| IA no produto | **Não** — o valor é aritmética auditável | auditoria §2 |
| Dashboard V1 por colaborador | **Fora até 2027**, só com demanda paga | síntese §1 |

## Gate 15/11/2026
**Proposta (aguarda operador):** 10 cadastros com origem medida + 3 respostas qualificadas nas entrevistas → construir o Kit. Abaixo disso, não construir; seguir com calculadora + diagnóstico.

## Aritmética (não negociável)
44h→42h: divisor 220→210 = **+4,76%** (vigência 16/12/2026) · 42h→40h: 210→200 = **+10,0% cumulativo contra 220** (16/12/2027) · jornada ≤ 40h: **choque zero** (art. 4º).

## Bloqueadores abertos
| # | Bloqueio | Bloqueia | Dono |
|---|---|---|---|
| B5 | Titularidade do He.App e origem do `calculo.ts` (declaração datada + contrato). **Fato novo 01/11:** o He.App roda em produção no hospital, com login AD do hospital (Lei 9.609/98, art. 4º: software feito no vínculo de emprego tende a ser do empregador, salvo ajuste). **Regra de isolamento:** Kit e calculadora são escritos a partir do texto público da EC 141, sem copiar código do He.App; o He.App serve só como referência de UX e de casos de borda | upsell R$ 490 e topo (o Kit fica protegido pela regra de isolamento) | operador |
| B6 | Decisão fiscal (quem emite, tipo de nota) + taxa oficial Kiwify | primeira venda | operador |
| — | Repo remoto + projeto Vercel + env Resend | publicação da isca | operador |
| — | Itens de código T3–T8 | publicação da isca | Haiku (ledger) |

## Documentos
- **Vigentes:** este arquivo · `docs/superpowers/specs/2026-11-01-auditoria-agencia-melhores-praticas-2026-2027.md` · `…/2026-11-01-sintese-agencia-produto-low-ticket.md` · `…/2026-11-01-pesquisa-referencias-visuais-dashboard.md` · `…/2026-11-01-parecer-final-produto-digital-ec141.md` (base jurídica) · ledger.
- **Superados (histórico, não executar):** `INDICE-EXECUTIVO-01-11-2026.md`, `plans/2026-11-01-plano-produto-digital-low-ticket-2027.md`, `plans/2026-11-01-plano-v1-2027-acelerado-ec141.md`, `specs/2026-11-01-pronto-para-vender-v0.md`, `specs/2026-11-01-modelos-dashboard-personas-skins.md`, `specs/2026-11-01-sprints-dashboard-skill.md`, `specs/2026-11-01-bloqueadores-v1.md`, `_venda/RESUMO-EXECUTIVO-VERSOES.md`, `_venda/VERSOES-PRODUTO.md`, `_venda/STATUS-PROJETO.md`.
