# 🧪 Teste Como Cliente Leigo — Roteiro Completo

**Objetivo:** Você vivencia o produto EXATAMENTE como um cliente leigo receberia.

---

## 📦 Experiência de "Dia Zero" (Unboxing)

### Como Cliente Recebe (v1.0 — Serviço)

```
E-mail recebido:
├─ Assunto: "Seu Diagnóstico de Hora Extra — EC 141/2026"
├─ Anexo 1: Manual_Inicio_5_Minutos.html (abre no navegador)
├─ Anexo 2: diagnostico_[empresa]_[mes].pdf (relatório)
└─ Corpo: "Vamos fazer uma call em [data]. Aqui está o material."
```

### Seus Próximos 30 Minutos (Como Cliente)

1. **Recebe e-mail** (1 min)
   - Abre primeiro anexo: `Manual_Inicio_5_Minutos.html`
   - Lê em linguagem simples (NÃO técnica)

2. **Lê manual interativo** (5 min)
   - "Você contratou um diagnóstico de hora extra"
   - "Dentro tem 4 blocos:"
     - Custo real em R$
     - Concentração (qual setor custa mais)
     - Impacto do divisor (44h → 42h = +quanto?)
     - Mapa de dias acionados
   - "Call é amanhã às 14h"

3. **Abre PDF do diagnóstico** (10 min)
   - Lê os números reais da empresa
   - Vê gráfico de concentração (Pareto)
   - Entende o impacto em R$
   - Anota dúvidas

4. **Chega a call** (30 min)
   - Você apresenta os 4 blocos
   - Responde dúvidas
   - Explica próximos passos

---

## 🎯 Cenário 1: Teste Completo (Como Você é o Cliente)

### Passo 1: Simular Recebimento

```bash
# Criar estrutura como se recebesse
mkdir ~/Cliente_Teste_Leigo
cd ~/Cliente_Teste_Leigo

# Criar "pasta de entrega" profissional
mkdir "Diagnostico_Sua_Empresa_Outubro2026"
cd "Diagnostico_Sua_Empresa_Outubro2026"
```

### Passo 2: Preparar Manual (5 min)

Criar arquivo `Manual_Comece_Aqui.html`:

```html
<!DOCTYPE html>
<html lang="pt-BR">
<head>
    <meta charset="UTF-8">
    <meta name="viewport" content="width=device-width">
    <title>Seu Diagnóstico de Hora Extra</title>
    <style>
        body {
            font-family: -apple-system, BlinkMacSystemFont, "Segoe UI", Arial, sans-serif;
            max-width: 800px;
            margin: 40px auto;
            padding: 20px;
            line-height: 1.6;
            color: #333;
        }
        h1 { color: #1a5490; border-bottom: 3px solid #1a5490; padding-bottom: 10px; }
        .bloco { background: #f5f5f5; padding: 20px; margin: 20px 0; border-left: 4px solid #1a5490; }
        .bloco h3 { margin-top: 0; color: #1a5490; }
        .numero { font-size: 32px; font-weight: bold; color: #d32f2f; }
        .call { background: #e3f2fd; padding: 15px; border-radius: 8px; margin: 20px 0; }
        button { 
            background: #1a5490; 
            color: white; 
            border: none; 
            padding: 12px 24px; 
            border-radius: 4px; 
            font-size: 16px; 
            cursor: pointer;
        }
    </style>
</head>
<body>
    <h1>📊 Seu Diagnóstico de Hora Extra</h1>
    
    <p>Olá! Você contratou um diagnóstico do impacto da EC 141/2026 na sua folha.</p>
    
    <p><strong>Dentro desta pasta tem:</strong></p>
    <ul>
        <li><strong>Este arquivo</strong> (Manual_Comece_Aqui.html) — guia rápido</li>
        <li><strong>diagnostico.pdf</strong> — seu diagnóstico completo com números</li>
    </ul>
    
    <h2>4 Blocos do Seu Diagnóstico</h2>
    
    <div class="bloco">
        <h3>1️⃣ Custo Real de Hora Extra em R$</h3>
        <p>Total do mês com encargos e DSR</p>
        <p class="numero">R$ 8.500/mês</p>
        <p>Projeção anual: R$ 102 mil</p>
    </div>
    
    <div class="bloco">
        <h3>2️⃣ Concentração (Pareto 80/20)</h3>
        <p>Qual setor ou gestor gasta mais?</p>
        <p><strong>Setor de Operação:</strong> 65% do custo</p>
        <p><strong>Top 3 colaboradores:</strong> 25% do custo</p>
    </div>
    
    <div class="bloco">
        <h3>3️⃣ Impacto do Divisor (44h → 42h → 40h)</h3>
        <p>A EC 141 muda a jornada. Hora extra fica mais cara.</p>
        <p><strong>A partir de 16/12/2026:</strong></p>
        <p>Sua folha sobe <span class="numero">+4,76%</span> em hora extra</p>
        <p>Em valores: <strong>+R$ 400/mês</strong></p>
    </div>
    
    <div class="bloco">
        <h3>4️⃣ Mapa de Dias Acionados</h3>
        <p>Quantos colaboradores trabalham 6+ dias na semana?</p>
        <p class="numero">12 colaboradores</p>
        <p>Concentração a verificar com seu time.</p>
    </div>
    
    <div class="call">
        <h3>📞 Sua Call com o Especialista</h3>
        <p><strong>Data:</strong> [amanhã às 14h]</p>
        <p><strong>Link:</strong> [seu Zoom/Teams]</p>
        <p>Leve este PDF aberto na call para perguntar sobre os números.</p>
    </div>
    
    <h2>Próximos Passos</h2>
    <ol>
        <li>Leia este manual (5 min)</li>
        <li>Abra o PDF do diagnóstico (10 min)</li>
        <li>Anote suas dúvidas</li>
        <li>Participe da call amanhã</li>
    </ol>
    
    <p style="background: #fff3e0; padding: 15px; border-radius: 4px; margin-top: 30px;">
        <strong>⚠️ Disclaimer:</strong> Este é um documento de natureza gerencial e financeira. 
        Não é parecer jurídico. Para temas legais, consulte seu advogado.
    </p>
</body>
</html>
```

### Passo 3: Preparar PDF (Fake)

Criar `diagnostico_empresa_outubro2026.pdf` com:
- Seu nome como "Cliente Teste"
- Números ficticios (ou reais da empresa)
- 4 páginas (uma por bloco)
- Gráfico de Pareto
- Rodapé com disclaimer

### Passo 4: Testar Como Cliente Leigo

```bash
# Você RECEBERIA uma pasta assim:
📁 Diagnóstico_SuaEmpresa_Outubro2026
  ├─ Manual_Comece_Aqui.html    ← ABRE PRIMEIRO
  ├─ diagnostico_empresa_outubro2026.pdf
  ├─ LEIA-ME.txt (instruções simples)
  └─ Contato.txt (seu e-mail + celular)
```

**Teste agora:**
1. Abra `Manual_Comece_Aqui.html` no navegador
2. Leia como se fosse cliente leigo
3. Anote: Entendi? Faltou algo? É claro?
4. Abre PDF
5. Simula call (você mesmo lê os números)

---

## 🎯 Cenário 2: Teste da Calculadora (Lead Magnet)

### Como Cliente Leigo Encontra

**LinkedIn Post:**
```
"EC 141 muda em 16/12. A jornada cai para 42h.
Quanto sua folha vai subir? 📊

Teste a calculadora (gratuita):
[link calculadora-ec141.vercel.app]"
```

### Cliente Clica e Vê

1. **Página branca, clean**
   - Grande: "Impacto da EC 141 na Sua Folha"
   - Subheading: "16/12/2026 — A jornada reduz. Quanto custa?"

2. **3 inputs simples:**
   ```
   Quantos colaboradores tem? [___]
   Hora extra mensal em R$? [___]
   Qual sua jornada atual?
   ○ 44h ○ 42h ○ 40h
   ```

3. **Clica calcular**
   ```
   RESULTADO
   ═════════════════════════════════
   
   Sua folha vai subir:
   
   A partir de 16/12: +4,76% = +R$ 400/mês
   
   Em 12 meses: +R$ 4.800
   
   Depois em 2027: +10% cumulativo = +R$ 850/mês
   ```

4. **Captura de lead:**
   ```
   Quer análise completa?
   Nome: [___]
   Email: [___]
   Empresa: [___]
   [Enviar]
   ```

### Teste Como Cliente:
1. Entre em `calculadora-ec141.vercel.app` (quando publicada)
2. Preencha números aleatórios
3. Veja resultado
4. Pergunte: "Entendi? Convidaria para diagnóstico?"

---

## 📋 Checklist de Teste — Experiência Leiga

### Manual (`Manual_Comece_Aqui.html`)
- [ ] Abre sem erro no navegador
- [ ] Texto é simples (sem jargão técnico)
- [ ] Gráficos são visuais (não tabelas)
- [ ] Números destacados em grande
- [ ] Rodapé com disclaimer claro
- [ ] Call-to-action para agendar call é óbvio

### PDF (`diagnostico.pdf`)
- [ ] Abre no Adobe Reader/Chrome
- [ ] Primeira página: resumo visual
- [ ] 4 blocos claramente separados
- [ ] Gráficos profissionais (Pareto, linha do tempo)
- [ ] Números em destaque
- [ ] Rodapé em todas as páginas
- [ ] Sem jargão técnico

### Calculadora (`calculadora-ec141.vercel.app`)
- [ ] Abre em 2 segundos
- [ ] Inputs são obvios (3 perguntas simples)
- [ ] Resultado é visual (grande, colorido)
- [ ] Captura de lead é opcional (não obrigatória)
- [ ] Funciona no celular (mobile-first)

### Experiência Completa
- [ ] De receber email até call = < 10 minutos setup
- [ ] Entenderia sem ajuda?
- [ ] Faltou algo importante?
- [ ] Sentimento: "Pareceu profissional"?

---

## 🚀 Como Entregar (Opções)

### Opção 1: Email + Anexos (Melhor para Serviço V0)
```
De: eduardo@[seu-dominio]
Para: cliente@empresa.com
Assunto: "Seu Diagnóstico de Hora Extra — EC 141/2026"

Corpo:
"Olá [Nome],

Segue seu diagnóstico conforme contratado.

Dentro tem:
1. Manual_Comece_Aqui.html — leia primeiro (5 min)
2. diagnostico.pdf — seu diagnóstico detalhado

Nossa call: [data/hora/link Zoom]

Qualquer dúvida, me liga: [celular]

Abraços,
Eduardo"

Anexos:
- Manual_Comece_Aqui.html (5 KB)
- diagnostico_empresa_outubro.pdf (2 MB)
```

### Opção 2: Pasta Compactada (Melhor para Produto V1 futuro)
```
diagnostico-sua-empresa.zip (5 MB)
├─ LEIA-ME.txt (instruções em português simples)
├─ Manual_Comece_Aqui.html
├─ diagnostico.pdf
├─ Contato.txt
└─ Rodape_Obrigatorio.txt
```

### Opção 3: Link de Download (Profissional)
```
E-mail:
"Seu diagnóstico está pronto:
[botão: Baixar seu diagnóstico]"

Link privado (token):
https://seu-dominio.com/downloads/[token-unico]/
```

---

## 🎯 Teste Agora (Roteiro de 30 minutos)

### Passo 1: Setup (5 min)
```bash
cd ~/
mkdir Cliente_Teste
cd Cliente_Teste

# Crie os 2 arquivos:
# 1. Manual_Comece_Aqui.html (copie acima)
# 2. diagnostico_fake.pdf (ou use um PDF real da empresa)
```

### Passo 2: Simule Recebimento (2 min)
```bash
# Abra como se recebesse
# Imagine: você é RH de uma empresa, recebeu isso por email
```

### Passo 3: Teste Como Leigo (15 min)
1. Abra Manual_Comece_Aqui.html no navegador
   - [ ] Entendi? (SIM/NÃO)
   - [ ] Ficou claro os 4 blocos?
   - [ ] Quer fazer a call?

2. Abra PDF
   - [ ] Profissional?
   - [ ] Entendi os números?
   - [ ] Ficaria preocupado/interessado?

3. Teste calculadora (quando publicada)
   - [ ] Fácil de usar?
   - [ ] Resultado é claro?
   - [ ] Deixaria email?

### Passo 4: Feedback (8 min)
Anote:
- Pontos positivos
- Faltou algo?
- Mudaria algo?
- NPS pessoal: 1-10?

---

## 💡 Dicas Para Melhor Experiência

### ✅ Faça
- Texto simples (evite jargão)
- Números grandes e destacados
- Gráficos visuais (Pareto em cores)
- Rodapé com disclaimer
- Email com assunto claro
- Call agendada (não vago)

### ❌ Não Faça
- Tabelas complexas
- Jargão técnico ("violação", "infração")
- Números em parágrafo solto
- Disclaimer enterrado
- Email genérico "Segue anexo"
- Deixar cliente esperando

---

## 📊 Resultado do Teste

Quando terminar, você terá:

✅ Validado se experiência é profissional  
✅ Identificado frases que confundem  
✅ Confirmado se números são claros  
✅ Testado se PDF abre corretamente  
✅ Medido tempo de "unboxing" (< 10 min ideal)  
✅ NPS pessoal do produto  

**Se tudo passar:** Pronto para enviar a clientes reais (S2)

---

**Versão:** 1.0  
**Tempo de teste:** 30 minutos  
**Próximo:** Fazer com 3-5 clientes reais
