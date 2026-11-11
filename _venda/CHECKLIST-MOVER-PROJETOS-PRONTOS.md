# ✅ Checklist — Quando Mover para `_projetos_prontos`

**Objetivo:** Este documento lista TUDO que precisa estar 100% pronto para mover o projeto de `horas_extras` para `_projetos_prontos/horas-extras-diagnóstico-v1`.

**Critério:** 3+ diagnósticos pagos entregues com feedback positivo.

---

## 🎯 Pré-Requisitos (Antes de Mover)

### Técnico (100% Pronto)
- [x] Calculadora implementada (49 testes)
- [x] Importador He.App testado (6/8 XLSX)
- [x] Gate G0.1 validado (fuzzy detection)
- [ ] Calculadora publicada em Vercel
- [ ] Testada em 3+ navegadores
- [ ] Performance < 2s de carregamento

### Comercial (100% Pronto)
- [x] DECK-APRESENTACAO.md (pitch)
- [x] PROPOSTA-COMERCIAL.md (T&C)
- [x] MANUAL-DIAGNOSTICO.md (execução)
- [x] FAQ-CLIENTE.md (16 perguntas)
- [x] CHECKLIST-PRE-VENDA.md (qualificação)
- [x] ROADMAP-CENARIO-C.md (gates)
- [x] COMECE-AQUI.md (quick start)

### Gates de Validação (3/5 Completos)
- [x] **G0 (08/11):** Calculadora + 20 contatos
  - [x] Calculadora pronta
  - [ ] 20 contatos preenchidos
  - [ ] Revisor jurídico aprovado
  
- [ ] **G1 (15/11):** 30 cadastros OU 2 vendas
  - [ ] Calculadora publicada
  - [ ] 30+ leads capturados
  - [ ] OU 2 diagnósticos pagos
  
- [ ] **G2 (22/11):** 1º diagnóstico entregue
  - [ ] PDF gerado
  - [ ] Call realizada
  - [ ] Feedback coletado
  
- [ ] **G3 (29/11):** Fricções documentadas
  - [ ] 3+ diagnósticos = 3+ fixtures
  - [ ] Padrões identificados
  - [ ] Tempo médio < 6h
  
- [ ] **G4 (06/12):** 3 diagnósticos pagos
  - [ ] 3+ vendas confirmadas
  - [ ] 3+ deliveries completadas
  - [ ] Feedback compilado
  - [ ] Preço calibrado
  
- [ ] **G5 (13/12):** Decisão sobre produto
  - [ ] Análise se vai construir ou não
  - [ ] Spec escrita (se SIM)
  - [ ] Resultado final documentado

---

## 📋 Documentação (Deve Estar Completa)

### Na Pasta `_venda/`
- [x] README.md ✅
- [x] COMECE-AQUI.md ✅
- [x] DECK-APRESENTACAO.md ✅
- [x] PROPOSTA-COMERCIAL.md ✅
- [x] MANUAL-DIAGNOSTICO.md ✅
- [x] FAQ-CLIENTE.md ✅
- [x] CHECKLIST-PRE-VENDA.md ✅
- [x] ROADMAP-CENARIO-C.md ✅
- [ ] **TESTES-REAIS.md** (novo — log dos 3+ casos)
- [ ] **FEEDBACK-CLIENTES.md** (novo — compilado)
- [ ] **SPEC-PRODUTO-2027.md** (novo — IF vai construir)

### Na Pasta `docs/superpowers/`
- [x] `specs/2026-11-01-cenario-c-diagnostico-pago-design.md` ✅
- [x] `specs/2026-11-01-parecer-final-produto-digital-ec141.md` ✅
- [ ] **RESULTADO-FINAL-CENARIO-C.md** (novo — conclusão)

### Na Pasta `docs/produto/`
- [x] PLANO-VALIDACAO-IMPORTADOR.md ✅
- [x] ESTRUTURA-OFERTA-DIAGNOSTICO.md ✅
- [x] RESULTADO-GATE-G01.md ✅
- [x] CHECKLIST-LANCAMENTO-CALCULADORA.md ✅
- [x] ROTEIRO-DOSSIE-DIAGNOSTICO.md ✅
- [ ] **CLIENTES/** (nova pasta)
  - [ ] `cliente-1.md` (caso real #1)
  - [ ] `cliente-2.md` (caso real #2)
  - [ ] `cliente-3.md` (caso real #3)
- [ ] **contatos-semana2.md** (preenchido com 20 nomes)

---

## 💰 Financeiro (Comprovável)

- [ ] 3+ diagnósticos pagos (PIX recebido confirmado)
- [ ] Nota: Todas as transações registradas
- [ ] Preço final definido (R$ 490 ou X)
- [ ] Custo hora calibrado
- [ ] Margem por diagnóstico confirmada

---

## 📊 Métricas de Sucesso

| Métrica | Meta | Status |
|---------|------|--------|
| Calculadora online | ✅ | [ ] |
| Leads capturados | 30+ | [ ] |
| Diagnósticos pagos | 3+ | [ ] |
| Taxa de entrega | < 6h/cada | [ ] |
| NPS cliente | ≥ 7/10 | [ ] |
| Tempo médio call | 30 min | [ ] |
| Feedback positivo | 100% | [ ] |

---

## 🔐 Compliance & Segurança

### Legal
- [x] Rodapé do diagnóstico (sem parecer legal)
- [x] Vocabulário validado (não usar: "violação", "infração", etc)
- [ ] Tratamento de dados pessoais revisado por revisor jurídico (pendente)
- [ ] Revisão por revisor jurídico (Gate G0 requisito, ainda não realizada)

### Dados
- [x] Sem PII em logs públicos
- [x] Dados de cliente permanecem locais
- [x] Consentimento de feedback coletado

---

## 🗂️ Estrutura Final (Quando Mover)

```
_projetos_prontos/
└── horas-extras-diagnóstico-v1/
    │
    ├── README.md                          ← Visão geral do produto
    ├── COMECE-AQUI.md                     ← Quick start
    ├── LICENSE                            ← Sua licença
    ├── CHANGELOG.md                       ← Histórico de versões
    │
    ├── _venda/
    │   ├── DECK-APRESENTACAO.md
    │   ├── PROPOSTA-COMERCIAL.md
    │   ├── MANUAL-DIAGNOSTICO.md
    │   ├── FAQ-CLIENTE.md
    │   ├── CHECKLIST-PRE-VENDA.md
    │   ├── ROADMAP-CENARIO-C.md
    │   ├── TESTES-REAIS.md
    │   ├── FEEDBACK-CLIENTES.md
    │   └── STATUS-PROJETO.md
    │
    ├── _calculadora/
    │   └── calculadora-ec141/             ← Projeto Astro pronto
    │       ├── src/
    │       ├── public/
    │       ├── package.json
    │       └── vitest.config.ts
    │
    ├── _he-app/
    │   ├── Domain/
    │   │   ├── PlanilhaImportador.cs      ← Fuzzy detection
    │   │   ├── Choque.cs
    │   │   └── ...
    │   ├── tests/
    │   └── He.App.csproj
    │
    ├── docs/
    │   ├── superpowers/
    │   │   ├── specs/
    │   │   │   ├── 2026-11-01-cenario-c-diagnostico-pago-design.md
    │   │   │   └── 2026-11-01-parecer-final-produto-digital-ec141.md
    │   │   └── plans/
    │   │
    │   ├── produto/
    │   │   ├── RESULTADO-GATE-G01.md
    │   │   ├── ROTEIRO-DOSSIE-DIAGNOSTICO.md
    │   │   ├── clientes/
    │   │   │   ├── cliente-1.md
    │   │   │   ├── cliente-2.md
    │   │   │   └── cliente-3.md
    │   │   └── RESULTADO-FINAL-CENARIO-C.md
    │   │
    │   └── DEPLOYMENT.md                  ← Como publicar novamente
    │
    ├── .gitignore
    ├── .env.example
    └── ROADMAP-2027.md                    ← Próximas features (se construir produto)
```

---

## 🚀 Processo de Mudança (Quando Tudo Estiver ✅)

### Passo 1: Verificação Final
```bash
# Em horas_extras/
git status                    # Sem arquivos não-commitados
git log --oneline -10         # Histórico limpo
npm test                      # Testes passando
dotnet test                   # Tests passando
```

### Passo 2: Preparar Backup
```bash
# Backup seguro
cp -r horas_extras/ ~/backups/horas_extras-$(date +%Y%m%d)

# Cópia para _projetos_prontos
cp -r horas_extras/ _projetos_prontos/horas-extras-diagnóstico-v1
```

### Passo 3: Tagear Versão
```bash
cd horas_extras/
git tag v1.0-diagnóstico-validado
git push origin v1.0-diagnóstico-validado
```

### Passo 4: Atualizar Documentação
```
Adicionar a _projetos_prontos/:
- INSTALL.md (como instalar localmente)
- SUPPORT.md (contato/suporte)
- CHANGELOG.md (versão 1.0)
```

### Passo 5: Criar Release Notes
```markdown
# Release v1.0 — Diagnóstico de Hora Extra

## O Que É
Serviço de diagnóstico pago (R$ 490) do impacto da EC 141/2026 na folha.

## Status
✅ 3+ diagnósticos pagos validados
✅ Todos os gates (G0-G5) completados
✅ Pronto para venda

## Próximos Passos
- Começar a vender (use `_venda/COMECE-AQUI.md`)
- Ou construir produto empacotado em 2027 (se houver demanda)
```

---

## 📅 Timeline

| Data | Ação | Status |
|------|------|--------|
| **01/11** | Estrutura criada | ✅ |
| **08/11** | Gate G0 | [ ] |
| **15/11** | Gate G1 | [ ] |
| **22/11** | Gate G2 | [ ] |
| **29/11** | Gate G3 | [ ] |
| **06/12** | Gate G4 + Decisão | [ ] |
| **13/12** | Gate G5 + Final | [ ] |
| **15/12** | Mover para _projetos_prontos | [ ] |

---

## ⚠️ Gatilhos de Não-Mover

Se QUALQUER um desses acontecer, **NÃO MOVER**:

- [ ] < 3 diagnósticos pagos até 06/12
- [ ] NPS do cliente < 7/10
- [ ] Tempo médio de entrega > 6h
- [ ] Feedback negativo ou problemas não resolvidos
- [ ] Revisor jurídico não aprovou (Gate G0)
- [ ] Calculadora não foi publicada
- [ ] Mais de 1 fricção crítica não resolvida

**Se isto acontecer:** Ficar em `horas_extras/` e continuar iterando até estar pronto.

---

## ✨ Definição de "100% Pronto"

Um projeto está 100% pronto para `_projetos_prontos` quando:

1. ✅ **Tecnicamente funcional** — Tudo passa em testes
2. ✅ **Comercialmente viável** — Vendeu 3+ vezes
3. ✅ **Documentado completo** — Alguém consegue vender sem você
4. ✅ **Validado com clientes** — Feedback positivo
5. ✅ **Operacionalmente escalável** — Processo < 6h/diagnóstico
6. ⏳ **Revisão jurídica** — pendente (Gate G0)
7. ✅ **Pronto para iterar** — Sabe o que fazer em 2027

---

**Versão:** 1.0  
**Data:** 01/11/2026  
**Próxima Revisão:** 15/11/2026 (após Gate G1)

**Estado Atual:** Aguardando Gates G1-G5 ⏳
