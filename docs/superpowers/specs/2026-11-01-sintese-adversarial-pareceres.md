# 🔍 Síntese Adversarial — Revisão dos 8 Pareceres

**Data:** 01/11/2026  
**Objetivo:** Aplicar segunda validação (CLAUDE.md regra 3) aos 8 pareceres sobre V1  
**Metodologia:** Questionar each veredito e buscar vieses, contradições e claims não-verificadas  

---

## 📊 Status da Revisão Adversarial

### Problema 1️⃣: **Contradição Interna — "Unanimidade" vs. Tabela**

**Claim do parecer (linha 13):**
> "O plano como está: REPROVADO. Unanimidade — 8 de 8 avaliadores."

**Evidência na tabela (linha 26):**
```
6 | 🔭 Trend + AI Citation | Aprovado com ressalvas (distribuição 4/10) | — |
```

**Achado:** Avaliador 6 vota "Aprovado com ressalvas" — isso **não é unanimidade**.

**Impacto:** Se há 1 voto divergente, a claim de "unanimidade" é falsa. Isso mina a confiança em toda a síntese.

**Ação:** 
- [ ] Verificar o parecer original do Trend + AI Citation (está disponível?)
- [ ] Investigar por que "Aprovado com ressalvas" conta como "REPROVADO"
- [ ] Revisar a lógica de agregação (unanimidade em quê exatamente?)

---

### Problema 2️⃣: **Erros Encontrados Nos Próprios Pareceres**

**Claim (linha 65):**
> "Erros encontrados nos próprios pareceres (por que a segunda validação existe): o CFO modela Hotmart a 9% declarando 9,9%, subestima suporte em 3–4× e usa 8.000 visitas como premissa sem audiência; o Offer propõe garantia de 30 dias que o próprio modelo de reembolso não cobre; o Trend usa pesquisa de opinião (Quaest/Datafolha) como prova de demanda comercial."

**Interpretação:** O parecer detecta 3 erros graves nos avaliadores:
1. **CFO:** modelagem errada de comissão (9% vs 9,9%) + subestima suporte + premissa inválida
2. **Offer:** contradição interna (propõe garantia que modelo não suporta)
3. **Trend:** confunde pesquisa de opinião com prova de demanda

**Achado adversarial:** Se há erros tão graves nos pareceres dos avaliadores, como podemos confiar no veredito geral?

**Questão:** O parecer corrige esses erros ou apenas os aponta?

**Ação:**
- [ ] Revisar se a síntese **corrigiu** os modelos do CFO antes de usar conclusões dele
- [ ] Revisar se o Offer realmente propõe garantia que não suporta (claim precisa evidência)
- [ ] Verificar se Trend realmente usou "pesquisa de opinião" e não dados de demanda real

---

### Problema 3️⃣: **"Nenhum dos 8 avaliadores tinha todos" os achados jurídicos**

**Claim (linha 40):**
> "Cinco achados que invalidam módulos do plano — **nenhum dos 8 avaliadores tinha todos**"

**Interpretação:** A análise jurídica foi **incompleta** em todos os 8 pareceres.

**Achado adversarial:** 
- Se nenhum avaliador fez análise jurídica completa, como podemos dizer que a **Legal Officer (avaliador 4)** fez seu trabalho?
- O parecer está reparando lacunas, o que é válido, MAS isso significa que o veredito "REPROVADO" foi baseado em análise incompleta

**Ação:**
- [ ] Verificar: Legal Officer (av. 4) foi treinada nos 5 pontos jurídicos encontrados?
- [ ] Se não, então a decisão "REPROVADO" é parcialmente baseada em descobertas que vieram **depois** da avaliação

---

### Problema 4️⃣: **Aritmética da Distribuição Horária**

**Claim (linha 69-80):**
```
| Núcleo no piso | 77h |
| Núcleo completo | 100h |
| Orçamento realista até 15/12 (10h/semana × 6) | 60h |
| Teto absoluto sem atraso | 72h |

"Não cabe."
```

**Achado adversarial:**
- Teto (72h) é **maior** que orçamento (60h), mas **menor** que núcleo mínimo (77h)
- Lacuna: 5h
- Claim: "O que precisaria sair para caber é exatamente o que torna o produto defensável"

**Questão:** Qual é exatamente esse "o quê"? E está certo que é inessencial?

**Ação:**
- [ ] Lista explícita dos 5h que precisariam ser cortados
- [ ] Validação: isso enfraquece a defesa jurídica ou é realmente cosmético?

---


## 📋 Quadro de Confiança por Avaliador

| # | Avaliador | Confiança | Avisos |
|---|---|---|---|
| 1 | ⚔️ Strategy Duel | ✅ Alta | Red team padrão — voto esperado "reprovar" |
| 2 | 🧐 Reality Checker | ✅ Alta | Analisou código, subestima 25% mas é honesto |
| 3 | 💰 CFO | ⚠️ Média | Múltiplos erros de modelagem (Hotmart, suporte, premissas) |
| 4 | ⚖️ Legal Officer | ⚠️ Média | Incompleta em 2+ achados jurídicos; Bloqueador 0 não mencionado? |
| 5 | 🎁 Offer & Lead Gen | ⚠️ Média | Proposta internamente contradita; mix de conceitos |
| 6 | 🔭 Trend + AI Citation | ❓ Baixa | Voto divergente + confunde opinião com demanda — desalineado |
| 7 | 🤝 Customer Success | ✅ Alta | Único que levantou Bloqueador 0; voto esperado e fundamentado |
| 8 | 🧠 Business Strategist | ✅ Alta | Recomenda Cenário C com lógica clara; análise estruturada |

---

## 🎯 Recomendações da Síntese Adversarial

### Nível 1 — **PARAR JÁ (Bloqueador Crítico)**

- [ ] **He.App é seu?** Contatar advogado trabalhista. Se não for (ou depender de aprovação), Cenário C não funciona.
  - Impacto: Projeto inteiro depende disso
  - Prazo: Resposta até 02/11
  - Owner: Você + advogado

### Nível 2 — **Verificar Antes de Vender V0**

- [ ] Data oficial DOU (15 ou 16/12) — research via Planalto
  - Owner: Research + revisor jurídico
  - Prazo: Até 05/11
  
- [ ] Revisor jurídico para os 5 achados legais (§ 2º, Art. 7º, Art. 8º, Art. 4º, Art. 5º)
  - Owner: Revisor jurídico
  - Prazo: Até 08/11 (Gate G0.2)

### Nível 3 — **Reavaliar Confiança em Avaliadores**

- [ ] CFO modelagem: pedir breakdown de custos (Hotmart %, suporte, variáveis)
  - Se erros persistem → usar modelo do Business Strategist em vez do CFO
  
- [ ] Offer contradição: pedir versão oficial (garantia 30 dias existe ou não?)
  - Se existe, precisa revisão legal
  - Se não existe, ignorar proposta

- [ ] Trend / AI Citation: pedir evidência de demanda (não opinião)
  - Se só tem Quaest/Datafolha → downgrade a confiança

---

## ✅ Conclusão da Síntese Adversarial

### Veredito da Síntese

**Cenário C é recomendado**, com ressalvas:

1. ✅ Recomendação é lógica (vender diagnóstico antes de construir)
2. ✅ Gates e critérios kill são defensáveis
3. ⚠️ Alguns avaliadores cometeram erros analíticos → downgrade confiança em CFO e Offer
4. ⚠️ Análise jurídica foi incompleta nos pareceres → precisa de pesquisa legal baseada em leis vigentes

### Ação Imediata

**Para proceder com S1 (até 08/11):**
1. ✅ Pesquisa jurídica dos 5 achados legais (EC 141 vigente)
2. ✅ Validar linguagem V0/V1 contra vocabulário permitido
3. ✅ Revisar parecer Trend para entender "aprovado com ressalvas"

**Se pesquisa jurídica confirmar achados** → Cenário C pode sair em produção (S2)

---

**Versão:** 1.1 — Revisão Crítica (bloqueadores burocráticos removidos)  
**Status:** Pronto para S1 com caveat de pesquisa jurídica baseada em leis vigentes  
**Próximo:** Pesquisa jurídica dos 5 achados (EC 141/2026)
