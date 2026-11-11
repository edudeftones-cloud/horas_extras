# Cenário C — Diagnóstico Pago de Hora Extra (design)

> **Data:** 01/11/2026
> **Decidido a partir de:** `2026-11-01-parecer-final-produto-digital-ec141.md` (parecer de 8 avaliadores, veredito REPROVAR para o plano original)
> **Substitui como rota de execução:** `../plans/2026-11-01-plano-produto-digital-low-ticket-2027.md`
> **Status:** aguardando revisão do operador

---

## 1. Decisão central

Não construir o produto empacotado agora. **Vender o diagnóstico que já é entregável hoje**, usando o `He.App` que roda em produção, e deixar que os casos reais escrevam a especificação do produto em 2027.

Inverte a escada de valor do plano original: em vez de low-ticket → high-ticket, começa pelo **serviço de ticket médio**, que gera receita sem build e produz, como subproduto, as planilhas reais de outras empresas que hoje faltam para validar o motor.

---

## 2. Restrições que moldam este design

| Restrição | Consequência de design |
|---|---|
| Operador solo, ~10h/semana | Nada que exija mais de ~12h de build antes da primeira venda |
| Sem verba de tráfego | Canais orgânicos e rede direta; nenhuma premissa de volume de visitas |
| Audiência zero (canais existem, público não) | O primeiro cliente vem de conversa um-a-um, não de funil |
| **Sem advogado ou contador parceiro** | **Zero afirmação de conformidade legal. Diagnóstico estritamente gerencial e financeiro.** |
| `He.App` é projeto próprio e independente | Caminho livre para vender serviço e derivados |

---

## 3. O que se vende

**Diagnóstico de Hora Extra e Impacto da Nova Jornada — R$ 490** (preço de teste; calibrar após as 3 primeiras vendas).

Entrega: cliente envia o relatório de ponto do último mês → você processa no `He.App` → devolve dossiê em PDF + 30 minutos de leitura por chamada.

### 3.1. Conteúdo do dossiê (4 blocos)

1. **Custo real de HE em R$** — total do mês com encargos e DSR, e a massa anualizada.
2. **Concentração** — curva de Pareto: quais setores e gestores respondem por 80% do volume; intensidade por colaborador.
3. **Impacto do divisor** — o encarecimento automático da hora extra pela irredutibilidade salarial, calculado **sobre a folha dele**:
   - 44h → 42h (vigência **16/12/2026**): divisor 220 → 210, **+4,76%**
   - 42h → 40h (~dez/2027): divisor 210 → 200, total **+10,0% cumulativo contra 220** (não somar com o anterior)
   - **Ramificação obrigatória:** quem já tem jornada ≤ 40h não sofre redução (EC 141, art. 4º) → choque **zero**. Sem essa ramificação o número sai errado.
4. **Mapa de dias acionados** — quantos colaboradores foram acionados 6 ou 7 dias na mesma semana, apresentado como **dado operacional para verificação**, nunca como infração.

### 3.2. Linguagem — regra inviolável

Sem advogado, o dossiê **não afirma conformidade nem irregularidade**. Vocabulário permitido: *"colaboradores acionados 6+ dias na semana"*, *"concentração a verificar"*, *"impacto financeiro estimado"*. Vocabulário proibido: *"violação"*, *"infração"*, *"irregular"*, *"adequação à EC 141"*, *"conformidade"*.

Rodapé obrigatório: documento de natureza **gerencial e financeira**, não é parecer jurídico nem contábil; regimes especiais (12x36, turnos ininterruptos de revezamento, acordos coletivos, exclusões do art. 8º da EC 141) exigem análise profissional específica.

**Por que isso não enfraquece a oferta:** o choque do divisor é aritmética, não interpretação. É o número que dói no bolso de quem assina, e não depende de opinião jurídica para ser verdadeiro.

---

## 4. Único item construído antes da primeira venda

**Calculadora do Choque 5x2** — página única, estática.

- Entrada: headcount e massa mensal de HE em R$ (ou horas + valor-hora médio)
- Saída: encarecimento em R$/mês e R$/ano a partir de **16/12/2026**, com a ramificação do art. 4º
- Captura: nome, e-mail, empresa, porte
- Âncora de urgência: a data de vigência, com a contagem correta
- **Estimativa: 4–6h** (revisada para baixo — ver 4.2)

Reaproveita a lógica de cálculo que já existe no `He.App`. Não depende do painel, não depende de upload de planilha, não trata dado pessoal de funcionário.

### 4.2. Base reaproveitada: `_PROJETOS/site_eduardo-impl`

Não se começa do zero. O projeto Astro existente já tem, com testes, a plataforma inteira de que a calculadora precisa:

| Ativo existente | Caminho | Uso aqui |
|---|---|---|
| Casca Astro, layout e tokens | `src/layouts/Base.astro`, `src/components/{Botao,Cabecalho,Rodape}.astro` | Página pronta, sem build de design |
| Formulário multi-etapa com progresso | `src/diagnostico/ui/{Diagnostico,PerguntaView,FasesProgresso,ResultadoView}.tsx` | Padrão de UI da calculadora |
| **Recálculo no servidor** | `src/diagnostico/ui/api.ts` + `src/pages/api/resultado.ts` | O navegador não é fonte de verdade — já implementado |
| Regras como dado, versionadas | `src/diagnostico/regras.ts` (campo `versao`) | Mesmo padrão para as regras da EC 141, com data de vigência |
| Persistência e captura | `src/diagnostico/ui/armazenamento.ts` | Captura de lead |
| Página de privacidade | `src/pages/privacidade.astro` | Exigência de LGPD já atendida |
| Arnês de teste | `vitest.config.ts`, `playwright.config.ts`, `*.test.ts` por módulo | Golden tests do cálculo desde o primeiro commit |

**O que NÃO transfere, e é honesto dizer:** o motor de pontuação atual é **qualitativo** (múltipla escolha → nível → média por fase). A calculadora é **quantitativa** (headcount e R$ → aritmética do divisor). Logo `pontuacao.ts` e `resultado.ts` não são reusados — é um núcleo de cálculo novo, mas pequeno: aritmética pura, com a ramificação do art. 4º, mais testes. O que vem de graça é a casca, o roteamento, o recálculo no servidor, a captura e o arnês de teste — que é a maior parte do custo.

### 4.3. Entrega do dossiê: avaliar `_REPOSITÓRIOS/proposta-web`

Existe uma skill que gera **proposta comercial como página web de uma página** (estilo escuro, animado, enxuto), com template aprovado e 4 exemplos reais (`exemplos/{suzano,enuve,gl-construir,trinus}`). Entregar o diagnóstico como **link** em vez de PDF é um salto de percepção de valor a custo quase zero.

**Verificar antes de usar:** a skill está configurada para **"Playbook Lab"** e cita um operador chamado Victor, além de Pipedrive e TLDV no fluxo. Não é material neutro. Antes de reaproveitar, confirmar se há direito de uso e reconfigurar `config.json` e o template para a sua marca. Se não houver, o formato (página única escura, mostrar em vez de listar) continua valendo como **referência de estrutura**, sem copiar conteúdo.

### 4.4. Outras referências disponíveis

- `_REPOSITÓRIOS/modern-panel-sga` — painel React/Vite com shadcn (`components.json`): referência de dashboard para o produto de 2027, não para agora.
- `_REPOSITÓRIOS/{awesome-design-md,design-system-prompts-main,ui-ux-pro-max-skill,taste-skill,hyperframes-main}` — referências de direção visual.
- `_PROJETOS/_sites/barbearia*` — landing pages de cliente, úteis como referência de estrutura comercial.

### 4.1. O diferencial de credibilidade

A calculadora declara a contagem de prazo corretamente: EC 141 de **16/10/2026**, publicada no DOU em edição extra no mesmo dia; prazo de 2 meses encerra em **15/12/2026**; vigência dos 2 DSR e do teto de 42h a partir de **16/12/2026** (LC 95/1998, art. 8º, §1º). A maior parte do conteúdo gratuito vai publicar "15/12". Acertar isso é prova de rigor a custo zero.

---

## 5. Fora de escopo — explícito

Nada disto se constrói nesta fase: kit `.zip`, pasta Inbox/Processados, `.bat`, `motor_conversao.ps1`, `SKILL.md`, `PROMPT_UNIVERSAL`, licenciamento/DRM/ECDSA/Cloudflare Worker, marca d'água, AES com PIN, ofuscação, MCP, perfis de ERP, 4 personas, 4 skins, Modo TV, white-label, Meta CAPI, `llms.txt`, order bumps, página de checkout em Kiwify/Hotmart.

---

## 6. Execução — 6 semanas, ~60h, com gates

| Semana | Entrega | Horas | Gate |
|---|---|---|---|
| **S1** até 08/11 | Construir a Calculadora do Choque 5x2 sobre a base `site_eduardo-impl`. Escrever o roteiro de 1 página do dossiê. Listar 20 contatos nominais da rede (RH/DP, contadores, donos de PME) | ~10h | **G0:** calculadora no ar e 20 nomes listados |
| **S2** até 15/11 | Publicar a calculadora. 3 posts no LinkedIn com o cálculo do divisor. Falar um-a-um com os 20 contatos. Responder em fóruns de DP com cálculo real | ~10h | **G1:** 30 cadastros qualificados **OU** 2 diagnósticos pagos |
| **S3–S4** até 29/11 | Entregar os diagnósticos vendidos. Registrar cada fricção: formato do export, colunas ausentes, perguntas do cliente | ~20h | **G2 (22/11):** 1º dossiê entregue. **G3 (29/11):** cada export recebido virou fixture |
| **S5** até 06/12 | Escrever a spec do produto a partir dos logs reais. Calibrar preço | ~8h | **G4:** 3 diagnósticos pagos |
| **S6** até 13/12 | Captação na véspera da vigência (16/12). Conteúdo com a data correta | ~8h | **G5:** decidir construir ou não o produto empacotado |

---

## 7. Critérios de kill

- **15/11** — menos de 30 cadastros qualificados **e** zero venda → o canal está errado; trocar de canal antes de insistir no mesmo.
- **06/12** — menos de 3 diagnósticos pagos → **não construir** o produto empacotado. A demanda não se provou.
- **Qualquer momento** — se o tempo médio de entrega de um diagnóstico passar de 6h, o preço de R$ 490 está errado: subir ou reduzir escopo do dossiê.
- **31/01/2027** — se o produto tiver sido construído e vender menos de 10 unidades → parar de construir features.

---

## 8. Riscos aceitos conscientemente

| Risco | Por que é aceito |
|---|---|
| Serviço não escala como produto | O objetivo desta fase é **descobrir**, não escalar. Escala é problema de 2027. |
| R$ 490 pode ser caro ou barato demais | É preço de teste; as 3 primeiras vendas calibram. |
| Sem afirmação de conformidade, perde-se o apelo do "medo da fiscalização" | Troca deliberada: menos apelo, risco de responsabilização próximo de zero. Reavaliar se houver parceiro jurídico. |
| Concorrentes gratuitos (Pontotel e similares) publicam conteúdo sobre o tema | Eles publicam conteúdo genérico; o diagnóstico usa **o dado do cliente**. É outra categoria. |
| Audiência zero | Por isso o canal primário são os 20 contatos nominais, não o alcance orgânico. |

---

## 9. Dependência técnica a verificar na S1

O `He.App` precisa processar o relatório de ponto **de outra empresa**, não só o da sua. `PlanilhaImportador.cs:9-10` tem nomes de aba *hardcoded* e o importador nunca viu outro formato. Antes de prometer prazo a um cliente pagante, rodar o importador contra pelo menos um export de formato diferente e medir quanto trabalho manual sobra. Se sobrar muito, o preço de R$ 490 precisa cobrir isso.
