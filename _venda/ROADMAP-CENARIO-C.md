# 🎯 Roadmap Cenário C — 6 Semanas, 5 Gates, ~60h

**Documento base:** `docs/superpowers/specs/2026-11-01-cenario-c-diagnostico-pago-design.md`

Este documento traduz o Cenário C em um **plano executável com gates de validação**.

---

## 📊 Resumo Executivo

| Semana | Período | Entrega | Horas | Gate |
|--------|---------|---------|-------|------|
| **S1** | até 08/11 | Calculadora + 20 contatos | ~10h | **G0** |
| **S2** | até 15/11 | Publicar + Contatar | ~10h | **G1** |
| **S3-S4** | até 29/11 | Entregar diagnósticos | ~20h | **G2-G3** |
| **S5** | até 06/12 | Spec do produto + calibração | ~8h | **G4** |
| **S6** | até 13/12 | Captação pré-vigência | ~8h | **G5** |

**Total:** ~60h em 6 semanas  
**Resultado final:** Decisão se constrói produto empacotado (2027)

---

## ✅ SEMANA 1 — Gate G0 (até 08/11)

### Entrega: Calculadora + 20 Contatos Listados

**O que precisa estar pronto:**
- [x] Calculadora do Choque 5x2 online
- [x] 20 nomes reais em `contatos-semana2.md`
- [x] Roteiro de 1 página do dossiê

**Horas estimadas:** ~10h  
**Horas usadas:** ✅ FEITO (hoje)

### Checklist G0

- [x] Calculadora Astro criada (`calculadora-ec141/`)
- [x] 49 testes passando
- [x] Captura de leads (Resend)
- [x] Roteiro de dossiê em `roteiro-dossie-diagnostico.md`
- [ ] **TODO:** Publicar em Vercel (6h — fica para amanhã)
- [ ] **TODO:** Preencher 20 contatos reais em `contatos-semana2.md`

**Status:** 50% — Falta publicação e contatos

---

## 📱 SEMANA 2 — Gate G1 (até 15/11)

### Entrega: 30 Cadastros OU 2 Diagnósticos Pagos

**O que precisa acontecer:**
- [ ] Calculadora publicada em `calculadora-ec141.vercel.app`
- [ ] 3-5 posts no LinkedIn sobre cálculo do divisor
- [ ] Mensagens diretas aos 20 contatos
- [ ] Respostas em fóruns de DP/RH com números reais

**Horas estimadas:** ~10h

### Estratégia de Contato

**Passo 1: Preparar Conteúdo LinkedIn (2h)**
- Post 1: "EC 141 muda a jornada em 16/12 — quanto custa?"
- Post 2: Cálculo real do divisor (220 → 210 = +4,76%)
- Post 3: Impacto acumulado em 2027 (+10%)
- Post 4: Histórico de quem tem jornada 40h (zero impacto)
- Post 5: Callout para diagnóstico pago

**Passo 2: Alcançar 20 Contatos (6h)**
```
Para cada contato:
1. LinkedIn DM ou WhatsApp
2. Enviar link calculadora
3. Se interessado: enviar PROPOSTA-COMERCIAL.md
4. Agendar call de 15min
```

**Passo 3: Registrar Cadastros (2h)**
- Cada clique na calculadora = lead gerado
- Meta: 30 leads qualificados OU 2 vendas

### Checklist G1

- [ ] Calculadora publicada em Vercel
- [ ] 3-5 posts no LinkedIn agendados/publicados
- [ ] 20 contatos contatados (WhatsApp/LinkedIn/E-mail)
- [ ] 30+ cadastros na calculadora
  - OU
- [ ] 2 diagnósticos pagos (PIX recebido)

**Gatilho de Kill:** < 30 cadastros **E** 0 vendas → trocar canal

---

## 📊 SEMANAS 3-4 — Gates G2-G3 (até 29/11)

### Entrega: Diagnósticos Entregues + Documentação de Fricções

**G2 (22/11):** 1º diagnóstico entregue  
**G3 (29/11):** Cada export = fixture para testes

**O que precisa acontecer:**
- [ ] Receber relatórios de ponto dos clientes pagantes
- [ ] Processar em He.App
- [ ] Montar dossiê (4 blocos)
- [ ] Fazer call de 30min
- [ ] Registrar cada fricção:
  - Qual formato do arquivo?
  - Quais colunas faltaram?
  - Quanto tempo de análise?
  - Qual pergunta o cliente fez?

**Horas estimadas:** ~20h (5h por diagnóstico × 4 diagnósticos)

### Template de Documentação (Por Cliente)

Salvar em `docs/clientes/`:

```
CLIENTE: [Nome Empresa]
DATA: [data]
ARQUIVO: [nome arquivo recebido]
FORMATO: [XLSX/CSV/PDF]
COLUNAS: [quais colunas tinha? faltou alguma?]
TEMPO_ANALISE: [quantas horas?]
TEMPO_CALL: [30 min?]
PERGUNTAS: [quais perguntas fez?]
FRICCOES: [o que deu trabalho?]
FEEDBACK: [satistação?]
```

### Checklist G2-G3

- [ ] 1º diagnóstico entregue (22/11)
- [ ] Call realizada
- [ ] Feedback documentado
- [ ] Cada export processado = fixture em testes
- [ ] Tempo médio por diagnóstico < 6h
  - (Se > 6h → preço precisa subir ou escopo reduzir)

**Gatilho de Kill:** Tempo médio > 6h → revisar preço de R$ 490

---

## 📝 SEMANA 5 — Gate G4 (até 06/12)

### Entrega: Spec do Produto + Calibração de Preço

**O que precisa acontecer:**
- [ ] 3+ diagnósticos pagos (meta mínima)
- [ ] Analisar padrões dos 3+ casos:
  - Qual é o tempo real de entrega?
  - Qual é a fricção mais comum?
  - Qual pergunta todos fazem?
  - Qual é a taxa de satisfação?
- [ ] Escrever spec do **Produto Empacotado** baseado em casos reais
- [ ] Calibrar preço (se > 6h, subir de R$ 490)

**Horas estimadas:** ~8h

### Spec Mínima do Produto

Se houver 3+ vendas com sucesso, escrever:

1. **Estrutura do Kit** — pasta padrão baseada em casos reais
2. **Skill de Automação** — regras que precisam ser genéricas
3. **Manual do Comprador** — o que aprendeu com perguntas reais
4. **Calculadora Gratuita** — versão expandida (lead magnet)

### Checklist G4

- [ ] 3 diagnósticos pagos recebidos
- [ ] Feedback de todos documentado
- [ ] Padrões identificados
- [ ] Spec do produto escrita
- [ ] Preço calibrado (R$ 490 ou novo valor)

**Gatilho de Kill:** < 3 diagnósticos pagos → **NÃO CONSTRUIR** produto empacotado

---

## 🚀 SEMANA 6 — Gate G5 (até 13/12)

### Entrega: Captação Pré-Vigência + Decisão Final

**O que precisa acontecer:**
- [ ] Push final de contato (vigência é 16/12)
- [ ] Conteúdo com **data correta** (16/12, não 15/12)
- [ ] Últimos diagnósticos vendidos
- [ ] **Decisão:** Construir produto empacotado em 2027? SIM/NÃO

**Horas estimadas:** ~8h

### Conteúdo Pré-Vigência

**Post 1 (até 10/12):** "Contagem regressiva — Faltam 6 dias para a EC 141 vigorar"  
**Post 2 (até 12/12):** "Última chance para diagnóstico antes de 16/12"  
**DM (até 15/12):** Mensagem de urgência aos contatos indecisos

### Checklist G5

- [ ] 3-5 posts sobre EC 141 publicados
- [ ] Contagem de datas correta (16/12 = vigência)
- [ ] Último push de vendas feito
- [ ] **Reunião de Decisão:**
  - [ ] Pelo menos 3 diagnósticos pagos e entregues? → Construir produto
  - [ ] Menos de 3? → Pausar produto, continuar serviço

---

## 🏁 DECISÃO FINAL — Quando Mover para `_projetos_prontos`

### Critério: 3+ Diagnósticos Pagos + 1º Feedback Positivo

**Checklist para Mover:**
- [x] Gate G0 — Calculadora + 20 contatos
- [ ] Gate G1 — 30 cadastros OU 2 vendas
- [ ] Gate G2 — 1º diagnóstico entregue
- [ ] Gate G3 — Cada export = fixture
- [ ] Gate G4 — 3 diagnósticos pagos
- [ ] Gate G5 — Decisão de construir produto

### Processo de Mudança

Quando todos os 6 gates ✅:

```bash
# Backup completo
cp -r horas_extras/ _projetos_prontos/horas-extras-diagnóstico-v1

# Estrutura final
_projetos_prontos/
└── horas-extras-diagnóstico-v1/
    ├── README.md (adaptado)
    ├── _venda/ (todos documentos)
    ├── _calculadora/ (Astro pronto)
    ├── _he-app/ (núcleo pronto)
    ├── ROADMAP-CENARIO-C.md (este arquivo)
    ├── TESTES-REAIS.md (log dos 3+ diagnósticos)
    ├── FEEDBACK-CLIENTES.md (compilado)
    ├── SPEC-PRODUTO-2027.md (se for construir)
    └── git tag v1.0-diagnóstico-validado

# Push
git push origin v1.0-diagnóstico-validado
```

---

## 📋 Critérios de Kill (Parar Tudo)

| Data | Critério | Ação |
|------|----------|------|
| **15/11** | < 30 cadastros **E** 0 vendas | Trocar canal (LinkedIn → Facebook/Grupos/Direto) |
| **29/11** | < 1 diagnóstico entregue | Pausar até descobrir o problema |
| **06/12** | < 3 diagnósticos pagos | **NÃO CONSTRUIR** produto empacotado |
| **13/12** | Tempo médio > 6h/diagnóstico | Subir preço ou reduzir escopo |
| **31/01/2027** | Produto construído + < 10 vendas | Parar de adicionar features |

---

## 📊 Métricas para Rastrear

| Métrica | Meta | Frequência |
|---------|------|-----------|
| Calculadora cliques | 30+ | Semanal (S2+) |
| Calculadora → lead | 30+ | Semanal (S2+) |
| Leads → diagnóstico pago | ≥ 1/15 | Semanal (S2+) |
| Tempo de entrega | < 6h | Por diagnóstico |
| Taxa de satisfação (NPS) | ≥ 7/10 | Por diagnóstico |
| LinkedIn engagement | 3-5 posts | Semanal (S2-S6) |

---

## 🎯 Seu Próximo Movimento (Agora)

1. **Hoje (01/11):**
   - [x] Estrutura de venda criada
   - [x] Implementação fuzzy testada
   - [ ] TODO: Publicar calculadora em Vercel (6h amanhã)

2. **Amanhã (02/11):**
   - [ ] Publicar calculadora
   - [ ] Contatar revisor jurídico
   - [ ] Começar preencher 20 contatos

3. **Até 08/11 (Gate G0):**
   - [ ] Calculadora no ar
   - [ ] 20 contatos listados
   - [ ] Tudo pronto para S2

---

**Versão:** 1.0 Cenário C  
**Data:** 01/11/2026  
**Status:** Pronto para executar — faltam 2 ações de hoje
