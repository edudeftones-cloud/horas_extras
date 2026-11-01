# Plano de Validação do Importador (Pré-venda)

**Status:** Gate G0.1 — antes de vender o diagnóstico R$ 490, validar que o He.App consegue processar planilhas de outras empresas.

**Risco:** Importador está hardcoded para formato específico. Se cliente envia planilha diferente, quebra — e o tempo de importação sai de 6h para 20h+ (manual).

**O que fazer:** Testar com 5 formatos reais, documentar o que quebra, decidir se precisa de ajuste antes de vender.

---

## Passo 1: Listar 5 formatos reais (você deve fazer)

De que sistemas seus clientes/fornecedores extraem relatório de ponto?

- [ ] Sistema de ponto da sua empresa (qual? Controle de acesso? Software de RH?)
- [ ] Sistema de outro cliente que você trabalhou (qual?)
- [ ] Planilha manual (qual estrutura?)
- [ ] Outro (qual?)

**Entregar:** 5 arquivos XLSX de exemplo (sem dados pessoais, só estrutura).

---

## Passo 2: Testar cada um no He.App

Para cada arquivo de teste:
1. Abrir He.App
2. Fazer import na interface
3. Anotar:
   - ✅ Passou?
   - ❌ Erro específico?
   - ⚠️ Quanto tempo levou?
   - 🔧 Quanto trabalho manual foi necessário?

---

## Passo 3: Documentar falhas

Se quebrou, filtra em 2 tipos:

| Tipo | Exemplos | Esforço para fixar |
|------|----------|-------------------|
| **Estrutura (abas/colunas)** | Aba chamada "HORAS EXTRAS" em vez de "EXTRAS"; coluna 5 é outro dado | 2–4h (código C#) |
| **Formato de dados** | Data em "2026-11-01" em vez de "01/11/2026"; duração em horas em vez de minutos | 1–2h |
| **Validação loose** | Permite campos em branco ou seções não mapeadas | 30min–1h |

---

## Passo 4: Decidir ação

- [ ] **Opção A:** Todos passaram → vender normalmente (risco baixo)
- [ ] **Opção B:** 1–2 falharam por formato → ajustar importador (+ 4h dev)
- [ ] **Opção C:** Muitos falharam → CSV-first em vez de XLSX (+ 6h dev)
- [ ] **Opção D:** Impossível prever formato → aumentar preço do diagnóstico para R$ 790 (inclui 10h manual)

---

## Passo 5: Atualizar preço

Depois de testar, recalibrar R$ 490:

- Tempo médio real de importação: ___h
- Tempo em calls/ajustes: ___h
- **Total**: ___h
- **Custo @ R$ 200/h**: R$ ____
- **Preço final** (deve cobrir 6h mínimo + margem): R$ ____

Se tempo > 6h, aumentar preço antes de vender.

---

## Quando fazer isso

**Gate G0.1:** Antes de publicar a calculadora (Semana 2).
Estimativa: 2h (você lista formatos) + 1h (teste manual) + 1h (análise) = 4h total.

Se sair caro (>10h de ajuste), considerar: diagnóstico focado só em números (sem importar planilha).
