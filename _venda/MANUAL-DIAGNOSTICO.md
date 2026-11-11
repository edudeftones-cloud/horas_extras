# Manual de Execução — Diagnóstico de Hora Extra

**Para:** Eduardo (ou revisor)  
**Responsável:** Executar diagnóstico pago  
**Tempo estimado:** 4-5 horas por cliente  
**Checklist:** Antes, durante e depois  

---

## PRÉ-VENDA (Antes de Receber Pagamento)

### 1. Cliente Preenche Contato
- [ ] Nome e empresa
- [ ] Segmento (varejo, saúde, logística, etc)
- [ ] Tamanho (colaboradores)
- [ ] E-mail e telefone
- [ ] Agende call de 15min para confirmar escopo

### 2. Validação de Elegibilidade
Na call de 15min, pergunte:

- [ ] "Qual sua jornada contratual?" (40h, 42h ou 44h?)
- [ ] "Você trabalha 5 ou 6 dias na semana?"
- [ ] "Usa qual sistema de ponto?" (RM, Totvs, Exitus, manual?)
- [ ] "Consegue exportar o arquivo de ponto?"

**Se responder:**
- ✅ Jornada > 40h + operação 6 dias → **ACEITAR**
- ❌ Jornada = 40h + operação 5 dias → **RECUSAR** (impacto zero, art. 4º)
- ❌ Sem sistema de ponto → **RECUSAR** (dados não confiáveis)

### 3. Envio de Proposta
- [ ] Envie PROPOSTA-COMERCIAL.md customizado (nome da empresa)
- [ ] Cliente assina digitalmente (PDF ou e-mail)
- [ ] Cliente faz PIX (R$ 490)
- [ ] Confirme recebimento do PIX no banco

---

## EXECUÇÃO (Durante Análise)

### 4. Receber Arquivo

Cliente envia arquivo de ponto. Validar:
- [ ] Formato: XLSX, CSV, PDF (não aceitar .doc, .xls antigo)
- [ ] Tamanho: < 10 MB
- [ ] Legibilidade: tente abrir em Excel ou Calc
- [ ] Estrutura: tem colunas com data, hora, chapa?

**Se inválido:**
- Peça novo arquivo → GOTO 4
- Se cliente não consegue → reembolsar PIX + encerrar

### 5. Análise de Dados

Importar em He.App (seu sistema):

```bash
# Abrir He.App em http://localhost:8080
# Acessar menu "Importar competência"
# Selecionar arquivo do cliente
# Validar:
  # - Nenhum erro crítico
  # - Mínimo 5 colaboradores
  # - Período: mês completo
  # - Dados legíveis
```

Documentar:
- [ ] Quantidade de colaboradores
- [ ] Período analisado (ex: set/2026)
- [ ] Jornada contratual confirmada
- [ ] Total de horas extras (minutos convertidos)

### 6. Cálculo do Impacto

Usar planilha do núcleo (arquivo: `calculo-impacto.xlsx`):

**Entradas:**
- Jornada atual: 44h (divisor 220), 42h (divisor 210) ou 40h (divisor 200)
- Total de minutos de HE: [do import]
- Salário-base colaborador: [cliente fornece ou estima]
- Encargos: 30% (padrão)

**Saída:** Impacto % e R$ absoluto para cada mudança

Documentar:
- [ ] HE em 44h (hoje): R$ X
- [ ] HE em 42h (16/12): R$ Y (+4,76%)
- [ ] HE em 40h (2027): R$ Z (+10% cumulativo)

### 7. Análise de Concentração

Extrair de He.App:

1. **Por Setor:** Qual setor tem mais HE?
2. **Por Colaborador:** Top 5 colaboradores que mais fazem HE
3. **Por Dia da Semana:** Qual dia tem pico?
4. **Dias Acionados:** Colaboradores com 6+ dias na mesma semana

Documentar:
- [ ] Top 3 setores (% do total)
- [ ] Top 5 colaboradores (nomes → anonymizar como "Colab A, B, C...")
- [ ] Picos de HE (domingos, segundas?)
- [ ] [Contagem] colaboradores em 6+ dias

---

## RELATÓRIO (Documento para Cliente)

### 8. Montar PDF em 4 Blocos

**Usar template:** `docs/produto/roteiro-dossie-diagnostico.md`

#### Bloco 1: Custo Real
```
Período: SETEMBRO/2026
Total de HE (com encargos + DSR): R$ 8.500
Projeção anualizada: R$ 102 mil/ano
Média por colaborador: R$ 170/mês

Metodologia: Horas > 44h/semana × alíquota
Encargos inclusos: FGTS 8% + INSS 11% + outros
```

#### Bloco 2: Concentração
```
80% do custo vem de:
- Setor A: 45% (loja, varejo)
- Setor B: 25% (operação)
- Setor C: 10% (suporte)

Top 3 colaboradores:
- Colab A: 3h/dia média
- Colab B: 2,5h/dia média
- Colab C: 2h/dia média

Padrão: Domingos e feriados têm pico (+60% vs. semana)
```

#### Bloco 3: Impacto do Divisor
```
Sua jornada: 44h (divisor 220)

Cenário 1 (16/12/2026): 42h (divisor 210)
- Impacto: +4,76%
- R$ adicional: +R$ 400/mês (+R$ 4.800/ano)

Cenário 2 (2027): 40h (divisor 200)
- Impacto cumulativo: +10% vs 44h
- R$ adicional: +R$ 850/mês (+R$ 10.200/ano)

Simulação operacional:
- Se manter 6 dias/semana: impacto automático ↑
- Se reduzir para 5 dias: recalcular com a nova escala (percentual de redução ainda não medido)
```

#### Bloco 4: Próximos Passos
```
✅ Passe os dados ao seu gestor/CFO
✅ Simule alternativas de jornada
✅ Considere ajustar operação antes de 16/12

Recomendações:
- [ ] Revisar escala atual
- [ ] Avaliar possibilidade de 5x2
- [ ] Comunicar ao time com antecedência
```

**Rodapé Obrigatório:**
```
Este documento é de natureza gerencial e financeira. 
NÃO é parecer jurídico nem contábil.

Regimes especiais (12x36, turnos ininterruptos de revezamento, 
acordos coletivos, exclusões do art. 8º da EC 141) exigem 
análise profissional específica.

Data: 01/11/2026 | Criado por: Eduardo | LGPD: Sem transferência de dados
```

### 9. Gerar PDF
- [ ] Exportar relatório como PDF (usar Word ou Markdown → PDF)
- [ ] Revisar: sem erros, números corretos, branding ok
- [ ] Salvara como: `DIAGNOSTICO-[CLIENTE]-[MES].pdf`

---

## PÓS-ENTREGA (Depois de Enviar)

### 10. Agendar Call

- [ ] Agende call de 30min com cliente
- [ ] Local: Zoom, Teams ou Google Meet
- [ ] Convide: Responsável RH, Gestor, CFO (se disponível)

**Pauta da call:**
1. Apresentar números (5min)
2. Responder dúvidas (15min)
3. Próximos passos (10min)

Dicas:
- Não é negociação de preço (já foi pago)
- Foque em "quanto custa", não em "como fazer"
- Deixe contato para consultoria operacional futura

### 11. Documentar Feedback

Depois da call, registrar:
- [ ] Perguntas que o cliente fez
- [ ] Dúvidas sobre números
- [ ] Campos que faltaram no relatório
- [ ] Possíveis melhorias para próximos diagnósticos

**Arquivo:** `docs/feedback-clientes.md`

### 12. Fechar Caso

- [ ] Marque como "Entregue" no CRM (spreadsheet)
- [ ] Arquivo PDF guardado em backup
- [ ] Feedback documentado
- [ ] Agende "NPS survey" (1 semana depois)

---

## ⏰ Timeline Padrão

| Fase | Tempo | Responsável |
|------|-------|-------------|
| Receber arquivo | 0h | Cliente |
| Validação | 0.5h | Eduardo |
| Análise de dados | 2h | Eduardo |
| Cálculo de impacto | 1h | Eduardo |
| Montar PDF | 1h | Eduardo |
| Call com cliente | 0.5h | Eduardo |
| Documentar feedback | 0.5h | Eduardo |
| **TOTAL** | **~5.5h** | |

**Taxa horária:** R$ 200/h = R$ 1.100 trabalho  
**Preço cliente:** R$ 490  
**Margem:** R$ 490 - R$ 200 (marketing/overhead) = R$ 290 lucro

---

## 🚨 Problemas Comuns

### "Cliente mandou arquivo errado"
→ Peça novamente, seja específico: "Preciso do relatório de PONTO, não de FOLHA"

### "He.App não consegue importar"
→ Tente converter XLSX → CSV no Excel, reimporte  
→ Se falhar, use modo manual: conta horas na mão (5h adicional)

### "Números não batem com folha"
→ Diga ao cliente: diagnóstico é baseado em PONTO, não folha  
→ Diferenças normais: abonos, DSR, faltas

### "Cliente quer consultoria operacional"
→ Fora escopo  
→ Ofereça "Consultoria operacional: R$ 300/h" em follow-up

---

## ✅ Checklist Final (Antes de Fechar)

- [ ] PIX recebido
- [ ] Arquivo válido
- [ ] Importação sem erros críticos
- [ ] Análise completa (4 blocos)
- [ ] PDF revisado
- [ ] Call agendada
- [ ] Call realizada
- [ ] Feedback documentado

**Se todos os checkboxes ✅** → Caso fechado, sucesso!

---

**Versão:** 1.0  
**Atualizado:** 01/11/2026  
**Próxima revisão:** Após 3 diagnósticos pagos
