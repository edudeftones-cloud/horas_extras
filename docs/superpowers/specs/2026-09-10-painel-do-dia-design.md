# Spec — Painel do Dia (drill-down da Régua de Competência)

- **Data:** 2026-09-10
- **Base:** `2026-09-10-redesign-visual-design.md` (régua é a assinatura do painel).
- **Diretriz:** transformar a régua em ferramenta de análise. Sem mudança de backend.

## 1. Objetivo

Clicar num dia da Régua de Competência abre um **dashboard do dia** (`<dialog>`) com quem fez
horas extras naquele dia, para análise do gestor — respeitando os filtros ativos.

## 2. Dados

- `filteredRows()` (respeita `F.d/g/s/c`) → `diaRows = rows.filter(r => r[1] === dia)`.
- `DATA.collabs` = `[chapa, nome, supervisão, gerência, diretoria]`.
- Agregações do dia: total, nº colaboradores, média/colaborador, % do total do período.
- **Comparação:** `mediaDiaAtivo = totalRecorte / nºDiasComHE`; delta = `(totalDia − media) / media`.
- Sem API nova (o payload já é escopado por área → LGPD preservada).

## 3. UI (`<dialog id="diaDlg">`)

- **Cabeçalho:** dia da semana (selo "Fim de semana" quando aplicável) + data (`dd/MM/aaaa`).
- **Navegação:** `‹` / `›` (dia anterior/próximo, desabilitados nos limites) + **Fechar ✕**.
- **KPIs (4):** HE no dia · colaboradores · média por colaborador · % do período.
- **Comparação** (`aria-live="polite"`): `+42% vs. média dos dias com HE (6h30)`.
- **Quebras:** barras por supervisão e por gerência (top 8).
- **Tabela:** colaboradores do dia (nome, chapa, supervisão, gerência, horas), desc por horas;
  clique na linha → fecha o dialog e abre o detalhamento por data do colaborador (`F.c`).
- **Vazios:** "Sem horas extras neste dia." (KPIs zerados, sem barras).

## 4. Comportamento

- Clique na célula da régua → `abrirDia(dd/MM)` (substitui o resumo atual em `#reguaCap`).
- `‹/›` varrem os dias do período; Esc/backdrop fecham (nativo).
- Filtros alterados com o dialog aberto → re-renderiza.
- **URL:** `?dia=dd/MM` (abre no load; removido ao fechar).
- **Beacon:** `view` com `recorte: "dia=dd/MM"` ao abrir e ao trocar de dia.
- KPI "Dia mais crítico" (`#k4card`) abre o dialog nesse dia (clique/Enter).

## 5. Acessibilidade

- `<dialog>` nativo (foco, Esc, `inert`); `aria-labelledby` no título.
- `‹/›` com `aria-label`; estados desabilitados reais.
- Tabela com `<caption class="sr-only">` e `scope="col"`.
- `aria-live="polite"` na linha de comparação (anuncia troca de dia).
- Foco retorna à célula da régua ao fechar (nativo).

## 6. Fora de escopo

- Incluir `função` no payload de `/api/dados`.
- Gráficos além das barras; exportação do dia.

## 7. Critérios de aceite

- Dialog abre/fecha por mouse e teclado; `‹/›` respeitam limites.
- Respeita os filtros ativos; URL `?dia=` e beacon gravados.
- Contraste AA; tabela acessível; vazios tratados.
- `dotnet test` 71/71 (sem regressão) e smoke Docker OK.
