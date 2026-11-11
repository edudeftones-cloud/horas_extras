# Parecer Final da Agência — Produto Digital Low-Ticket sobre a EC 141/2026

> **Data:** 01/11/2026
> **Objeto:** `docs/superpowers/plans/2026-11-01-plano-produto-digital-low-ticket-2027.md`
> **Pergunta do operador:** *"Teremos um produto com efeito UAU de sucesso em 2026/2027?"*
> **Painel:** 8 avaliadores (`agency-agents-main`), 7 em paralelo + 1 síntese adversarial com auditoria cruzada.
> **Restrições reais usadas como régua:** operador solo, noites e fins de semana, sem verba de tráfego, sem audiência, primeiro produto digital.

---

## 1. Veredito

**O plano como está: REPROVADO. Unanimidade — 8 de 8 avaliadores.**

**Nota de efeito UAU: 4/10.**
- Produto como escrito hoje: **3/10**.
- Com o corte recomendado e o eixo corrigido: **7/10** — mas só se o momento UAU acontecer **antes** da compra.

| # | Avaliador | Veredito | UAU |
|---|---|---|---|
| 1 | ⚔️ Strategy Duel (red team) | REPROVAR COMO ESTÁ | 4/10 |
| 2 | 🧐 Reality Checker | REPROVAR COMO ESTÁ | 5/10 |
| 3 | 💰 Pricing Analyst + CFO | REPROVAR COMO ESTÁ | 4/10 |
| 4 | ⚖️ Legal + Data Privacy Officer | REPROVAR COMO ESTÁ | — |
| 5 | 🎁 Offer & Lead Gen | REPROVAR COMO ESTÁ | 3/10 |
| 6 | 🔭 Trend + AI Citation | Aprovado com ressalvas (distribuição 4/10) | — |
| 7 | 🤝 Customer Success | REPROVAR COMO ESTÁ | 4/10 |
| 8 | 🧠 Business Strategist + Master Plan | REPROVAR — recomenda **Cenário C** | 4/10 |

**Importante:** "reprovar" aqui não significa "a ideia é ruim". Significa que o plano aposta ~200–400 horas de construção **antes** de ter uma única evidência de que alguém paga. O gancho regulatório é real e forte; a forma de capturá-lo é que está errada.

---

## 2. Verificação jurídica própria (texto oficial, Planalto)

Fonte: `planalto.gov.br/ccivil_03/constituicao/emendas/emc/emc141.htm` — publicação em 16/10/2026. A página declara o **DOU como versão autoritativa**; a data exata de início (15 ou 16/12) ainda deve ser confirmada contra o DOU antes de ir para copy pública.

**Confirmado:** art. 7º XIII passa a 8h diárias / 40h semanais; XV passa a **2 dias** de repouso semanal remunerado, um preferencialmente no domingo. Art. 6º: até 2 meses, teto de **42h**; um ano depois, **40h**. Art. 2º: sem redução salarial, inclusive pisos. Art. 3º: após 2 meses, cláusulas coletivas incompatíveis perdem efeito.

**Cinco achados que invalidam módulos do plano — nenhum dos 8 avaliadores tinha todos:**

| Dispositivo | O que diz | O que quebra no plano |
|---|---|---|
| **§ 2º (novo)** | Por acordo coletivo e excepcionalmente, regime compensatório pode garantir os 2 descansos **em média por mês calendário**, com ao menos 1 gozado dentro de uma semana. | O "Detector de Violação 5x2" semanal rígido gera **falso positivo**. 6 dias numa semana pode ser plenamente legal. |
| **Art. 7º (transição)** | Durante a fase das 42h, acordo coletivo pode **ampliar a jornada diária** para distribuir as 42h. | O radar ">2h/dia = extrapolação" fica ainda mais frágil como alerta de conformidade. |
| **Art. 8º** | Empregado com diploma superior e salário ≥ 2,5× o teto do INSS fica **excluído das regras de jornada e de controle de ponto**, salvo opção do empregador ou previsão coletiva. | O detector acusa gerentes e diretores legalmente **fora** do regime. Lacuna total no plano. |
| **Art. 4º** | Sem redução proporcional para jornadas **já ≤ 40h**. | O "Simulador do Choque do Divisor" entrega número errado para essa faixa: o choque é **zero**, não +4,76%. |
| **Art. 5º** | Lei complementar **poderá** fixar transição própria para **MEI, ME e EPP**, condicionada à manutenção do emprego. | Incerteza em cima do público-alvo declarado (20–500 funcionários). |

**Não mencionados no texto:** 12x36 e turnos ininterruptos de revezamento. São zona aberta — o produto **não pode prometer** tratá-los.

**Correção aritmética:** o `+10%` do divisor é **cumulativo contra 220**, não somado ao `+4,76%`. Somar os dois na copy publica uma conta errada justamente no número que vende o produto.

---

## 3. Contradições entre avaliadores, resolvidas

| Tema | Divergência | Resolução |
|---|---|---|
| **Tamanho do núcleo** | Reality Checker ~70h (leu o código) vs. CFO ~50h (orçamento de tempo) | RC está mais certo, mas **subestima ~25%** por omitir os deltas jurídicos, XLSX e os 5 fixtures. Número real: **77h no piso, 100h completo**. |
| **Preço** | Plano R$ 97–147; CFO R$ 197–297; Offer "UAU antes da compra" | **R$ 97 sai.** O próprio modelo do CFO mostra que R$ 297 direto dá caixa parecido com metade do suporte. O "teste A/B com tráfego dividido" é inviável sem verba. |
| **Posicionamento** | Red Team: "kit para consultor/BPO"; Offer: "diagnóstico de HE + radar 6x1"; Timing: "o que o ponto não faz" | **Um só: diagnóstico de HE e escala 5x2.** Consultor/BPO é outro comprador e outro canal — fase posterior, não v1. |
| **Lead magnet** | Offer quer calculadora; RC quer cortar por falta de horas; Timing diz que é o canal | Entra como **isca de pré-venda**, não como feature do produto. |

**Erros encontrados nos próprios pareceres** (por que a segunda validação existe): o CFO modela Hotmart a 9% declarando 9,9%, subestima suporte em 3–4× e usa 8.000 visitas como premissa sem audiência; o Offer propõe garantia de 30 dias que o próprio modelo de reembolso não cobre; o Trend usa pesquisa de opinião (Quaest/Datafolha) como prova de demanda comercial.

---

## 4. A aritmética decisiva: **NÃO**

Núcleo mínimo que satisfaz **simultaneamente** os 7 itens do Jurídico + o núcleo técnico do Reality Checker + ativação no primeiro arquivo + 5 fixtures com golden tests:

| | Horas |
|---|---|
| Núcleo no piso | **77h** |
| Núcleo completo | **100h** |
| Orçamento realista até 15/12 (10h/semana × 6) | **60h** |
| Teto absoluto sem atraso | **72h** |

**Não cabe.** E o que precisaria sair para caber é exatamente o que torna o produto defensável e seguro de vender.

**Fato técnico que ajuda, mas não salva:** `painel.js` é API-dirigido e desacoplar custa só **6–10h**. O problema é o parser — está em C#/ClosedXML (`PlanilhaImportador.cs`, 348 linhas, com abas *hardcoded*) e não roda no navegador. **CSV-first custa ~5h** e mata esse gargalo. Mas o custo jurídico e de validação permanece.

---

## 5. Recomendação: Cenário C — vender o diagnóstico antes de construir o produto

Nem A (lançar em dezembro) nem B (lançar em Q1/2027). **C inverte a escada de valor.**

Vender um **diagnóstico pago de hora extra e escala 5x2 a R$ 490** (preço de teste), entregue por você a partir do relatório de ponto do cliente, usando o `He.App` que **já existe e já funciona**, com advogado ou contador parceiro cobrindo a parte jurídica. O produto empacotado vem em 2027, especificado pelos casos reais que você atendeu.

**Por que C ganha:**
- Gera **receita em novembro**, não em fevereiro.
- **Elimina 100% do risco de build** — nada é construído antes de alguém pagar.
- Não depende de data de lançamento, então a divergência 15 vs. 16/12 deixa de ser risco.
- Cada diagnóstico entregue é uma **fixture real** — resolve, de graça, o maior risco de corretude do projeto.
- O gargalo apontado pelo CFO (entrega consome 40–60h a ~R$ 70/h) vira um problema de precificação, não uma surpresa depois de 200h gastas.

---

## 6. Bloqueadores — verificar ANTES de qualquer execução

**🔴 Bloqueador 0 — titularidade e exclusividade.** Nenhum avaliador, exceto o Customer Success, tocou nisso, e ele pode invalidar todos os cenários: **de quem é o `He.App`?** Foi construído no contexto do seu emprego de TI? Há cláusula de exclusividade ou não-concorrência no seu contrato? Enquanto isso não estiver respondido por escrito, **nada de vender serviço ou produto derivado.**

**🔴 Bloqueador 1 — confirmar as datas no DOU.** O número da emenda e a data de vigência vão para a copy. Divergência de fonte entre 15 e 16/12 ainda não resolvida.

**🔴 Bloqueador 2 — revisão por advogado trabalhista.** Qualquer regra que o produto apresente como conformidade precisa de fonte, data de vigência e revisão profissional. Vender "violação 6x1" para estranhos com motor testado numa única planilha é como o reembolso e a responsabilização entram.

---

## 7. O que cortar do plano original

Convergência total ou quase total dos 8 avaliadores:

- **Escudo Anti-Pirataria em 4 camadas (D-08) — cortar inteiro.** 25–40h; a checagem é client-side, logo **ineficaz**; e a Camada 1 (bloqueio de reembolso) contraria o **CDC art. 49** e o Decreto 7.962/2013. A causa real do reembolso é o comprador não conseguir usar — o antídoto é um **checker de compatibilidade antes da compra** (derruba de 12–20% para 5–8%).
- **CPF na marca d'água — cortar.** Desproporcional (LGPD art. 6º III) e expõe o próprio comprador. Trocar por ID do pedido com HMAC.
- **4 personas × 4 skins (D-06) — cortar para 1 persona e 2 skins.** 25–40h e 16 combinações para testar sozinho.
- **`PROMPT_UNIVERSAL_CHATGPT_CLAUDE.md` — cortar.** Manda subir planilha bruta de ponto para LLM web: contradiz a tese local-first e transfere dado pessoal de terceiros (LGPD art. 33). **Destrói o principal argumento de venda dentro do próprio `.zip`.**
- **Kit Blindagem (+R$ 37) — fora do v1.** "Cobrança" a funcionário e promessa de "blindagem" precisam de revisão jurídica.
- **Pack de 10 ERPs (+R$ 47) — matar.** Promete suporte perpétuo a conectores que não existem e não têm planilha de amostra.
- **Sprint 4 inteiro** (Meta CAPI, `llms.txt`, AEO/GEO) — site novo sem autoridade **não é citado por LLM em 6 semanas**.
- **MCP, ofuscação anti-tamper, AES-256-GCM com PIN, Modo TV, White-Label Camaleão** — nenhum paga o custo antes da primeira venda.

---

## 8. Plano de 6 semanas (Cenário C, ~60h) com gates

| Semana | Foco | Gate (o que precisa ser verdade para continuar) |
|---|---|---|
| **S1** (até 08/11) | Verificar Bloqueadores 0/1/2. Montar a isca: Calculadora do Choque 5x2 | **G0 (08/11):** titularidade e exclusividade respondidas por escrito |
| **S2** (até 15/11) | Publicar a isca. LinkedIn pessoal + comunidades de DP/contabilidade. Entrevistas | **G1 (15/11):** 30 cadastros qualificados **OU** 2 diagnósticos pagos |
| **S3–S4** (até 29/11) | Entregar diagnósticos piloto com o `He.App`. Registrar tudo | **G2 (22/11)** e **G3 (29/11):** revisão jurídica das regras contratada |
| **S5** (até 06/12) | Escrever a spec do produto a partir dos logs reais dos diagnósticos | **G4 (06/12):** 3 diagnósticos pagos |
| **S6** (até 13/12) | Captação na véspera da vigência | **G5 (13/12):** decidir construir ou não o produto empacotado |

---

## 9. Critérios de kill consolidados

- **15/11/2026** — menos de 30 cadastros qualificados e zero venda → a demanda não existe no canal escolhido; trocar de canal antes de insistir.
- **06/12/2026** — menos de 3 diagnósticos pagos → não construir o produto empacotado.
- **31/01/2027** — menos de 10 vendas do produto (se construído) → parar de construir features.
- **Reembolso > 10% em 30 dias ou > 12% em 90 dias** → subir preço para R$ 297+ antes de qualquer outra mudança.
- **180 dias sem um diagnóstico pago fechado** vindo do gatilho ou da base → remover o convite VIP in-app.

---

## 10. Onde está o efeito UAU de verdade

Não está no dashboard. Os 4 painéis, as 4 skins, o Pareto e o Modo TV são **features**, e features não causam UAU — causam UAU o **tempo entre pagar e ver o próprio dado** (hoje: 25–60 min, com ativação estimada em 25–35%) e o **tamanho do número em R$ que aparece na tela**.

O ativo raro deste projeto é outro: **o `He.App` roda em produção, num cliente real, com AD/LDAPS, auditoria, observabilidade e LGPD Fase 2 entregue.** Isso é difícil de copiar, e é exatamente o que um info-produtor com audiência **não** consegue fazer em 10 dias. O plano trata esse ativo como prêmio no fim do funil. Ele deveria ser o ponto de partida.

**Resposta direta à pergunta:** sim, há um produto de sucesso aqui — mas não é o que está no plano, e o caminho até ele não começa construindo.
