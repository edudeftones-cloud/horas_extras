# Diagnóstico de Hora Extra e Impacto da Escala 5x2

## 📦 Produto

Serviço de diagnóstico executivo para empresas que precisam calcular o impacto financeiro da escala 5x2 em sua folha de pagamento, conforme a Emenda Constitucional 141/2026.

**Preço:** R$ 490 por diagnóstico  
**Vigência:** 16/12/2026 (início da obrigatoriedade)

---

## 🎯 O Que o Cliente Recebe

### 1. Calculadora Online (Gratuita)
- Simulador interativo de impacto da escala 5x2
- Cálculo automático do divisor (220h → 210h → 200h)
- Captura de leads qualificados
- **URL:** `calculadora-ec141.vercel.app` (pronto para deploy)

### 2. Diagnóstico Pago (R$ 490)
Relatório executivo de 30 minutos com 4 blocos:

1. **Custo Real de HE em R$**
   - Total do mês com encargos e DSR
   - Massa anualizada

2. **Concentração (Pareto)**
   - Setores que respondem por 80% do volume
   - Intensidade por colaborador

3. **Impacto do Divisor**
   - 44h → 42h: +4,76% (16/12/2026)
   - 42h → 40h: +10% cumulativo (~dez/2027)
   - Zero impacto se jornada ≤ 40h (art. 4º)

4. **Mapa de Dias Acionados**
   - Colaboradores em 6+ dias na mesma semana
   - Concentração a verificar

**Entrega:** PDF + call de 30min  
**Rodapé obrigatório:** Documento gerencial/financeiro (não é parecer jurídico)

---

## 📂 Estrutura de Arquivos

```
horas_extras/
├── _venda/                           ← VENDA & MARKETING
│   ├── README.md                     ← Este arquivo
│   ├── DECK-APRESENTACAO.md          ← Pitch para cliente
│   ├── PROPOSTA-COMERCIAL.md         ← Escopo e preço
│   ├── MANUAL-DIAGNOSTICO.md         ← Como executar o diagnóstico
│   ├── FAQ-CLIENTE.md                ← Perguntas frequentes
│   └── CHECKLIST-PRE-VENDA.md        ← Validação antes de cobrar
│
├── _calculadora/                     ← CALCULADORA WEB
│   ├── calculadora-ec141/            ← Projeto Astro + Preact (100% pronto)
│   │   ├── src/
│   │   ├── public/
│   │   ├── package.json
│   │   └── vitest.config.ts          ← 49 testes passando
│   └── DEPLOY.md                     ← Instruções Vercel
│
├── _he-app/                          ← NÚCLEO DO DIAGNÓSTICO
│   ├── He.App.csproj                 ← App .NET principal
│   ├── Domain/
│   │   ├── PlanilhaImportador.cs     ← ✅ Detecção fuzzy (6/8 arquivos)
│   │   ├── Choque.cs                 ← Cálculo do divisor
│   │   └── ...
│   └── tests/                        ← Testes unitários
│
└── docs/produto/                     ← DOCUMENTAÇÃO INTERNA
    ├── PLANO-VALIDACAO-IMPORTADOR.md ← Gate G0.1 (✅ FECHADO)
    ├── ESTRUTURA-OFERTA-DIAGNOSTICO.md
    ├── RESULTADO-GATE-G01.md         ← Detalhes técnicos
    ├── CHECKLIST-LANCAMENTO.md
    ├── ROTEIRO-DOSSIE-DIAGNOSTICO.md
    └── contatos-semana2.md           ← 20 contatos para S2

```

---

## 🚀 Status do Projeto

| Componente | Status | Detalhe |
|-----------|--------|---------|
| **Calculadora** | ✅ PRONTO | 49 testes passando, pronto para Vercel |
| **Importador He.App** | ✅ PRONTO | 6/8 arquivos XLSX (75% taxa sucesso) |
| **Gate G0.1** | ✅ FECHADO | Validação técnica completa |
| **Gate G0.2** | ⏳ PENDENTE | Revisor jurídico |
| **Gate G1** | ⏳ PENDENTE | 20 contatos + 1-2 diagnósticos pagos |

---

## 📋 Para Começar a Vender

### Fase 1: Hoje (até 08/11)
- [x] Implementar detecção fuzzy (Gate G0.1)
- [ ] Revisor jurídico valida rodapé (Gate G0.2)
- [ ] Listar 20 contatos reais (Gate G1 — `contatos-semana2.md`)

### Fase 2: Semana 2 (até 15/11) — PUBLICAR
- [ ] Publicar calculadora em `calculadora-ec141.vercel.app`
- [ ] LinkedIn: 3-5 posts sobre EC 141
- [ ] Mensagens diretas aos 20 contatos
- [ ] **Meta:** 30 leads qualificados OU 2 diagnósticos pagos

### Fase 3: Semana 3-4 (até 30/11) — EXECUTAR
- [ ] Entregar diagnósticos pagos
- [ ] Registrar questões reais do cliente
- [ ] Calibrar preço após 3 primeiras vendas

### Fase 4: Semana 5-6 (até 13/12) — CAPTURAR
- [ ] Push final antes da vigência (16/12/2026)
- [ ] Diagnósticos urgentes ("preciso saber HOJE")

---

## 🔧 Tecnologias

| Componente | Stack |
|-----------|-------|
| **Calculadora** | Astro 7, Preact 10, Tailwind 4, Zod 4, Vitest 5, Playwright |
| **Núcleo** | C# .NET 10, ClosedXML (XLSX), xUnit, Serilog |
| **Política de Preço** | 150% margem sobre custo horário (R$ 200/h → R$ 490) |

---

## 📞 Contato & Suporte

- **Produto:** Diagnóstico de Hora Extra
- **Criador:** Eduardo (solo, sem time, noites/finais de semana)
- **Restrições:** Zero PII transfer, LGPD compliance, sem violação/infração (termos)
- **SLA:** 48h resposta, 7 dias entrega

---

## 🎓 Próximas Etapas (2027)

Se houver demanda (≥3 vendas com repetição mensal), transformar em produto empacotado:
- Dashboard mensal automático
- Integração com sistemas de ponto (RM, Totvs, Exitus)
- Alertas de impacto em tempo real

---

**Última atualização:** 01/11/2026 14h  
**Status:** Pronto para oferta privada a 20 contatos
