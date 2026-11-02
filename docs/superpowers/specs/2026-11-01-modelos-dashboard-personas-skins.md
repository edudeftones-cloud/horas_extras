> ⛔ **SUPERADO EM 01/11/2026 — NÃO EXECUTAR.** Fonte única da verdade: `STATUS.md` na raiz do projeto. Mantido como histórico.

# 📊 Modelos de Dashboard V1 — 4 Personas × 4 Skins

**Data:** 01/11/2026  
**Objetivo:** Detalhar os tipos de dashboard planejados para V1 (conceitual)  
**Recomendação:** Reduzir para 1 persona × 2 skins (do parecer adversarial)  

---

## 🎯 Decisão: 4 Personas ou 1?

### Original (Sprint 2)
**4 personas × 4 skins = 16 combinações**
- Tempo: 25–40h build
- Testes: 16 cenários para validar
- Manutenção: Alta
- **Status:** Parecer recomenda cortar

### Recomendado (Parecer Adversarial)
**1 persona × 2 skins = 2 combinações**
- Tempo: 5–8h build
- Testes: 2 cenários
- Manutenção: Baixa
- **Status:** ✅ Implementar isto

**Decisão:** Build 1 persona (CFO) com 2 skins (claro/escuro) por enquanto. Personas extras em V2.

---

## 👥 As 4 Personas (Conceitual)

### 1️⃣ **CFO / Financeiro**

**Quem é:** Diretor financeiro, controller, analista de custos

**O que vê:**
```
PAINEL CFO
═══════════════════════════════════════
💰 Custo Total HE em R$ (grande, destaque)
   R$ 8.500/mês → R$ 102.000/ano

📈 Impacto do Divisor (EC 141)
   Antes: R$ 8.500/mês
   Depois: R$ 8.900/mês (+4,76%)
   Anual: +R$ 4.800

🔴 Top 3 Setores (Pareto)
   Operação: 45% do custo
   Logística: 25% do custo
   Vendas: 10% do custo

📋 Variação Mês Anterior
   Setembro: R$ 8.200
   Outubro: R$ 8.500
   ▲ +3,6%

🎯 Ação: Revisar distribuição de HE
```

**Métrica principal:** R$ (não horas)
**Profundidade:** Executiva (3-5 números principais)
**Ação:** "Quanto vou gastar"

---

### 2️⃣ **RH / Gestão de Pessoas**

**Quem é:** Diretor de RH, analista de DP, gerente de folha

**O que vê:**
```
PAINEL RH
═══════════════════════════════════════
👥 Colaboradores com 6+ Dias Acionados
   12 colaboradores (concentração)
   
   João Silva: 6 dias (seg-sab)
   Maria Santos: 7 dias (seg-dom)
   Pedro Costa: 6 dias (seg-sab + feriado)

⚠️ Radar 5x2 Conformidade (EC 141)
   Colaboradores fora de 5x2: 12
   Recomendação: "Verificar com advogado"

📞 Mini-Painel por Gerência
   Operação: 8 colaboradores em 6+ dias
   Logística: 4 colaboradores em 6+ dias
   
   👉 Clicar para gerar relatório por gestor

💬 Templates WhatsApp/Email
   "Gestor, seu time HE em outubro:
    Custo: R$ 2.100
    Top colaborador: João (45%)
    [Link para mini-painel]"
```

**Métrica principal:** Pessoas (não R$)
**Profundidade:** Operacional (nomes, gerências)
**Ação:** "Quem está em risco de não-conformidade"

---

### 3️⃣ **Operacional / Gerente de Área**

**Quem é:** Gerente de departamento, supervisor, líder de turno

**O que vê:**
```
PAINEL OPERACIONAL
═══════════════════════════════════════
📅 Mapa de Dias Acionados (Heatmap)
   
   Setembro | Oct | Nov
   ─────────┼─────┼─────
   João   6 | 6  | 5
   Maria  7 | 6  | 7
   Pedro  5 | 6  | 6
   Ana    4 | 4  | 4

⚡ Padrões Encontrados
   - João sempre 6+ dias
   - Maria inclui domingos
   - Pedro cresceu em Oct
   
   ❓ Por quê?

📊 Comparativo Semanal
   Semana 1: 42h extras
   Semana 2: 38h extras
   Semana 3: 45h extras
   Semana 4: 40h extras

🎯 Top 3 Ações (Inteligência)
   1. Revisar escala de João (hab. 6 dias)
   2. Distribuir carga de Maria (domingos)
   3. Monitore Pedro (crescimento)
```

**Métrica principal:** Padrões visuais (heatmap)
**Profundidade:** Tática (semanas, tendências)
**Ação:** "Como ajustar a escala"

---

### 4️⃣ **Sala / Apresentação**

**Quem é:** Executivo em reunião, apresentação a stakeholders

**O que vê:**
```
DIAGNÓSTICO — OUTUBRO 2026
═══════════════════════════════════════
[Logo da empresa] [Data grande]

CUSTO TOTAL DE HORAS EXTRAS
R$ 8.500/mês

IMPACTO EC 141/2026 (16/12)
+4,76% = +R$ 400/mês

TOP 3 SETORES
┌─ Operação: 45%
├─ Logística: 25%
└─ Vendas: 10%

⚠️ 12 COLABORADORES EM 6+ DIAS

[Gráficos grandes, cores vivas]
[Botão: Exportar como PDF]
```

**Métrica principal:** Visual impact (grande)
**Profundidade:** Executiva (1 tela)
**Ação:** "Comunicar impacto"

---

## 🎨 As 4 Skins (Temas Visuais)

### Skin 1: **Profissional Padrão** (Azul corporativo)
```
Cores: Azul (#1a5490) + Cinza (#333333) + Branco
Fonte: Segoe UI / -apple-system
Layout: Cards com sombra suave
Botões: Azul com hover mais escuro
Gráficos: Cores corporativas discretas
```

### Skin 2: **Alto Contraste** (Preto & Branco + Amarelo)
```
Cores: Preto (#000000) + Branco (#FFFFFF) + Amarelo (#FFD700)
Fonte: Arial Bold (melhor legibilidade)
Layout: Bordas grossas, sem sombra
Botões: Amarelo com borda preta grossa
Gráficos: Branco com destaque em amarelo
→ Acessibilidade WCAG AA+
```

### Skin 3: **Daltonismo (CVD-Safe)** (Azul + Laranja + Cinza)
```
Cores: Azul (#0173B2) + Laranja (#DE8F05) + Cinza (#CC78BC)
Fonte: Segoe UI
Layout: Padrão corporativo
Botões: Azul com destaque laranja
Gráficos: Cores aprovadas por Paul Tol
→ Visível para deuteranopia, protanopia, tritanopia
```

### Skin 4: **Modo Escuro** (Dark mode)
```
Cores: Preto #1a1a1a + Branco #f0f0f0 + Azul #4a9eff
Fonte: Segoe UI
Layout: Cards com background escuro
Botões: Azul luminoso com hover
Gráficos: Cores claras em fundo escuro
→ Menos fadiga visual noturna
```

---

## 🔄 Matriz: Personas × Skins

```
                   | Profissional | Alto Contraste | CVD-Safe | Dark Mode |
                   |     Azul     |  Preto/Amarelo | Daltonismo| Escuro   |
───────────────────┼──────────────┼────────────────┼──────────┼──────────┤
CFO (R$ focus)     |     ✅       |      ⏳        |    ⏳    |    ⏳     |
RH (Pessoas focus) |     ✅       |      ⏳        |    ⏳    |    ⏳     |
Operacional (Hmap) |     ✅       |      ⏳        |    ⏳    |    ⏳     |
Sala (Big numbers) |     ✅       |      ⏳        |    ⏳    |    ⏳     |
───────────────────┼──────────────┼────────────────┼──────────┼──────────┤
Total build hours  | 25-40h total | +15h (se tudo) | +8h      | +6h      |
Recomendado        | 1 persona    | 2 skins        | (V2)     | (V2)     |
                   |              |                |          |          |
```

---

## 📐 Layout Base — CFO (Recomendado)

```html
┌─────────────────────────────────────────────────────────────┐
│                    DASHBOARD HORAS EXTRAS                   │
│                     Outubro/2026                             │
└─────────────────────────────────────────────────────────────┘

┌──────────────────┬──────────────────┬──────────────────────┐
│                  │                  │                      │
│  CUSTO TOTAL HE  │  IMPACTO DIVISOR │  TOP 3 SETORES      │
│  R$ 8.500/mês    │  +4,76%          │  (Gráfico Pareto)   │
│  (12 ano)        │  +R$ 400/mês     │                      │
│                  │                  │  Operação: 45%      │
└──────────────────┴──────────────────┴──────────────────────┘

┌──────────────────────────────────────────────────────────────┐
│  CONCENTRAÇÃO — 6+ DIAS ACIONADOS                            │
│                                                              │
│  12 colaboradores (lista com nomes + dias)                  │
│  ⚠️ "Concentração a verificar com seu advogado"             │
└──────────────────────────────────────────────────────────────┘

┌──────────────────────────────────────────────────────────────┐
│  VARIAÇÃO MÊS ANTERIOR                                       │
│  Setembro: R$ 8.200  →  Outubro: R$ 8.500  (▲ 3,6%)        │
└──────────────────────────────────────────────────────────────┘

┌──────────────────────────────────────────────────────────────┐
│  ⚡ TOP 3 FOCOS (Inteligência)                               │
│  1. Operação em domingos (12 colabs, 35h)                   │
│  2. Logística com recorrência (João: 6 domingos)            │
│  3. Impacto divisor (a partir de 16/12: +R$ 400/mês)        │
└──────────────────────────────────────────────────────────────┘

┌──────────────────────────────────────────────────────────────┐
│  DISCLAIMER                                                  │
│  "Este é um documento gerencial. Não é parecer jurídico.     │
│   Para temas legais, consulte seu advogado."               │
└──────────────────────────────────────────────────────────────┘
```

---

## 🚀 Recomendação Final (Parecer + Síntese Adversarial)

### ❌ NÃO faça (4 personas × 4 skins)
- 25–40h de build para 16 combinações
- Cada combinação precisa de testes (16 cenários)
- Maintenance burden alto
- Cliente fica confuso com escolhas

### ✅ FAÇA (1 persona × 2 skins)
- 5–8h de build (CFO + RH combined view)
- 2 skins: Profissional + CVD-Safe
- Manutenção simples
- Mais tempo para inteligência (módulos)

### 📈 V2 Pode Ter Múltiplas Personas
- "Modo CFO", "Modo RH", "Modo Operacional" como tabs
- Não como versões diferentes do produto
- Dentro de 1 dashboard unificado

---

## 📋 Componentes Padrão (Todos os Dashboards)

### Componente 1: **Card de Métrica**
```
┌─────────────────────┐
│ 💰 CUSTO TOTAL HE   │
│                     │
│  R$ 8.500/mês       │
│  (Comparado a:)     │
│  ▲ 3,6% vs set      │
└─────────────────────┘
```

### Componente 2: **Gráfico Pareto**
```
┌──────────────────────────────────┐
│ TOP 3 SETORES (80/20)            │
│                                  │
│ █████████ Operação (45%)         │
│ █████ Logística (25%)            │
│ ██ Vendas (10%)                  │
│ (resto: 20%)                     │
└──────────────────────────────────┘
```

### Componente 3: **Heatmap (Mapa de Dias)**
```
┌──────────────────────────────────┐
│ DIAS ACIONADOS (Mapa Calor)      │
│                                  │
│ João      ████████░░ 6 dias      │
│ Maria     █████████░ 7 dias      │
│ Pedro     ████████░░ 6 dias      │
│ Ana       ░░░░░░░░░░ 4 dias      │
└──────────────────────────────────┘
```

### Componente 4: **Lista de Ações**
```
┌──────────────────────────────────┐
│ ⚡ TOP 3 FOCOS DESTA SEMANA      │
│                                  │
│ 1. Operação em domingos          │
│    12 colabs, 35h extras         │
│    Ação: Revisar escala          │
│                                  │
│ 2. Logística com recorrência     │
│    João: 6 domingos seguidos     │
│    Ação: Conversa 1:1            │
└──────────────────────────────────┘
```

### Componente 5: **Mini-Painel Gestor**
```
┌──────────────────────────────────┐
│ 📧 MENSAGEM WhatsApp/EMAIL       │
│                                  │
│ "Gestor, seus dados HE:          │
│  Custo: R$ 2.100                 │
│  Variação: ▼ 5%                  │
│  Top: João (45%)                 │
│  [Link para análise completa]"   │
│                                  │
│ [Botão: Copiar] [Enviar]         │
└──────────────────────────────────┘
```

---

## 🎬 Fluxo de Escolha (UX)

### Opção 1: Automático (Recomendado)
```
User abre dashboard
  ↓
Sistema detecta: "É CFO?" (por role/email)
  ↓
Carrega persona CFO + skin padrão (Profissional)
  ↓
User clica: "Mudar tema" → Skin CVD-Safe
  ↓
Pronto
```

### Opção 2: Manual
```
User abre dashboard
  ↓
Dropdown: "Qual é seu perfil?"
  ○ CFO (R$ focus)
  ○ RH (Pessoas focus)
  ○ Operacional (Heatmap)
  
User seleciona: CFO
  ↓
Dropdown: "Qual é seu tema?"
  ○ Profissional (Azul)
  ○ Alto Contraste
  ○ CVD-Safe
  ○ Dark Mode
  
User seleciona: Profissional
  ↓
Dashboard carrega
```

---

## 📊 Tempo de Build por Approach

### Approach 1: 4 Personas × 4 Skins ❌
```
Base HTML/CSS: 10h
Persona CFO: 8h
Persona RH: 8h
Persona Operacional: 8h
Persona Sala: 6h
Skin 1 (Profissional): 2h
Skin 2 (Alto Contraste): 4h
Skin 3 (CVD-Safe): 4h
Skin 4 (Dark Mode): 3h
Testes (16 cenários): 10h
───────────────────
TOTAL: 63h
```

### Approach 2: 1 Persona × 2 Skins ✅
```
Base HTML/CSS: 6h
Persona CFO (combinada RH): 4h
Skin 1 (Profissional): 2h
Skin 2 (CVD-Safe): 3h
Testes (2 cenários): 2h
───────────────────
TOTAL: 17h (Restam 26h para inteligência!)
```

---

## ✅ Decisão Final

**Build V1 com:**
- 1 Persona: **CFO (com elementos RH/Operacional em abas)**
- 2 Skins: **Profissional (padrão) + CVD-Safe (acessibilidade)**
- 5 Componentes padrão: Cards + Pareto + Heatmap + Ações + Mini-painel
- Testes: 2 cenários (profissional + contraste)

**Tempo economizado:** 46h → usar para:
- 7 módulos de inteligência (20-25h)
- Skill PowerShell (15-20h)
- Testes e QA (10-15h)

**V2 pode ter:**
- Múltiplas personas como abas
- Temas adicionais (dark mode, etc)
- White-label customização

---

**Versão:** 1.0 — Modelos Dashboard Conceitual  
**Recomendação:** 1 persona × 2 skins (aceitar parecer)  
**Status:** Pronto para Sprint 1 quando V0 validado
