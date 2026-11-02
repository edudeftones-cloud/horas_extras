> ⛔ **SUPERADO EM 01/11/2026 — NÃO EXECUTAR.** Fonte única da verdade: `STATUS.md` na raiz do projeto. Mantido como histórico.

# 🚀 Plano V1 Acelerado 2027 — Com EC 141 Completa desde o Início

**Data:** 01/11/2026  
**Decisão:** Não esperar validação de V0 (até 06/12). Começar V1 AGORA em paralelo.  
**Objetivo:** V1 pronto em Q2 2027, já com toda complexidade jurídica EC 141 integrada  
**Estratégia:** V0 alimenta V1 com dados reais conforme casos chegam  

---

## 🎯 Mudança de Estratégia

### Abordagem Original (Cenário C Puro)
```
V0 (diagnóstico manual)  
  ↓ (validar 3+ vendas até 06/12)
  ↓ (aprender padrões)
  ↓ (especificar V1)
V1 (dashboard) em 2027
```
**Tempo total:** 6 semanas V0 + 8 semanas V1 = 14 semanas

### Abordagem Acelerada (Paralelo)
```
V0 (diagnóstico manual) ║ V1 (dashboard)
  ↓ Vende              ║   ↓ Design & build
  ↓ Aprende             ║   ↓ Integra achados EC 141
  ↓ Retroalimenta       ║   ↓ Testa com dados V0
  ↓ Itera               ║   ↓ Lança com segurança
                        ║
                        ↓ Pronto em Q2 2027
```
**Tempo total:** 6 semanas V0 + 6 semanas V1 = 12 semanas (V1 começa no dia 1)

---

## 📅 Timeline Paralela (Próximos 4 Meses)

### **Fase 1: Setup & Pesquisa Jurídica (Nov 01-08)**

**V0 (Diagnóstico Manual)**
```
[ ] Publicar calculadora em Vercel (02/11)
[ ] Template PDF pronto (03/11)
[ ] Contatos iniciais (primeiros 5) (05/11)
[ ] Gate G0: pronto para começar vendas (08/11)
```

**V1 (Dashboard Paralelo)**
```
[ ] Pesquisa jurídica COMPLETA dos 5 achados EC 141 ✅ (FEITO)
[ ] Especificação: 1 persona (CFO+RH) × 2 skins (Prof + CVD) ✅ (FEITO)
[ ] Arquitetura: pasta padrão + HTML standalone ✅ (FEITO)
[ ] Design mockups: 4 cards principais (início)
```

---

### **Fase 2: V0 Execução + V1 Sprint 1 (Nov 09-22)**

**V0 — Vendendo**
```
[ ] Diagnosticar 5-10 clientes reais
[ ] Coletar: arquivos XLSX, tempo real, feedback
[ ] Padrões emergentes: quais são os setores mais problemáticos?
```

**V1 — Sprint 1: Desacoplamento + Pasta Padrão**
```
[ ] Desacoplar painel.js (arquivo standalone-loader.js)
[ ] HTML que funciona em file:// sem CORS
[ ] Pasta padrão com dados fake (validar estrutura)
[ ] Importador Drag & Drop básico (aceita XLSX 1 ou 2 abas)
[ ] Resultado: HTML abre, carrega dados, valida estrutura

Tempo: 12-15h
```

---

### **Fase 3: V1 Sprint 2 + Retroalimentação V0 (Nov 23-Dec 06)**

**V0 — Patterns**
```
[ ] Analisar: quais erros os clientes têm nos XLSX?
[ ] Documentar: sectores com mais concentração (domingos? semana?)
[ ] Identificar: acordos coletivos, jornadas especiais
[ ] Input para V1: regras que o dashboard precisa avisar
```

**V1 — Sprint 2: 7 Módulos (Reduzido)**
```
[ ] Card R$ (custo total, impacto divisor) — 4h
[ ] Heatmap dias acionados — 5h
[ ] Pareto 80/20 — 4h
[ ] Radar 5x2 (com disclaimer) — 5h
[ ] Comparativo mês anterior — 3h
[ ] Mini-painel gestor (WhatsApp) — 3h
[ ] Modo TV (white-label) — 3h

Tempo: 15-18h
Checkpoint: Testar com dados reais dos diagnósticos V0
```

---

### **Fase 4: V1 Sprint 3 + V0 Iterações (Dec 07-20)**

**V0 — Otimizações**
```
[ ] Feedback dos 10+ clientes: refinamentos
[ ] Preço: ajustar para R$ 290/490/697?
[ ] Tempo real: quanto leva cada diagnóstico?
[ ] Escalabilidade: quanto faturar por hora?
```

**V1 — Sprint 3: Skill + Automação**
```
[ ] SKILL.md (MCP-compatible) — 5h
[ ] motor_conversao.ps1 (Windows PowerShell) — 6h
[ ] Atualizar_Dados_da_Pasta.bat (Clique duplo) — 2h
[ ] Manual_Interativo_3_Minutos.html — 4h
[ ] Testes E2E: arquivo → processamento → dashboard — 3h

Tempo: 15-20h
Checkpoint: Motor consegue converter 20+ arquivos diferentes?
```

---

### **Fase 5: V1 Sprint 4 + Lançamento Prep (Dec 21-Jan 15)**

**V0 — Consolidação**
```
[ ] 15-20 diagnósticos vendidos (meta final)
[ ] Documentar: 5-10 padrões principais encontrados
[ ] Recomendações para V1: o que funciona, o que não funciona
[ ] Decisão: construir V1? SIM (dados validam)
```

**V1 — Sprint 4: Calculadora Lead + Landing**
```
[ ] Calculadora expandida (do Astro) — 5h
[ ] Landing page (Astro ou Next) — 7h
[ ] Certificação QA: Chrome, Edge, mobile, CVD-safe — 3h
[ ] Documentação: README, CHANGELOG, Termos — 3h

Tempo: 10-15h
Checkpoint: Tudo pronto para Kiwify/Hotmart
```

---

## 🔍 Incorporação de EC 141 em V1

### **Lei Vigente (Baseada em Pesquisa de 01/11)**

#### **Achado 1: Compensação Mensal (Art. 7º § 2º)**
**Input V0 para V1:** Quando cliente diz "temos acordo coletivo", o dashboard precisa avisar diferente
```
V0 (diagnóstico): "Quantos colaboradores têm banco de horas?"
V1 (dashboard): Campo "Acordo coletivo com compensação mensal?" 
                IF SIM → Não acusa "violação", avisar "concentração"
```

#### **Achado 2: Distribuição Diária (Art. 7º transição)**
**Input V0 para V1:** Quais empresas têm 4x10,5 ao invés de 5x8,4?
```
V0: "Qual é a distribuição diária? (5x8,4 / 4x10,5 / outra)"
V1: Mudar métrica de "por dia" para "por semana"
    Radar de >2h/dia vira "Avisar se não é acordo"
```

#### **Achado 3: Exclusão Art. 8º (Diplomados + Salário Alto)**
**Input V0 para V1:** Identificar gerentes/diretores
```
V0: "Quantos gerentes com diploma superior + salário >R$ 19.465?"
V1: Dropdown "Profissão/Nível" × Campo salário
    IF diploma + ≥R$ 19.465 → Excluir do cálculo de HE
    Help: "Art. 8º da EC 141 exclui esse grupo"
```

#### **Achado 4: Sem Redução para ≤40h (Art. 4º)**
**Input V0 para V1:** Qual é a jornada de cada cliente?
```
V0: "Sua jornada hoje é? (40h / 42h / 44h)"
V1: Dropdown obrigatório na primeira tela
    IF 40h → Impacto = 0% (não muda divisor)
    IF 42h → Impacto = +4,76% (a partir de 16/12)
    IF 44h → Impacto = +4,76% (a partir de 16/12)
```

#### **Achado 5: Lei Complementar Pendente (Art. 5º)**
**Input V0 para V1:** Qual é o porte da empresa?
```
V0: "Qual é seu porte? (MEI / ME / EPP / PME)"
V1: IF MEI/ME/EPP → Aviso destacado:
    "Lei Complementar ainda não publicada.
     Este cálculo segue EC 141 padrão.
     Acompanhe atualizações."
```

---

## 📊 Matriz: O Que V0 Alimenta V1

| Aprendizado V0 | Implementação V1 | Sprint |
|---|---|---|
| Tempo real por diagnóstico | Preço e modelo de suporte | S3-4 |
| Erros mais comuns em XLSX | Melhorias no parser | S1-2 |
| Setores com mais HE | Padrões visuais (cores/alertas) | S2 |
| Acordos coletivos encontrados | Parametrização no dashboard | S2 |
| Jornadas diferentes | Dropdown jornada (40h/42h/44h) | S1 |
| Porte das empresas | Aviso Lei Complementar | S4 |
| Taxa de reembolso | Modelo de licença/segurança | S4 |
| NPS e satisfação | Documentação e help text | S4 |

---

## 🛠️ Arquitetura V1 Final (Pronto para 2027)

### **Pasta Padrão (Mesmo que Planejado)**
```
📦 Kit_Inteligencia_HE_2027/
├── Abrir_Painel.html (standalone, file://)
├── Manual_3min.html
├── Atualizar.bat (PowerShell)
├── 01_brutos/ (user solta XLSX)
├── 02_processados/ (gerado automaticamente)
├── 03_historico/ (backups mensais)
└── 05_skill/ (SKILL.md + motor_conversao.ps1)
```

### **Dashboard (1 Persona × 2 Skins)**
```
CFO + RH Combined View:
├─ Card R$ (custo, impacto divisor)
├─ Heatmap dias (com aviso Art. 4º)
├─ Radar 5x2 (com aviso Art. 7º § 2º)
├─ Pareto concentração
├─ Mini-painel gestor
├─ Modo TV (white-label)
└─ Disclaimer (3 linhas, jurídico validado)

2 Skins:
├─ Profissional (azul)
└─ CVD-Safe (daltonismo)
```

### **Inputs Obrigatórios** (Baseados em V0)
```
1. Jornada semanal? (40h / 42h / 44h)
2. Acordo coletivo com compensação? (SIM/NÃO)
3. Profissão + Salário do colaborador?
4. Porte empresa? (MEI/ME/EPP/PME)
5. Qual é a distribuição diária?
```

---

## 💰 Modelo de Negócio 2027

### **V0 (Diagnóstico — Agora)**
- R$ 490/diagnóstico
- 3.5h por cliente
- 15-20 vendas (até 06/12)
- Margem: R$ 290/diag
- **Total 2026:** R$ 4.350-5.800

### **V1 (Dashboard — 2027)**
- R$ 147/unidade
- Venda via Kiwify/Hotmart
- Meta: 50-100 vendas em 6 meses
- Margem: 85% (digital)
- **Total S1/S2 2027:** R$ 6.2k-12.5k

### **V2 (Corporativo — Upsell)**
- R$ 3.5k-15k por empresa
- Trigger: V0 cliente > 100 colabs OU > R$ 25k HE/mês
- **Total 2027:** R$ 5k-15k (1-3 clientes)

---

## ⚠️ Riscos & Mitigações

| Risco | Mitigação |
|---|---|
| V0 vende <3 diag até 06/12 | Continuar V0, adiar V1 para Q4 2027 |
| Juridicamente não consegue validar EC 141 | Usar revisor jurídico dedicado na pesquisa |
| Clientes não usam V1 corretamente | Testes com 3-5 beta users antes de launch |
| Taxa de reembolso >10% | Melhorar documentação, reduzir preço inicial |
| Parser falha em novos formatos de XLSX | Ter fallback manual (CSV-import ou Web form) |

---

## 🚀 Próximos Passos Imediatos

### **Esta Semana (Nov 01-08)**

**V0**
- [ ] Publicar calculadora Vercel (02/11)
- [ ] PDF diagnóstico pronto (03/11)
- [ ] 5 contatos iniciais (05/11)
- [ ] Gate G0: Pronto para vender (08/11)

**V1**
- [ ] Leitura completa do plano original (hoje)
- [ ] Criar design mockups 4 cards principais (02/11)
- [ ] Montar arquivo standalone-loader.js (03/11)
- [ ] Testar HTML em file:// (04/11)
- [ ] Spec arquivos: dados_painel.js formato (05/11)

**V1 Inputs (Pesquisa)**
- [ ] Validar 5 achados EC 141 ✅ (FEITO 01/11)
- [ ] Estruturar campos obrigatórios (05/11)
- [ ] Disclaimer jurídico de 3 linhas (06/11)
- [ ] Help text para cada campo (07/11)

---

## 📊 Comparação: Original vs. Acelerado

| Métrica | Original | Acelerado |
|---------|----------|-----------|
| **Quando V1 começa** | 06/12/2026 | 01/11/2026 |
| **Quando V1 está pronto** | Q2 2027 (~15 semanas) | Q2 2027 (~12 semanas) |
| **Ganho** | Validação V0 | + 3 semanas de vantagem |
| **Risco** | Baixo | Médio (paralelo) |
| **Receita 2026** | R$ 4.3k-5.8k (V0) | R$ 4.3k-5.8k (V0) |
| **Receita 2027** | R$ 11k-27k | R$ 11k-27k |

---

## ✅ Decisão Final

**Executar V1 Acelerado porque:**

1. ✅ **Aprende enquanto constrói** — V0 retroalimenta V1 em tempo real
2. ✅ **Mais tempo de refino** — 3 semanas extras para polir antes de launch
3. ✅ **Reduz risco jurídico** — Incorpora EC 141 desde Sprint 1
4. ✅ **Pronto para Q2 2027** — Capitaliza o pico de interesse em Janeiro/Fevereiro 2027
5. ✅ **Não compromete V0** — V0 segue seu próprio calendário (diagnóstico manual)

---

**Versão:** 1.0 — Plano Acelerado V1 com EC 141  
**Status:** Pronto para começar HOJE  
**Próximo:** Executar S1/Sprint 1 paralelo
