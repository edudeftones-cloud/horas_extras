# 🚧 Bloqueadores para V1 — Análise Completa

**Data:** 01/11/2026  
**Projeto:** Dashboard + Skill (Produto escalável)  
**Status:** Identificando o que bloqueia a construção

---

## 🟢 **BLOQUEADORES LEGAIS & COMPLIANCE**

### 1️⃣ **EC 141/2026 — Vigência e Regras Exatas**

#### O que é:
Emenda Constitucional que muda jornada semanal (44h → 42h → 40h) e exige 2 DSRs (Dias de Solicitação de Reconhecimento = descanso remunerado).

#### Regras vigentes:
- **16/10/2026:** Publicação no DOU (já aconteceu)
- **16/12/2026:** Vigência da 42h semanal
- **Divisor muda:** 220h → 210h (16/12/2026)
- **~Dez/2027:** Divisor vai para 200h (40h semanal)
- **Art. 4º:** Quem já tem jornada ≤ 40h = ZERO impacto

#### Bloqueador para V1:
```
⚠️ CRÍTICO: Discriminação por jornada
├─ Clientes 40h → impacto ZERO (não veem valor)
├─ Clientes 42h → +4,76% impacto
├─ Clientes 44h → +4,76% impacto
└─ Dashboard DEVE ser claro sobre isso (Art. 4º)

Status: ✅ RESOLVIDO (já está em V0)
```

---

### 2️⃣ **DSR (Dias de Solicitação de Reconhecimento)**

#### O que é:
Novo conceito na EC 141 = "2 dias de descanso remunerado por semana" (não é mais 1 dia).

#### Regra:
- Antes EC 141: 1 DSR/semana (domingo ou outro dia)
- Depois EC 141: 2 DSR/semana obrigatórios
- **Violação:** Colaborador em 6+ dias na mesma semana SEM 2 DSRs

#### Bloqueador para V1:
```
⚠️ MÉDIO: Dashboard deve detectar "6+ dias acionados"
├─ Implementado em V0? SIM (Mapa de dias acionados)
├─ Problema: Não sabe se teve 2 DSRs ou não
│  (sistema de ponto não registra DSRs, só acionamentos)
├─ Solução: User input "Quantos DSRs teve?" ou
│  "Este colaborador tem banco de horas?"
└─ Disclaimer: "Esta é uma concentração a verificar
              com seu time / jurídico"

Status: ✅ RESOLVIDO (já está em V0 como "dados acionados")
```

---

### 3️⃣ **Acordos Coletivos & Variações por Setor**

#### O que é:
Sindicatos podem negociar regras DIFERENTES da EC 141 em acordos coletivos.

#### Exemplos:
- **Bancários:** Turno irregular 12x36 (não afeta EC 141)
- **Turnos ininterruptos 24h:** Regras especiais (art. 7º da transição)
- **Call center:** Pode ter banco de horas (variação)
- **Saúde (12x36):** Jornada diferente, cálculos diferentes

#### Bloqueador para V1:
```
⚠️ ALTO: Dashboard não consegue saber acordo coletivo
├─ Problema: Cada sindicato tem regra diferente
├─ Impacto: Cálculo pode estar ERRADO se houver acordo
├─ Solução: Pergunta ao user "Qual seu acordo coletivo?"
│  (ou deixa vazio = assume EC 141 padrão)
├─ Disclaimer: "Para regimes especiais, consulte jurídico"
└─ User input: Dropdown com opções de acordo comum

Status: 🟡 PARCIALMENTE RESOLVIDO (V0 menciona, V1 precisa input)
```

---

### 4️⃣ **LGPD — Armazenamento de Dados de RH**

#### O que é:
Lei Geral de Proteção de Dados. Dados de colaborador = "dados pessoais" que precisam de consentimento.

#### Regra:
- Cliente PRECISA de termo de consentimento de colaboradores
- Dados NÃO podem sair do computador do cliente
- Se hospedar em servidor: precisa contrato de processamento

#### Bloqueador para V1:
```
⚠️ CRÍTICO: V1 é local-first (file://), mas precisa termo
├─ Problema: Onde fica termo de consentimento?
├─ Solução opção A: User imprime + assina termo
├─ Solução opção B: Termo em PDF (assinado digitalmente)
├─ Solução opção C: Negligenciar (risco legal)
├─ Dashboard PRECISA avisar: "Você tem consentimento?"
└─ Disclaimer claro no manual

Status: 🟡 PARCIALMENTE RESOLVIDO (V0 menciona, V1 precisa termo)

TODO:
- [ ] Escrever termo de consentimento (LGPD)
- [ ] Adicionar checkbox "Tenho consentimento dos colaboradores"
- [ ] Link para download do termo em PDF
```

---

### 5️⃣ **Responsabilidade Civil & Disclaimer**

#### O que é:
Se o Dashboard disser "violação" e o cliente agir errado = responsabilidade sua.

#### Regra:
- NÃO pode dizer: "você está violando a lei"
- NÃO pode dizer: "isso é irregular"
- PODE dizer: "colaborador acionado 6+ dias (concentração a verificar)"
- PODE dizer: "impacto financeiro estimado"

#### Bloqueador para V1:
```
⚠️ CRÍTICO: Linguagem errada = responsabilidade legal
├─ Palavras PROIBIDAS: violação, infração, ilegal, irregular, conformidade
├─ Palavras PERMITIDAS: concentração, impacto, estimado, a verificar
├─ Disclaimer: "Documento gerencial, não parecer jurídico"
├─ Footer: "Para interpretação legal, consulte advogado"
└─ Rodapé em TODA página/PDF

Status: ✅ RESOLVIDO (V0 já tem vocabulário correto)

TODO:
- [ ] Adicionar disclaimer em TODAS as páginas de V1
- [ ] Revisar com revisor jurídico (validar linguagem)
```

---

## 🔴 **BLOQUEADORES TÉCNICOS**

### 1️⃣ **Exportação de Dados XLSX (Diferentes formatos)**

#### O que é:
Diferentes sistemas de ponto exportam em formatos DIFERENTES.

#### Formatos encontrados:
- **TOTVS RM:** Abas "Sheet", "BASE_GESTOR" (não "EXTRAS")
- **Secullum:** Colunas "CHAPA", "HORAS" (não "Minutos")
- **Pontomais:** Formato CSV exportado como XLSX
- **Manual Excel:** Qualquer coisa (usuário faz)

#### Bloqueador para V1:
```
⚠️ MÉDIO: Importador fuzzy V0 resolve 75% (6/8 arquivos)
├─ Problema: Ainda falha em 25% (2/8 arquivos)
├─ Causa: Sheets com nome "Sheet" + colunas não-padrão
├─ Solução: Motor de conversão PowerShell precisa
│  ser MAIS flexível (adicionar mais padrões)
└─ Tempo estimado: +5-10h desenvolvimento

Status: 🟡 PARCIALMENTE RESOLVIDO (importador fuzzy existe)

TODO:
- [ ] Testar com 20+ arquivos diferentes (amplitude)
- [ ] Adicionar detecção automática de colunas (não hardcoded)
- [ ] Criar UI para "mapeador de colunas" (user final)
```

---

### 2️⃣ **Cálculo de DSR (Dias de Solicitação)**

#### O que é:
Sistema de ponto registra "dias acionados", mas não registra "DSR concedido".

#### Bloqueador para V1:
```
⚠️ ALTO: Dashboard NÃO consegue calcular DSR automaticamente
├─ Problema: Arquivo de ponto não tem coluna "DSR"
├─ Impacto: Detector de "6+ dias" está incompleto
│  (não sabe se foi 6 dias = violação ou 6 dias + 2 DSR = ok)
├─ Solução: User input manual "Quantos DSRs desta semana?"
│  ou usar "Banco de horas" como proxy
└─ Tempo: +3h desenvolvimento (UI + lógica)

Status: 🔴 NÃO RESOLVIDO (depende de dado faltante)

TODO:
- [ ] Adicionar campo "Este colaborador tem banco de horas?"
- [ ] Input manual "Quantos DSR nesta semana?"
- [ ] Help text explicando o que é DSR
```

---

### 3️⃣ **Encargos Corrigidos por Setor**

#### O que é:
Encargos (FGTS, INSS, 13º, férias) variam por setor e tipo de contrato.

#### Bloqueador para V1:
```
⚠️ MÉDIO: V0 usa encargos padrão (30%), mas pode ser 15%-45%
├─ Problema: Cada setor tem alíquota diferente
├─ Impacto: Cálculo de R$ pode estar 30% errado
├─ Solução: User input "Qual sua alíquota de encargos?"
│  ou dropdown "Seu setor" (com padrões pré-calculados)
└─ Tempo: +4h desenvolvimento (dropdown + help)

Status: 🟡 PARCIALMENTE RESOLVIDO (usar padrão 30%)

TODO:
- [ ] Criar tabela de encargos por setor (pesquisa)
- [ ] Adicionar dropdown "Qual seu setor?"
- [ ] Input manual "Qual sua alíquota?" (override)
- [ ] Explicar de onde vem o número
```

---

### 4️⃣ **White-label & Multi-tenant**

#### O que é:
V1 precisa rodar em múltiplas empresas simultaneamente, cada uma com seus dados.

#### Bloqueador para V1:
```
⚠️ ALTO: Pasta padrão precisa suportar isolamento
├─ Problema: Se user tem 2 empresas, como isolar dados?
├─ Solução 1: 2 pastas separadas (simples, mas manual)
│  C:\Empresa_A\Kit_Inteligencia\
│  C:\Empresa_B\Kit_Inteligencia\
├─ Solução 2: Subpastas por empresa (complex)
│  C:\Kit_Inteligencia\Empresa_A\02_processados\
│  C:\Kit_Inteligencia\Empresa_B\02_processados\
└─ Tempo: +3h desenvolvimento (para Solução 2)

Status: 🟡 PODE USAR SOLUÇÃO 1 (simples, sem blockeio)

TODO:
- [ ] Decidir: simplicidade vs. praticidade (Solução 1 ou 2)
- [ ] Testar com 2 empresas (caso real)
```

---

### 5️⃣ **Compatibilidade com Diferentes Navegadores**

#### O que é:
V1 roda em `file://` (local). Alguns navegadores não permitem.

#### Bloqueador para V1:
```
⚠️ MÉDIO: Chrome permite, Safari bloqueia, Edge varia
├─ Problema: User abre em Safari = não funciona
├─ Solução 1: Instruções "Abra em Chrome"
├─ Solução 2: Empacotar como .exe (Electron)
├─ Solução 3: Servidor local mini (Python/Node)
└─ Tempo: 0h (Solução 1), +8h (Solução 2)

Status: 🟡 USAR SOLUÇÃO 1 (recomendação no manual)

TODO:
- [ ] Testar em Chrome, Safari, Edge
- [ ] Manual: "Recomendamos Chrome para melhor compatibilidade"
```

---

## 🟡 **BLOQUEADORES COMERCIAIS**

### 1️⃣ **Revisor Jurídico para Validar Linguagem**

#### O que é:
Antes de vender, need validação jurídica de cada disclaimer.

#### Bloqueador para V1:
```
⚠️ CRÍTICO: Sem aprovação jurídica, risco de responsabilidade
├─ Tempo: 3-5 dias para revisor ler e validar
├─ Custo: R$ 500-2k (consultoria legal)
├─ Entrega: Documentos com aprovação jurídica
└─ Prazo: Deve estar feito ANTES de publicar em Kiwify

Status: ⏳ PENDENTE (dependente de Gate G0.2 do Cenário C)

TODO:
- [ ] Contatar revisor jurídico
- [ ] Passar documentação do dashboard (screenshots)
- [ ] Passar disclaimers de V1
- [ ] Validar linguagem (está OK ou precisa ajuste?)
```

---

### 2️⃣ **Decisão: Vender em Kiwify/Hotmart vs. Direto**

#### O que é:
Onde vai vender o kit? Plataforma paga comissão.

#### Bloqueador para V1:
```
⚠️ MÉDIO: Cada plataforma tem requisitos diferentes
├─ Kiwify: Comissão 20%, suporta produção digital
├─ Hotmart: Comissão 20%, mais controle
├─ Direto no site: 0% comissão, 100% setup
├─ PayPal: 3.5% taxa
└─ Tempo setup: 2-4 horas

Status: 🟡 DEPENDE DA DECISÃO DE NEGÓCIO

TODO:
- [ ] Decidir plataforma de vendas
- [ ] Criar conta (se aplicável)
- [ ] Configurar produto
```

---

### 3️⃣ **Teste Real com 3-5 Clientes Beta**

#### O que é:
Antes de lançar publicamente, need testar com clientes reais.

#### Bloqueador para V1:
```
⚠️ ALTO: Sem feedback beta, pode ter bugs graves
├─ Tempo: 2-3 semanas (entre clientes beta testarem)
├─ Risco: Clientes encontram bugs que automação não pega
├─ Resultado: Lista de ajustes antes de lançamento público
└─ Impacto: Atrasa lançamento, mas melhora qualidade

Status: 🔴 NÃO FEITO YET

TODO:
- [ ] Identificar 3-5 clientes beta
- [ ] Entregar kit em forma beta
- [ ] Coletar feedback (15+ dias)
- [ ] Ajustar baseado em feedback
- [ ] Iterar
```

---

## 📊 **RESUMO — BLOQUEADORES POR SEVERIDADE**

### 🔴 **CRÍTICOS** (Bloqueiam completamente)
1. ✅ EC 141 vigência (RESOLVIDO em V0)
2. ✅ Responsabilidade civil & disclaimer (RESOLVIDO em V0)
3. ⏳ Revisor jurídico validar V1 (Gate G0.2 — aguardando)
4. 🔴 Teste com clientes beta (NÃO FEITO)

### 🟡 **MÉDIOS** (Reduzem qualidade, mas não bloqueiam)
1. ✅ DSR detecção (Parcialmente resolvido em V0)
2. 🟡 Importador XLSX flexibilidade (6/8 = 75%)
3. 🟡 Encargos por setor (Usar padrão 30%)
4. 🟡 Compatibilidade navegadores (Usar Chrome)

### 🟢 **BAIXOS** (Melhorias, não bloqueadores)
1. White-label multi-tenant (Usar Solução 1 = simples)
2. Decidir plataforma Kiwify vs direto (Qualquer uma funciona)

---

## 🚀 **AÇÃO NECESSÁRIA ANTES DE CONSTRUIR V1**

### Antes de Sprint 1 iniciar:

```
ESSENCIAL (bloqueia S1):
[ ] Revisor jurídico aprova linguagem de V0 (Gate G0.2)
[ ] V0 validado com 3+ diagnósticos pagos (Gate G4)

RECOMENDADO (melhora S1-S4):
[ ] Pesquisar formatos XLSX de 10+ sistemas diferentes
[ ] Criar tabela de encargos por setor
[ ] Contatar 3-5 clientes beta (prontos para testar)

PODE DEIXAR PRA DEPOIS:
[ ] Decisão Kiwify vs Hotmart (fazer em S4)
[ ] Empacotar como .exe (fazer em S5, se necessário)
```

---

**Conclusão:** V1 tem **2 bloqueadores críticos** (revisor + 3+ V0 vendas) e **4 bloqueadores médios** (técnicos, resolvíveis).

Nenhum bloqueador é impossível de resolver — apenas requerem tempo e decisão.

---

**Arquivo:** `2026-11-01-bloqueadores-v1.md`  
**Data de revisão:** 06/12/2026 (quando V0 estiver validado)
