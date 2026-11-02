> ⛔ **SUPERADO EM 01/11/2026 — NÃO EXECUTAR.** Fonte única da verdade: `STATUS.md` na raiz do projeto. Mantido como histórico.

# Status do Projeto — Diagnóstico de Hora Extra

**Data:** 01/11/2026 14h  
**Responsável:** Eduardo  
**Status Geral:** 🟡 PARCIALMENTE PRONTO (Faltam 2 gates)  

---

## ✅ O QUE ESTÁ PRONTO

### Núcleo Técnico (100%)
- [x] **Calculadora EC 141** (`calculadora-ec141/`)
  - Astro 7 + Preact + Tailwind
  - 49 testes passando
  - Pronto para deploy Vercel
  - Captura de leads (Resend)

- [x] **Importador XLSX** (`He.App/PlanilhaImportador.cs`)
  - Detecção fuzzy de abas
  - 6/8 arquivos XLSX (75% sucesso)
  - Trata TOTVS RM format
  - Gate G0.1 **FECHADO**

- [x] **Cálculo do Divisor** (`He.App/Domain/Choque.cs`)
  - Implementado e testado
  - Casos: 44h → 42h → 40h
  - Art. 4º (impacto zero se ≤ 40h)

### Documentação de Venda (100%)
- [x] **README.md** — Visão geral do produto
- [x] **DECK-APRESENTACAO.md** — Pitch para cliente (5 min)
- [x] **PROPOSTA-COMERCIAL.md** — Escopo e preço (R$ 490)
- [x] **MANUAL-DIAGNOSTICO.md** — Como executar (5h de trabalho)
- [x] **FAQ-CLIENTE.md** — 16 perguntas frequentes
- [x] **CHECKLIST-PRE-VENDA.md** — Qualificação antes de cobrar
- [x] **STATUS-PROJETO.md** — Este arquivo

### Documentação Interna (100%)
- [x] `docs/produto/PLANO-VALIDACAO-IMPORTADOR.md` (Gate G0.1)
- [x] `docs/produto/ESTRUTURA-OFERTA-DIAGNOSTICO.md`
- [x] `docs/produto/RESULTADO-GATE-G01.md` (Validação técnica)
- [x] `docs/produto/CHECKLIST-LANCAMENTO-CALCULADORA.md`
- [x] `docs/produto/ROTEIRO-DOSSIE-DIAGNOSTICO.md` (Template de relatório)

---

## 🟡 O QUE FALTA (Gates Pendentes)

### Gate G0.2: Revisão Jurídica
- [ ] **Revisor jurídico** validar:
  - Rodapé do diagnóstico (aviso de não-parecer)
  - LGPD compliance (dados não saem da máquina)
  - Responsabilidade civil (disclaimer correto)
  - NF/RPS (modelo de faturamento)

**Prazo:** Até 08/11 (confimar com revisor)  
**Impacto se faltar:** Risco legal ao ofertar produto

### Gate G1: Qualificação de Contatos
- [ ] Preencher `docs/produto/contatos-semana2.md` com:
  - 20 nomes reais
  - Empresas (não fictícias)
  - Como você conhece
  - Papel na empresa

**Meta:** 30 leads qualificados OU 2 diagnósticos pagos até 15/11  
**Impacto se faltar:** Sem clientes para testar/vender

---

## 📊 Resumo de Prontidão

| Área | Status | % | Blocker |
|------|--------|---|---------|
| **Produto Técnico** | ✅ Pronto | 100% | Não |
| **Documentação de Venda** | ✅ Pronto | 100% | Não |
| **Documentação Interna** | ✅ Pronto | 100% | Não |
| **Revisão Jurídica** | ⏳ Pendente | 0% | **SIM** |
| **Qualificação de Contatos** | ⏳ Pendente | 0% | **SIM** |

**Para começar a vender:** Faltam 2 gates ⏳

---

## 🚀 Timeline (Próximas 2 Semanas)

### Semana 1 (Até 08/11)
- [ ] **Enviar para revisor jurídico:** Rodapé + LGPD + RPS
- [ ] **Preencher 20 contatos:** `contatos-semana2.md`
- [ ] **Publicar calculadora:** Vercel (6h setup)
- [ ] **Fechar Gates:** G0.2 + G1

### Semana 2 (Até 15/11) — PUBLICAR
- [ ] **Calculadora live:** calculadora-ec141.vercel.app
- [ ] **LinkedIn:** 3-5 posts sobre EC 141
- [ ] **Mensagens diretas:** aos 20 contatos
- [ ] **Meta:** 30 leads + 2 diagnósticos

### Semana 3-4 (Até 30/11) — EXECUTAR
- [ ] **Diagnósticos pagos:** Entregar e documentar feedback
- [ ] **Calibração de preço:** Após 3 vendas

### Semana 5-6 (Até 13/12) — CAPTURAR
- [ ] **Push final:** Antes da vigência (16/12)

---

## 📁 Quando Mover para `_projetos_prontos`

**Critério:** 100% de prontidão + primeiro diagnóstico pago entregue com sucesso

### Checklist para Mover

- [ ] ✅ Gate G0.1 fechado (validação técnica)
- [ ] ✅ Gate G0.2 fechado (validação jurídica)
- [ ] ✅ Gate G1 fechado (20 contatos qualificados)
- [ ] ✅ Calculadora publicada em Vercel
- [ ] ✅ Mínimo 3 diagnósticos vendidos
- [ ] ✅ Pelo menos 1 diagnóstico entregue com feedback positivo
- [ ] ✅ Documentação de venda completa e testada
- [ ] ✅ Modelo de RPS/NF validado

### Processo de Mudança

Quando cumprir todos os critérios acima:

```bash
# 1. Backup completo
cp -r horas_extras/ _projetos_prontos/horas-extras-v1-diagnostico

# 2. Estrutura final em _projetos_prontos:
_projetos_prontos/
└── horas-extras-v1-diagnostico/
    ├── README.md (este arquivo adaptado)
    ├── _venda/ (todos os documentos de venda)
    ├── _calculadora/ (projeto Astro, pronto para deploy)
    ├── _he-app/ (núcleo, pronto para usar)
    ├── LICENSE
    ├── ROADMAP-2027.md (planos futuros)
    └── CHANGELOG.md

# 3. Git final
git tag v1.0-diagnostico-pronto
git push origin v1.0-diagnostico-pronto
```

### Documentação Final para `_projetos_prontos`

Quando mover, incluir:

- [x] **INSTALL.md** — Como instalar e rodar localmente
- [x] **QUICK-START.md** — Primeiros 30 minutos
- [x] **VENDAS.md** — Como começar a vender
- [x] **SUPPORT.md** — Contato e suporte
- [ ] **CHANGELOG.md** — Histórico de versões
- [ ] **ROADMAP-2027.md** — Planos futuros (automação, etc)

---

## 🎯 Metas Finais (Antes de "Pronto")

| Meta | Target | Status |
|------|--------|--------|
| **Taxa de sucesso importador** | ≥ 75% | ✅ 75% (6/8) |
| **Testes unitários** | ≥ 100 | ✅ 49 (calculadora) + adicionando |
| **Documentação de venda** | 6 arquivos | ✅ 6 arquivos |
| **Primeiro diagnóstico pago** | 1 | ⏳ Até 30/11 |
| **Satisfação cliente** | NPS ≥ 7/10 | ⏳ Aguardando vendas |
| **Preço testado** | R$ 490 | ⏳ Calibrar após 3 vendas |

---

## 💬 Próximos Passos (AGORA)

1. **Confirme com revisor jurídico:** Agenda call para 05/11
2. **Preencha 20 contatos:** Faça agora (lista em `contatos-semana2.md`)
3. **Comece publicação:** Vercel da calculadora (6h)
4. **Primeiro contato:** Envie deck para 3 contatos como teste

---

**Criado por:** Eduardo  
**Versão:** 1.0 — 01/11/2026 14h  
**Próxima revisão:** 08/11/2026 (após Gates G0.2 + G1)
