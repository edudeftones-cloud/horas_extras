> ⛔ **SUPERADO EM 01/11/2026 — NÃO EXECUTAR.** Fonte única da verdade: `STATUS.md` na raiz do projeto. Mantido como histórico.

# 🚀 4 Sprints — Dashboard + Skill (V1 Produto Escalável)

**Base:** Plano original do produto low-ticket (2026-11-01)  
**Status:** Bloqueado até V0 validação (3+ diagnósticos pagos)  
**Quando inicia:** IF validação V0 bem-sucedida  
**Total estimado:** 50-80h  

---

## 📋 **SPRINT 1: Desacoplamento + Pasta Padrão + Importador Visual**

**Duração:** ~12-15h  
**Objetivo:** Dashboard roda standalone (sem servidor) + lê dados de pasta automática

### Etapas

#### 1.1 Desacoplamento do Painel
**O que fazer:**
- [ ] Separar `painel.js` do backend .NET
- [ ] Fazer funcionar em `file://` (sem CORS)
- [ ] Versão "standalone" vs "conectada ao servidor"

**Tecnicamente:**
```javascript
// Antes: painel.js depende de /api/resultado
// Depois: 
if (window.location.protocol === 'file://') {
  // Carrega dados de dados_painel.js local
  loadFromLocalFile()
} else {
  // Conecta a servidor
  fetchFromAPI()
}
```

**Arquivos afetados:**
- `src/painel/painel.js` (refactor)
- Criar `src/painel/standalone-loader.js`

**Resultado esperado:**
- Dashboard abre em `file://` sem erros
- Dados vêm de `02_processados/dados_painel.js`

---

#### 1.2 Auto-Load da Pasta Padrão
**O que fazer:**
- [ ] Dashboard lê `02_processados/dados_painel.js` automaticamente
- [ ] Cria `03_historico_competencias/` com backups mensais
- [ ] Detecta quando arquivo mudou (recarrega automático)

**Pasta padrão esperada:**
```
📁 Kit_Inteligencia/
├── 📄 Abrir_Painel.html ← Abre painel.js
├── 📂 01_arquivos_brutos/
│   └── 📄 relatório_ponto.xlsx
├── 📂 02_processados/
│   ├── 📄 dados_painel.js ← Gerado pela Skill
│   ├── 📄 relatorio_qualidade.json
│   └── 📄 competencia_anterior.js
└── 📂 03_historico_competencias/
    └── 📄 2026-10_outubro.js
```

**Tecnicamente:**
```javascript
// Em painel.js
fetch('./02_processados/dados_painel.js')
  .then(r => r.text())
  .then(evalJS) // executa dados_painel.js
  .catch(err => showError('Coloque arquivo em 02_processados'))
```

**Resultado esperado:**
- Abrir `Abrir_Painel.html` → Dashboard carrega dados automaticamente
- Sem cliques extra

---

#### 1.3 Modo Demo
**O que fazer:**
- [ ] Dashboard com dados fake pré-carregados
- [ ] Botão "Demo" que carrega números de exemplo
- [ ] Usuário vê como funciona sem enviar dados reais

**Resultado esperado:**
- Novo usuário clica "Demo" → vê dashboard com números exemplo
- Motivação: "Vou testar com meus dados"

---

#### 1.4 Importador Visual (Drag & Drop)
**O que fazer:**
- [ ] Interface drag-and-drop visual
- [ ] Usuario solta arquivo em `01_arquivos_brutos/`
- [ ] Detecta colunas automaticamente (1 aba ou 2 abas)

**Tecnicamente:**
```html
<div class="drop-zone" id="importador">
  Arraste seu arquivo aqui OU clique para selecionar
</div>
```

- Detect colunas: "Chapa", "Data", "Minutos", etc
- Se 2 abas: "EXTRAS" e "GESTORES POR SEÇÃO"
- Fallback fuzzy (do importador He.App que já existe)

**Resultado esperado:**
- User arrasta XLSX → Sistema processa
- Status visual: "✅ 150 linhas processadas"

---

## 📊 **SPRINT 2: 7 Módulos de Inteligência**

**Duração:** ~20-25h  
**Objetivo:** Adicionar os 7 "painéis inteligentes" ao dashboard

### Etapas

#### 2.1 Simulador de Impacto Financeiro (R$)
**O que fazer:**
- [ ] 3 modos: Valor-hora médio global / Por função / Nominal
- [ ] Slider para "Meta de economia anual"
- [ ] Cálculo: HE × (50% ou 100%) × encargos + DSR

**Resultado:**
```
Custo atual: R$ 8.500/mês
Simulação 5x2: R$ 8.900/mês (+ R$ 400)
Economia se reduzir em 20%: R$ 1.680/ano
```

---

#### 2.2 Radar de Conformidade Operacional (CLT)
**O que fazer:**
- [ ] Extrapolação diária (parametrizável, padrão >2h)
- [ ] Ranking de habitualidade/recorrência
- [ ] Concentração em domingos/feriados
- [ ] Disclaimer jurídico claro

**Visual esperado:**
```
⚠️ Colaboradores acionados 6+ dias na semana:
├─ João Silva: 6 dias (segunda a sábado)
├─ Maria Santos: 7 dias
└─ Pedro Costa: 6 dias (inclui feriado)

Concentração a verificar com seu time.
```

---

#### 2.3 Intensidade Per Capita & Pareto 80/20
**O que fazer:**
- [ ] Gráfico: Volume total vs Horas/colaborador
- [ ] Curva de Pareto: qual 20% gera 80% do custo
- [ ] Paleta CVD-safe (daltonismo zero)

**Visual esperado:**
```
Top 3 Setores que geram 80% do custo:
1. Operação (45%)
2. Logística (25%)
3. Vendas (10%)
```

---

#### 2.4 Comparativo Multi-Competência (Mês Atual vs Anterior)
**O que fazer:**
- [ ] Badges de variação percentual (▲/▼ %)
- [ ] Rankings de Diretoria, Gerência, Supervisão
- [ ] Carrega `competencia_anterior.js` automaticamente

**Visual esperado:**
```
Setembro: R$ 8.500 HE
Outubro: R$ 8.200 HE
Variação: ▼ 3.5%
```

---

#### 2.5 Gerador de Cobrança & Mini-Painéis
**O que fazer:**
- [ ] Texto formatado para WhatsApp/E-mail em 1 clique
- [ ] Dossiê PDF A4 (`@media print`)
- [ ] Mini-painel HTML exclusivo do gestor (com selo viral)

**Resultado:**
```
Copiar para WhatsApp:
"Gestor, seus dados HE em outubro:
Custo: R$ 2.100
Variação: ▼ 5%
Colaborador top: João (45% do custo)
→ [Link para mini-painel privado]"
```

---

#### 2.6 Modo Apresentação Executiva
**O que fazer:**
- [ ] Tela cheia (Modo TV/Reunião)
- [ ] Upload de logo da empresa (white-label instantâneo)
- [ ] Nome da empresa customizado

**Resultado:**
- Abrir em sala de reunião: "DIAGNOSTICO XYZ EMPRESA — OUTUBRO 2026"
- Números em grande, gráficos em cores

---

#### 2.7 Card "⚡ Top 3 Focos de Ação da Semana"
**O que fazer:**
- [ ] Destaque em linguagem natural
- [ ] Botão "Cobrar agora" (integra com WhatsApp)
- [ ] Recorrência e intensidade

**Visual esperado:**
```
⚡ TOP 3 FOCOS DESTA SEMANA

1. Operação em domingos
   12 colaboradores, 35h extras
   Ação: Revisar escala

2. Logística com recorrência alta
   João Silva: 6 domingos seguidos
   Ação: Conversa 1:1

3. Impacto do divisor
   A partir de 16/12: +R$ 400/mês
   Ação: Comunicar ao CFO
```

---

## 🔧 **SPRINT 3: Skill + Automação + Manual**

**Duração:** ~15-20h  
**Objetivo:** Skill PowerShell que converte arquivo bruto → dados prontos para painel

### Etapas

#### 3.1 Skill.md (MCP-compatible)
**O que fazer:**
- [ ] SKILL.md padrão (para Claude Code, Antigravity, Cursor)
- [ ] Funciona sem need de terminal expert
- [ ] Compatível com MCP

**Conteúdo:**
```markdown
# Skill: Converter Arquivo de Ponto para Dashboard

## Input
Coloque arquivo em `01_arquivos_brutos/relatorio.xlsx`

## Saída
Gera `02_processados/dados_painel.js` com estrutura:
```json
{
  "periodo": "Outubro/2026",
  "lancamentos": [...],
  "secoes": [...]
}
```

## Uso
1. Baixe a pasta do Kit
2. Coloque arquivo em 01_arquivos_brutos/
3. Execute a Skill
4. Abra dashboard
```

---

#### 3.2 Motor de Conversão (PowerShell)
**O que fazer:**
- [ ] `motor_conversao.ps1` que lê XLSX bruto
- [ ] Reconcilia linhas: `Total_Brutas == Total_Válidas + Total_Quarentena`
- [ ] Gera `dados_painel.js` (JSONP format)
- [ ] Gera `relatorio_qualidade.json` (auditoria)

**Tecnicamente:**
```powershell
# motor_conversao.ps1
param([string]$arquivo)

$xlsx = Import-Excel $arquivo
$validas = 0
$quarentena = 0

foreach ($linha in $xlsx) {
  if (ValidarLinha $linha) {
    $validas++
  } else {
    $quarentena++
  }
}

# Saída
$painel = @{
  periodo = "Outubro/2026"
  lancamentos = $validasData
  qualidade = @{
    total = $xlsx.Count
    validas = $validas
    quarentena = $quarentena
  }
}

$painel | ConvertTo-Json | Out-File "02_processados/dados_painel.js"
```

---

#### 3.3 Atualizar_Dados_da_Pasta.bat
**O que fazer:**
- [ ] Script Windows que roda `motor_conversao.ps1`
- [ ] Clique duplo → processa arquivo
- [ ] Sem need de terminal

**Conteúdo:**
```batch
@echo off
powershell -NoProfile -ExecutionPolicy Bypass ^
  -File "%~dp0motor_conversao.ps1" ^
  -arquivo "%~dp0\01_arquivos_brutos\*.xlsx"
echo.
echo ✅ Dados atualizados! Abra Abrir_Painel.html
pause
```

---

#### 3.4 Manual Interativo 3 Minutos
**O que fazer:**
- [ ] HTML que explica em 3 minutos
- [ ] Screenshots dos passos
- [ ] Vídeo de 90 segundos (opcional)

**Estrutura:**
1. **Passo 1:** Coloque arquivo em `01_arquivos_brutos/`
2. **Passo 2:** Clique `Atualizar_Dados_da_Pasta.bat`
3. **Passo 3:** Abra `Abrir_Painel.html`
4. **Pronto:** Dashboard carregou!

---

#### 3.5 Prompts Universais (ChatGPT + Claude Web)
**O que fazer:**
- [ ] `PROMPT_UNIVERSAL_CHATGPT_CLAUDE.md`
- [ ] Para quem usa ChatGPT/Claude sem terminal
- [ ] Copy-paste direto no chat

**Conteúdo:**
```markdown
# Processar Arquivo de Ponto (sem terminal)

Você: [cola arquivo em formato JSON]

"Processe este arquivo:
- Extraia: chapa, data, minutos
- Valide: data entre início-fim do período
- Agrupe por: chapa, data
- Duplique se >1 lançamento/dia/chapa
- Saída: JSON estruturado
```

---

## 🎨 **SPRINT 4: Calculadora Gratuita + Página de Vendas**

**Duração:** ~10-15h  
**Objetivo:** Lead magnet + landing page

### Etapas

#### 4.1 Calculadora Gratuita (Lead Magnet)
**O que fazer:**
- [ ] Versão expandida da calculadora (já existe!)
- [ ] Inputs: headcount + HE mensal em R$ + jornada
- [ ] Resultado: impacto em R$ + gráfico
- [ ] Captura: nome, email, empresa

**Já existe:**
- ✅ Calculadora Astro pronta
- ✅ 49 testes passando
- ✅ Falta: publicar em Vercel

---

#### 4.2 Página de Vendas
**O que fazer:**
- [ ] Landing page do Kit (não do serviço V0)
- [ ] Copy: "Kit Inteligência de Horas Extras"
- [ ] Benefícios: automação, economia, conformidade
- [ ] CTA: Download Kit por R$ 97-147

**Seções:**
1. **Hero:** Problema (HE cara, manual, sem visibilidade)
2. **Solução:** Dashboard + Skill automático
3. **Benefícios:** Economia X%, Tempo reduzido, Legal-friendly
4. **Social proof:** Casos de uso
5. **CTA:** Compre agora (Kiwify/Hotmart)

---

#### 4.3 Certificação de Qualidade
**O que fazer:**
- [ ] Reality Checker: testa em 3+ navegadores (Chrome, Safari, Edge)
- [ ] CVD-safe: valida cores para daltonismo
- [ ] Performance: < 2s load
- [ ] Mobile: responsive em celular

**Checklist:**
- [ ] Chrome 120+
- [ ] Safari 17+
- [ ] Edge 120+
- [ ] Mobile: iPhone 12+
- [ ] Tablet: iPad
- [ ] Cores: CVD-safe
- [ ] Load: < 2s
- [ ] Acessibilidade: WCAG AA

---

## 📊 **Tabela Resumida — 4 Sprints**

| Sprint | Foco | Horas | Entrega |
|--------|------|-------|---------|
| **1** | Standalone + Pasta Padrão + Importador | 12-15h | Dashboard roda local |
| **2** | 7 Módulos Inteligência | 20-25h | Dashboard completo |
| **3** | Skill + Automação + Manual | 15-20h | Motor conversão pronto |
| **4** | Calculadora Lead Magnet + Vendas | 10-15h | Kit pronto para vender |
| **TOTAL** | | **57-75h** | **Kit V1 completo** |

---

## ✅ **Pré-requisitos (Antes de começar)**

- [ ] V0 validado (3+ diagnósticos pagos)
- [ ] He.App importador fuzzy funcionando
- [ ] Calculadora publicada em Vercel
- [ ] Revisor jurídico aprovou disclaimer
- [ ] 20+ contatos testados com V0

---

## 🎯 **Sequência de Execução**

```
Sprint 1 (1 semana)
    ↓
Sprint 2 (2 semanas)
    ↓
Sprint 3 (1.5 semana)
    ↓
Sprint 4 (1 semana)
    ↓
✅ KIT COMPLETO
    ↓
QA + Testes (1 semana)
    ↓
Publicar em Kiwify/Hotmart
```

**Timeline:** 6-8 semanas (IF trabalho full-time)

---

## 🚀 **Gatilho de Início**

**QUANDO:** Após V0 validação (esperado 06/12/2026)  
**DECISÃO:** Em S5 do Cenário C, você decide:
- ✅ SIM → Iniciar Sprint 1
- ❌ NÃO → Continuar apenas com serviço V0

**Kill criterion:** If < 3 V0 vendas → Não construir V1

---

**Versão:** 1.0 — Sprints detalhados  
**Base:** Plano original low-ticket (superado, mas sprints valem)  
**Status:** Bloqueado até V0 sucesso  
**Próximo:** Validar V0 (até 06/12), então decidir V1
