# Importação Unificada — Spec

**Data:** 2026-10-07
**Escopo:** Substituir os 3 formulários de importação por 1 único, com planilha-template para download.

---

## Problema

O RH extrai dados do RM TOTVS em 3 relatórios separados (extras, folha, divergências), trata manualmente e importa cada um no painel por formulários distintos. Isso é lento, propenso a erro e confuso.

## Solução

**1 arquivo xlsx com 4 abas padronizadas**, importado de uma só vez. O sistema gera o template vazio para download, o RH preenche com os dados do TOTVS, e sobe tudo num único upload.

---

## Template xlsx — 4 abas

### Aba 1: GESTORES POR SEÇÃO

| Coluna | Tipo | Obrigatório |
|---|---|---|
| Seção | texto | sim |
| Supervisor | texto | sim |
| Gerência | texto | sim |
| Diretoria | texto | sim |

### Aba 2: EXTRAS

| Coluna | Tipo | Obrigatório |
|---|---|---|
| Chapa | texto | sim |
| Nome | texto | sim |
| Função | texto | não |
| Seção | texto | sim |
| Supervisor | texto | não (herda do mapa) |
| Gerência | texto | não (herda do mapa) |
| Diretoria | texto | não (herda do mapa) |
| Data | data dd/MM/yyyy | sim |
| Duração | tempo h:mm | sim |

### Aba 3: FOLHA

| Coluna | Tipo | Obrigatório |
|---|---|---|
| Chapa | texto | sim |
| Nome | texto | sim |
| Função | texto | não |
| Seção | texto | não |
| Desc. Evento | texto | sim |
| Ref. Evento (Horas) | número | não |
| Valor Evento Total | número | sim |
| MESCOMP | número (1-12) | sim |
| ANOCOMP | número (2000-2100) | sim |

### Aba 4: DIVERGÊNCIAS

| Coluna | Tipo | Obrigatório |
|---|---|---|
| Chapa | texto | sim |
| Nome | texto | sim |
| Seção | texto | não |
| Função | texto | não |
| Horário | texto | não |
| Período | texto dd/MM/yyyy à dd/MM/yyyy | sim (1ª linha) |
| Data | data dd/MM/yyyy | sim |
| Dia_Semana | texto | não |
| Batida1 | texto | não |
| Batida2 | texto | não |
| Batida3 | texto | não |
| Batida4 | texto | não |
| HTrab | texto | não |
| Extra Executadas Acima 2h | texto | não |
| Intrajornada | texto | não |
| Interjornada | texto | não |
| 7 Dias Sem Folga | texto | não |
| Batidas Incluídas | número | não |

---

## Endpoint: GET /api/admin/template

Gera o arquivo xlsx vazio com as 4 abas, cabeçalhos formatados e uma linha de exemplo comentada.

- Response: `Content-Type: application/vnd.openxmlformats-officedocument.spreadsheetml.sheet`
- Header: `Content-Disposition: attachment; filename="template-horas-extras.xlsx"`
- Sem autenticação de antiforgery (GET, idempotente)
- Requer role auditor

Implementação com ClosedXML (já no projeto):
- Cabeçalhos em negrito, coluna auto-width
- Linha 2 de cada aba com exemplo em cinza claro (dados fictícios)
- Aba FOLHA: MESCOMP e ANOCOMP pré-preenchidos com mês/ano atual

---

## Endpoint: POST /api/admin/import (modificado)

O endpoint existente `/api/admin/import` é expandido para detectar as abas presentes e importar tudo:

1. Campos do form: `arquivo` (obrigatório), `nome`, `inicio`, `fim` (obrigatórios se aba EXTRAS presente)
2. Abre o xlsx e detecta quais abas existem:
   - `GESTORES POR SEÇÃO` + `EXTRAS` → importa competência (lógica atual)
   - Aba com cabeçalhos CHAPA + DESC. EVENTO + VALOR EVENTO → importa folha
   - Aba com cabeçalhos CHAPA + DATA + EXTRA EXECUTADAS/INTRAJORNADA → importa divergências
3. Para cada aba presente, executa o importador correspondente
4. Response unificada com resultado de cada tipo importado:

```json
{
  "extras": { "sucesso": true, "competenciaId": 1, "secoes": 5, "lancamentos": 120, "erros": [], "avisos": [], "orfaos": [] },
  "folha": { "sucesso": true, "competencia": "09/2026", "lancamentos": 85, "colaboradores": 42, "horas": 340.5, "valor": 12500.00, "erros": [], "avisos": [] },
  "divergencias": { "sucesso": true, "competencia": "Setembro/2026", "lancamentos": 200, "colaboradores": 65, "erros": [], "avisos": [] },
  "abasDetectadas": ["EXTRAS", "FOLHA", "DIVERGÊNCIAS"]
}
```

Se apenas 1 ou 2 abas estiverem presentes, as chaves ausentes são `null`. Não é erro — permite importação parcial.

---

## Frontend: import.html simplificado

### Formulário único

- Campo "Mês de competência" (type=month) — gera nome e sugere período
- Campo "Nome da competência" (gerado, editável)
- Campo "Início do período" (date)
- Campo "Fim do período" (date)
- Campo "Planilha (.xlsx)" (file)
- Link "Baixar template" → GET /api/admin/template
- Botão "Importar"

### Resultado unificado

Após importação, mostra cards com resultado de cada tipo detectado:
- Card "Extras": seções, lançamentos, erros, avisos, órfãos
- Card "Folha": competência, lançamentos, colaboradores, horas, valor
- Card "Divergências": competência, lançamentos, colaboradores

### Tabelas de competências

Mantém as 3 tabelas existentes (competências, folhas, divergências) com botão de excluir individual. Sem mudança.

---

## Retrocompatibilidade

- Os 3 endpoints individuais (`/import`, `/folha/import`, `/divergencias/import`) continuam funcionando para quem já tem planilhas separadas
- O `/import` agora detecta abas adicionais além de EXTRAS; se não encontrar, funciona como antes (só extras)
- Zero mudança de schema

---

## Fora de escopo

- Migração do frontend para Vue/React (Fase 5)
- Validação cruzada entre abas (ex: chapa da folha existe nos extras)
- Geração automática do template com dados do TOTVS
