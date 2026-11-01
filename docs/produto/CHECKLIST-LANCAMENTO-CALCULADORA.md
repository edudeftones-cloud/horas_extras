# Checklist de Lançamento — Calculadora + Diagnóstico (Semana 2)

**Objetivo:** Publicar a calculadora e começar a captar diagnósticos até 15/11/2026.

**Responsável:** Você (Eduardo)

**Prazo:** 08/11 — Gate G0 antes de qualquer divulgação

---

## ✅ ANTES DE PUBLICAR (Gate G0)

### Bloqueador 0: Propriedade do He.App
- [x] **CONFIRMADO:** He.App é projeto próprio (não herança de emprego)
  - Documento: contato pessoal / e-mail com confirmação
  - Status: ✅ RESOLVIDO (você confirmou nesta sessão)

### Bloqueador 1: Datas no DOU
- [ ] Verificar EC 141/2026 no site do Planalto
  - URL: https://www.planalto.gov.br/ccivil_03/constituicao/emendas/emc/emc141.htm
  - Anotar: publicação exata no DOU (15 ou 16/12?)
  - Usar essa data na calculadora (credibilidade)

### Gate G0.1: Validação do importador (Opção B)
- [ ] **Passo 1:** Listar 5 formatos reais de planilha de ponto que você conhece
  - Sistema da sua empresa: _____________
  - Cliente passado #1: _____________
  - Cliente passado #2: _____________
  - Planilha manual: _____________
  - Outro: _____________

- [ ] **Passo 2:** Testar cada um no He.App (4h total)
  - Arquivo 1: passou? [ ] erro: _______ tempo: ___h
  - Arquivo 2: passou? [ ] erro: _______ tempo: ___h
  - Arquivo 3: passou? [ ] erro: _______ tempo: ___h
  - Arquivo 4: passou? [ ] erro: _______ tempo: ___h
  - Arquivo 5: passou? [ ] erro: _______ tempo: ___h

- [ ] **Passo 3:** Decidir ação (ver PLANO-VALIDACAO-IMPORTADOR.md)
  - [ ] Opção A: Todos passaram → vender R$ 490
  - [ ] Opção B: 1–2 falharam → ajustar importador (4h) → depois vender
  - [ ] Opção C: Muitos falharam → CSV-first (6h) → depois vender
  - [ ] Opção D: Impossível → aumentar preço para R$ 790

- [ ] **Passo 4:** Recalibrar preço
  - Tempo médio real de importação: ___h
  - Tempo em calls: ___h
  - **Preço final:** R$ ___ (mínimo R$ 490, máximo R$ 790)

---

## ✅ PREPARAÇÃO TÉCNICA (Semana 1, você faz)

### Calculadora (já feita)
- [x] Projeto scaffoldado (`_PROJETOS/calculadora-ec141`)
- [x] Núcleo de cálculo (EC 141, art. 4º, 2 fases)
- [x] API de cálculo com Zod
- [x] UI (formulário + resultado)
- [x] Captura de lead por email (Resend)
- [x] Página pública + privacidade
- [x] Testes E2E Playwright
- [x] README + documentação

**Status:** 6 commits, pronto para deploy.

### Variáveis de ambiente (você faz)
- [ ] Conta Resend criada (resend.com)
  - API key: (preencher em .env local e Vercel)
- [ ] Email para captura de leads definido
  - De: _______________ (qual email vai aparecer no "From"?)
  - Para: _______________ (qual email vai receber os leads?)

### Deploy na Vercel (você faz)
- [ ] Clonar ou fazer push do repositório calculadora-ec141 para GitHub
- [ ] Conectar a Vercel
- [ ] Definir variáveis de env:
  - [ ] `SITE_URL` = https://seu-domínio.com (ou domínio da Vercel temporário)
  - [ ] `RESEND_API_KEY` = (sua chave Resend)
  - [ ] `LEAD_EMAIL_PARA` = seu@email.com
  - [ ] `LEAD_EMAIL_DE` = noreply@seu-dominio.com (ou Resend domain)
- [ ] Deploy produção
- [ ] Testar: abrir site, calcular 44h → botão de captura aparece

---

## ✅ PREPARAÇÃO DE VENDAS (Semana 1-2, você faz)

### 20 Contatos nominais
- [ ] Preencher `docs/produto/contatos-semana2.md`
  - [ ] 6 RH/DP de operação 6 dias
  - [ ] 4 Contadores de PME
  - [ ] 6 Donos/Gestores com turnos
  - [ ] 4 BPO/Staffing
  - **Total: 20** com gancho preenchido em cada linha

### Revisar linguagem da calculadora
- [ ] Revisar com advogado trabalhista (30min–1h)
  - Pontos críticos: rodapé, nenhuma menção a "violação" ou "conformidade"
  - Documento: ESTRUTURA-OFERTA-DIAGNOSTICO.md seção "Linguagem da page"

### Preparar fluxo de venda
- [ ] Template de mensagem do lead (LinkedIn/WhatsApp)
  ```
  Oi [Nome], tudo bem? Percebi que você trabalha com RH/operação em [Empresa].
  
  Criei uma calculadora que mostra quanto a hora extra vai encarecer com a 
  nova jornada de 5x2 (vigência 16/12).
  
  [Link da calculadora]
  
  Se quiser analisar com dados da sua folha, faço um diagnóstico rápido.
  Bora conversar?
  ```

### Posts LinkedIn (3–5 posts para S2)
- [ ] Post 1: Apresentação da calculadora + link
- [ ] Post 2: Exemplo: "44h → 42h = +4,76% na hora extra"
- [ ] Post 3: "A data é 16/12/2026, não 15/12" (credibilidade + risco)
- [ ] Post 4: "Quem já está em 40h? Choque é zero" (art. 4º)
- [ ] Post 5: CTA "Quer diagnóstico dos seus números reais?"

---

## ✅ EXECUÇÃO SEMANA 2 (até 15/11)

### Divulgação
- [ ] Publicar calculadora (Vercel)
- [ ] Publicar posts LinkedIn (3–5 posts)
- [ ] Postar em fóruns DP/contabilidade (contabeis.com.br, grupos no LinkedIn)
- [ ] Mandar mensagem direto aos 20 contatos (LinkedIn DM ou WhatsApp)

### Captura
- [ ] Verificar emails de leads recebidos diariamente
- [ ] Responder cada lead em <24h
- [ ] Entender necessidade (qual sistema de ponto? quantos colaboradores? qual jornada?)
- [ ] Marcar conversa (call ou mais uma conversa written)

### Gate G1 (15/11)
- [ ] **Meta:** 30 cadastros qualificados **OU** 2 diagnósticos vendidos
- [ ] Contar:
  - [ ] Leads que responderam: ___
  - [ ] Leads qualificados (>5 func, 6 dias/semana): ___
  - [ ] Diagnósticos pagos: ___
- [ ] **Se NÃO atingir:** avaliar se o canal (LinkedIn pessoal) funciona ou trocar de estratégia

---

## 🎯 RESUMO DE DOCUMENTOS CRIADOS

Você tem 4 arquivos em `docs/produto/` prontos para usar:

1. **roteiro-dossie-diagnostico.md** — conteúdo dos 4 blocos do diagnóstico (existia)
2. **contatos-semana2.md** — template de 20 contatos (você preenche com nomes)
3. **PLANO-VALIDACAO-IMPORTADOR.md** — (NOVO) Gate G0.1 antes de vender
4. **ESTRUTURA-OFERTA-DIAGNOSTICO.md** — (NOVO) Contrato, escopo, checklist de venda
5. **CHECKLIST-LANCAMENTO-CALCULADORA.md** — (NOVO) Este arquivo

---

## 📊 STATUS FINAL

| Fase | Status | Bloqueador |
|------|--------|-----------|
| **Ideação** ✅ | Parecer de 8 avaliadores | Nenhum |
| **Design** ✅ | Cenário C aprovado | Nenhum |
| **Implementação** ✅ | Calculadora pronta (6 commits) | Nenhum |
| **Validação** 🔄 | He.App ainda a testar | Gate G0.1 (você faz) |
| **Venda** 🔄 | Estrutura + checklist prontos | Contatos + revisor jurídico |
| **Execução** 🔄 | Semana 2 começa aqui | Divulgação + resposta leads |

---

## 🎯 Próximo passo imediato

**Essa semana:**
1. Validar He.App com 5 planilhas (Gate G0.1)
2. Preencher 20 contatos nominais
3. Revisar calculadora com advogado
4. Configurar Resend + Vercel
5. Publicar calculadora

**Semana 2 (até 15/11):**
- Posts LinkedIn
- Mensagens aos 20 contatos
- Responder leads
- **Meta:** 30 cadastros OU 2 vendas

Quer começar por qual?

