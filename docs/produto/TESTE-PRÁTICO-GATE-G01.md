# Teste Prático — Gate G0.1 (Validação He.App)

**Objetivo:** Rodar He.App no Docker e testar os 6 arquivos XLSX reais de `referencias/`.

**Tempo:** ~2h (30min setup + 1,5h testes + análise)

**Você vai fazer:** Importar cada arquivo, anotar se passa/falha/quanto tempo.

---

## 📋 Planilhas a testar

Estão em `referencias/`:

| # | Arquivo | Tipo | Data |
|---|---------|------|------|
| 1 | `EXTRAS_COM_GESTORES.xlsx` | Importação competência (original) | ✅ |
| 2 | `REL HORAS EXTRAS - GESTOR 03-2026.xlsx` | Folha mensal | ✅ |
| 3 | `REL HORAS EXTRAS - GESTOR 04-2026.xlsx` | Folha mensal | ✅ |
| 4 | `REL HORAS EXTRAS - GESTOR 05-2026.xlsx` | Folha mensal | ✅ |
| 5 | `REL HORAS EXTRAS - GESTOR 06-2026.xlsx` | Folha mensal | ✅ |
| 6 | `RELATÓRIO DIVERGÊNCIAS DE JORNADAS...xlsx` | Formato alternativo | ✅ |

---

## 🚀 Passo 1: Rodar He.App no Docker

```bash
cd "C:\Users\010754-eduardo\Documents\Eduardo\Inteligencia Artificial\_PROJETOS\horas_extras"
docker-compose -f deploy/docker-compose.dev.yml up
```

Espere até ver:
```
Now listening on: http://localhost:5000
```

Abra no navegador: **http://localhost:5000**

---

## 🧪 Passo 2: Testar cada arquivo

Para cada arquivo:

1. **Acesse a página de importação** (He.App UI)
2. **Escolha o tipo correto** (Competência ou Folha)
3. **Upload do arquivo**
4. **Anotar resultado** (abaixo)

### Teste 1: `EXTRAS_COM_GESTORES.xlsx`

- [ ] Upload: ✅ Sucesso / ❌ Erro
- [ ] Erro específico (se houver): ___________________
- [ ] Tempo: ___min
- [ ] Precisa de ajuste manual? [ ] Não [ ] Sim, qual: ___________
- [ ] Observações: ___________________

### Teste 2: `REL HORAS EXTRAS - GESTOR 03-2026.xlsx`

- [ ] Upload: ✅ Sucesso / ❌ Erro
- [ ] Erro específico (se houver): ___________________
- [ ] Tempo: ___min
- [ ] Precisa de ajuste manual? [ ] Não [ ] Sim, qual: ___________
- [ ] Observações: ___________________

### Teste 3–5: Meses 04, 05, 06

Repita o padrão acima.

### Teste 6: `RELATÓRIO DIVERGÊNCIAS DE JORNADAS...xlsx`

- [ ] Upload: ✅ Sucesso / ❌ Erro
- [ ] Erro específico (se houver): ___________________
- [ ] Tempo: ___min
- [ ] Este é um formato DIFERENTE? [ ] Sim [ ] Não
- [ ] Observações: ___________________

---

## 📊 Passo 3: Analisar Resultados

Depois de testar todos os 6:

### Contagem
- [ ] **Passaram:** ___ / 6
- [ ] **Falharam:** ___ / 6
- [ ] **Tempo médio:** ___min

### Se algum falhou, classificar:

| Falha | Exemplos | Você teve? |
|-------|----------|-----------|
| **Aba não encontrada** | "EXTRAS" chamada "HORAS EXTRAS" | [ ] Sim [ ] Não |
| **Coluna em posição diferente** | Chapa na coluna 2 em vez de 1 | [ ] Sim [ ] Não |
| **Formato de data** | "2026-11-01" em vez de "01/11/2026" | [ ] Sim [ ] Não |
| **Formato de duração** | Horas em vez de minutos | [ ] Sim [ ] Não |
| **Campos vazios** | Permitir célula vazia que quebra parser | [ ] Sim [ ] Não |

---

## 🎯 Passo 4: Decidir Ação

Preencha baseado nos resultados:

### Cenário A: Todos os 6 passaram
```
✅ Risco BAIXO
→ Ação: Vender R$ 490 normalmente
→ Próximo passo: Publicar calculadora (Semana 2)
```

### Cenário B: 1–2 falharam, mesma causa (ex: formato de data)
```
⚠️ Risco MÉDIO
→ Ação: Ajustar importador (~2h) + reteste
→ Estimativa de ajuste: 2–4h
→ Decisão: Vale a pena ou aumentar preço?
```

### Cenário C: 3+ falharam, várias causas
```
❌ Risco ALTO
→ Ação: Considerar CSV-first em vez de XLSX (~6h)
→ Ou aumentar preço para R$ 790 (inclui 10h manual)
→ Decisão: Investir em refactor ou aceitar preço maior?
```

### Seu cenário:
- [ ] A (todos passam)
- [ ] B (poucos falharam, mesma causa)
- [ ] C (muitos falharam, várias causas)
- [ ] Observação: ___________________

---

## 💰 Passo 5: Recalibrar Preço

Se descobriu que importação leva MAIS que 6h:

```
Tempo real por diagnóstico:
  - Importação: ___h
  - Calls/esclarecimentos: ___h
  - Total: ___h

Custo (@ R$ 200/h): R$ ______
Preço atual: R$ 490

Recomendação:
  [ ] Manter R$ 490 (margem aceitável)
  [ ] Aumentar para R$ 690 (inclui mais tempo)
  [ ] Aumentar para R$ 790 (inclui margem + risco)
```

---

## ✅ Quando entregar resultados

Você tem **até 08/11** para completar este teste.

**Entregar para:** Você mesmo (é seu gatilho para publicar)

**Próximo passo após Gate G0.1:**
- Preencher 20 contatos
- Revisor jurídico
- Configurar Resend + Vercel
- Publicar calculadora

