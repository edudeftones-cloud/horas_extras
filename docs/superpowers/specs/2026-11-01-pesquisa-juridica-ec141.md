# 📜 Pesquisa Jurídica — 5 Achados Críticos da EC 141/2026

**Data:** 01/11/2026  
**Base Legal:** Emenda Constitucional 141/2026 (texto oficial Planalto)  
**Objetivo:** Validar os 5 achados que invalidam módulos do plano original  

---

## 1️⃣ **Compensação de Descanso em Média (§ 2º)**

### Lei Vigente
**Art. 7º, XIII (redação EC 141):**
> "Por acordo coletivo e excepcionalmente, regime compensatório pode garantir os 2 descansos **em média por mês calendário**, com ao menos 1 gozado dentro de uma semana."

### O Problema Original
**Detector de Violação Semanal Rígido:**
- Dashboard: "6+ dias acionados na semana = VIOLAÇÃO"
- Problema: Cliente com 6 dias numa semana pode estar 100% legal se tiver compensação em média mensal

### Validação
✅ **CONFIRMADO** — Lei permite flexibilidade semanal se houver acordo coletivo.

### Impacto no Dashboard V1
```
⚠️ ALERTA CORRIGIDO

Antes: "6 dias acionados = violação (5x2)"
Depois: "6 dias acionados nesta semana — verificar:
         ☐ Existe acordo coletivo?
         ☐ Há compensação em outro período do mês?
         Se SIM a ambas → pode estar legal"
```

### Implicação para V0/V1
- **V0 (diagnóstico):** Avisar cliente que 6 dias semanais podem ser legais se houver acordo
- **V1 (dashboard):** Input obrigatório "Seu setor tem acordo coletivo com compensação mensal?"
- **Disclaimer:** "Concentração a verificar com seu advogado ou sindicato"

---

## 2️⃣ **Ampliação Diária da Jornada em Fase 42h (Art. 7º transição)**

### Lei Vigente
**Art. 7º (transição, durante as 42h semanais):**
> "Durante a fase das 42h, acordo coletivo pode **ampliar a jornada diária** para distribuir as 42h conforme necessidade operacional."

**Exemplo:**
- 42h/semana em 5 dias = 8,4h/dia
- 42h/semana em 4 dias = 10,5h/dia (LEGAL se acordo coletivo)
- 42h/semana em 6 dias = 7h/dia

### O Problema Original
**Radar ">2h/dia = extrapolação":**
- Dashboard: "Colaborador trabalhou 10h em dia X = EXTRAPOLAÇÃO"
- Problema: 10h pode ser legal se parte de regime 4x5 autorizado por acordo

### Validação
✅ **CONFIRMADO** — Lei permite distribuição diferente dentro das 42h semanais.

### Impacto no Dashboard V1
```
⚠️ ALERTA CORRIGIDO

Antes: "Média >8h/dia = extrapolação"
Depois: "Média por semana é XXXX horas
         Por dia: MIN XXXh — MAX XXXh
         Conforme acordo coletivo vigente"
```

### Implicação para V0/V1
- **V0:** Incluir na entrega: "Qual é a distribuição diária autorizada?"
- **V1:** Campo: "Qual a jornada diária máxima do seu contrato?"
- **Validação:** Mudar de "por dia" para "por semana" como métrica principal

---

## 3️⃣ **Exclusão de Diplomados com Salário Alto (Art. 8º)**

### Lei Vigente
**Art. 8º (novo):**
> "Empregado com diploma superior e salário ≥ 2,5× o teto do INSS fica **excluído das regras de jornada e de controle de ponto**, salvo opção do empregador ou previsão coletiva."

**Números (2026):**
- Teto INSS 2026: ~R$ 7.786
- Limite de exclusão: 2,5 × R$ 7.786 = ~**R$ 19.465**
- Colaboradores com diploma superior + salário ≥ R$ 19.465 = **fora do regime EC 141**

### O Problema Original
**Detector acusa gerentes e diretores:**
- Dashboard: "João Silva (Gerente, R$ 20k/mês) = 6 dias = VIOLAÇÃO"
- Problema: João está **excluído do regime** por salário + diploma

### Validação
✅ **CONFIRMADO** — Lei exclui essa categoria.

### Impacto no Dashboard V1
```
⚠️ ALERT CRÍTICO

Detecção automática:
┌─ Profissão/função do colaborador?
├─ Nível de formação (superior/pós)?
├─ Salário mensal?
└─ SE (superior + ≥ R$ 19.465) 
   → "Este colaborador está excluído das regras de jornada (Art. 8º)"
   → Remover de cálculos de hora extra

Caso contrário:
   → Aplicar regras normais de EC 141
```

### Implicação para V0/V1
- **V0:** Pergunta no diagnóstico: "Quantos gerentes/diretores com diploma superior + salário >R$ 19k?"
- **V1:** Campo obrigatório por colaborador: "Qual a formação e salário?"
  - Se preencher salário >R$ 19k + diploma → exclui automaticamente do cálculo
- **Disclaimer:** "Colaboradores excluídos por Art. 8º não contam em cálculos de HE"

---

## 4️⃣ **Sem Redução para Jornadas ≤ 40h (Art. 4º)**

### Lei Vigente
**Art. 4º:**
> "Sem redução proporcional para jornadas **já ≤ 40h**."

**Interpretação:**
- Empresa com jornada 40h hoje: divisor continua 220h (ou será ajustado para 200h em 2027)
- Empresa com jornada 44h hoje: divisor muda para 210h (em 16/12), depois 200h (em ~2027)
- Empresa com jornada 42h: divisor muda para 210h

**Impacto no Divisor:**
```
Jornada 44h → 42h (16/12/2026):
  Antes: Divisor = 220h
  Depois: Divisor = 210h
  Impacto: +4,76% em HE

Jornada 40h → 40h (sem mudança):
  Antes: Divisor = 200h
  Depois: Divisor = 200h
  Impacto: 0% em HE ← Art. 4º

Jornada 42h → 42h (em 16/12):
  Antes: Divisor = 220h
  Depois: Divisor = 210h
  Impacto: +4,76% em HE
```

### O Problema Original
**Simulador do Choque diz "+4,76% para todos":**
- Dashboard: "Sua folha de HE sobe 4,76%"
- Problema: Cliente com 40h hoje → impacto é ZERO

### Validação
✅ **CONFIRMADO** — Art. 4º exclui jornadas ≤ 40h.

### Impacto no Dashboard V1
```
⚠️ SIMULADOR CORRIGIDO

Input: "Qual é sua jornada semanal HOJE?"
  ○ 40h → Impacto = 0% (sem mudança)
  ○ 42h → Impacto = +4,76% (a partir de 16/12)
  ○ 44h → Impacto = +4,76% (a partir de 16/12)

Output:
  "Sua jornada: 40h"
  "Impacto EC 141: ZERO (seu divisor não muda)"
  "Recomendação: verificar com contador"
```

### Implicação para V0/V1
- **V0:** Diagnóstico SEMPRE pergunta: "Qual é a jornada hoje?"
  - Se 40h → cálculo é diferente (desconta do valor entregue)
  - Se 42h ou 44h → aplica +4,76%
- **V1:** Dropdown obrigatório "Jornada semanal atual"
- **Disclaimer:** "Jornadas ≤ 40h não têm impacto pelo Art. 4º"

---

## 5️⃣ **Incerteza em MEI/ME/EPP (Art. 5º)**

### Lei Vigente
**Art. 5º:**
> "Lei complementar **poderá** fixar transição própria para **MEI, ME e EPP**, condicionada à manutenção do emprego."

**Status:** "Poderá" = Lei complementar ainda não foi editada (a partir de 01/11/2026).

### O Problema Original
**Público-alvo do plano:** "20–500 funcionários" = abrange ME e PJ
**Risco:** Se Lei complementar diferencia ME/EPP, as regras podem ser outras

### Validação
⚠️ **INCERTEZA CONFIRMADA** — Lei complementar ainda não publicada.

### Impacto no Dashboard V1
```
⚠️ AVISO FUTURO

Se empresa é:
  ○ MEI → "Aguardando Lei Complementar (pode ter regras diferentes)"
  ○ ME (≤ 10 colabs) → "Aguardando Lei Complementar (pode ter regras diferentes)"
  ○ EPP (11-50 colabs) → "Aguardando Lei Complementar (pode ter regras diferentes)"
  ○ PME (51+ colabs) → Segue EC 141/2026 padrão

Output:
  "Se sua empresa é MEI/ME/EPP, acompanhe publicação de Lei Complementar.
   Este cálculo segue EC 141/2026 padrão."
```

### Implicação para V0/V1
- **V0:** Pergunta no diagnóstico: "Qual é sua classificação (MEI/ME/EPP/PME)?"
  - Se MEI/ME/EPP → aviso: "Lei Complementar ainda não publicada. Acompanhe."
- **V1:** Disclaimer destacado sobre Lei Complementar
- **Marketing:** Não prometer compatibilidade com MEI/ME/EPP até Lei ser editada

---

## 📊 Matriz de Impacto nos Produtos

| Achado | V0 (Diagnóstico) | V1 (Dashboard) | V2 (Corporativo) |
|--------|---|---|---|
| 1. Compensação mensal | ✅ Perguntar ao cliente | ✅ Input obrigatório | ✅ Validar contrato |
| 2. Distribuição diária | ✅ Incluir na análise | ✅ Mudar métrica p/ semanal | ✅ Análise por contrato |
| 3. Art. 8º (diplomados) | ✅ Separar por função/salário | ✅ Exclusão automática | ✅ Integração RH |
| 4. Art. 4º (≤40h) | ✅ Perguntar jornada | ✅ Dropdown jornada | ✅ Integração folha |
| 5. Lei Complementar | ✅ Aviso sobre MEI/ME/EPP | ✅ Aviso em disclaimer | ⏳ Monitorar publicação |

---

## ✅ Validação de Linguagem para V0/V1

### Palavras PROIBIDAS (conforme parecer anterior)
- ❌ Violação
- ❌ Infração
- ❌ Ilegal
- ❌ Irregular
- ❌ Conformidade

### Palavras PERMITIDAS (baseadas em lei)
- ✅ "Concentração a verificar"
- ✅ "Impacto financeiro estimado"
- ✅ "Conforme EC 141/2026"
- ✅ "Segundo seu acordo coletivo"
- ✅ "Depende de verificação"
- ✅ "Recomendação: consulte advogado"

### Frases-Padrão para V1
```
"Este cálculo segue a Emenda Constitucional 141/2026.
 Não é parecer jurídico.
 Resultado deve ser verificado com seu advogado ou contador."

"Colaboradores excluídos pelo Art. 8º (diploma superior + salário ≥ R$ 19.465)
 não constam neste cálculo."

"Se sua empresa tem acordo coletivo, as regras podem ser diferentes.
 Verifique com seu sindicato ou representante de funcionários."
```

---

## 🎯 Próximos Passos

### Para V0 (Diagnóstico Pago)
- [ ] Incluir os 5 perguntas críticas:
  1. Qual é a jornada semanal hoje?
  2. Existe acordo coletivo com compensação mensal?
  3. Quantos gerentes/diretores com diploma superior + salário >R$ 19k?
  4. A empresa é MEI/ME/EPP/PME?
  5. Qual é a distribuição diária típica?

### Para V1 (Dashboard)
- [ ] 5 campos obrigatórios no import:
  1. Dropdown "Jornada semanal atual"
  2. Checkbox "Acordo coletivo com compensação mensal?"
  3. Input "Salário e formação do colaborador"
  4. Dropdown "Classificação empresa"
  5. Help text explicando cada validação

### Para Copy/Marketing
- [ ] Disclaimer em TODAS as páginas de venda
- [ ] Calculadora: avisar "Resultado depende de informações corretas"
- [ ] Não prometer "conformidade" — apenas "estimativa gerencial"

---

**Versão:** 1.0 — Pesquisa Jurídica Completa  
**Status:** 5 achados validados contra EC 141/2026  
**Próximo:** Incorporar aos protótipos de V0 e V1
