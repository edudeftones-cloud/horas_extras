# Síntese da Agência — Produto Low-Ticket para teste de canais (01/11/2026)

> **Pedido do operador:** produto digital low-ticket + upsell na Kiwify, efeito UAU, venda rápida. **Motivo declarado:** testar vários canais e técnicas de venda.
> **Decisões do operador:** upsell = Diagnóstico R$ 490 · tráfego pago R$ 0 · plataforma Kiwify · formato do front-end delegado à agência.
> **Equipe (4 células em paralelo, só análise):** Oferta e Preço (Offer & Lead Gen + Pricing Analyst) · Canais (Growth Hacker + Experiment Tracker) · UAU (UX Architect + Whimsy Injector + Data Viz) · Red Team (Reality Checker + Legal Compliance Checker).
> **Complemento:** `2026-11-01-pesquisa-referencias-visuais-dashboard.md` (linguagem visual).
> **Status:** aguardando aprovação do operador.

---

## 1. Veredito: unânime, 4 de 4

**Front-end = Kit Choque 5x2 por Setor (opção A)**. O Dashboard V1 por colaborador fica para 2027, como upsell digital, se a demanda aparecer.

| Critério | Kit por setor | Dashboard V1 |
|---|---|---|
| Pagar → ver o próprio R$ | 3–5 min | 30–70 min |
| Número correto | sim, usa `calculo.ts` validado | não: card de custo usa **R$ 50/h fixo** (`V1_Teste/painel.js:153`) |
| Dado pessoal | não (agregado; setor com < 5 pessoas vai para "Outros") | sim (nome e chapa na tela) |
| Estado real | núcleo pronto | não renderiza: `const PAINEL_DATA` não chega a `window` (`dados_painel.js:11` × `standalone-loader.js:41`), typo `aguardarERendizar` (`painel.js:189,191`), dados fictícios, `.bat` placeholder, sem parser XLSX no navegador |
| Build | ~24h (20–28) | 60–90h |
| Veredito Red Team | **CABE** | **NÃO CABE** |

## 2. Escada de valor na Kiwify

| Degrau | O quê | Preço | Observação |
|---|---|---|---|
| Isca | Calculadora do Choque 5x2 (pronta, precisa de conserto) | grátis | CTA principal muda de "falar sobre diagnóstico" para **o Kit** (`texto.ts`) |
| **Front-end** | **Kit Choque 5x2 por Setor**: impacto R$ por setor, Pareto, waterfall 220→210→200, relatório A4 para a diretoria, roteiro de 15 min | **R$ 67** | testar R$ 47 e R$ 97 **em janelas sequenciais** (sem A/B simultâneo com tráfego zero) |
| Order bump | Planilha XLSX de acompanhamento mensal por setor (fixtures iguais a `calculo.ts`) | R$ 19 | 3–4h; sem revisão jurídica |
| Upsell | Diagnóstico com o ponto real (dossiê 4 blocos + call 30 min) | R$ 490 | "O kit mostrou **quanto**. O diagnóstico mostra **quem**." 3 vagas/mês (escassez real, por capacidade) |
| Topo | Implantação He.App | sob proposta | via call, fora da Kiwify; depende da titularidade (seção 6) |

**Divergência resolvida (upsell 1-clique × CTA contextual):** o 1-clique da Kiwify acontece antes de o comprador ver o número e não sabe o porte da empresa. A célula UX prefere um CTA dentro do Kit, mostrado só depois do relatório, para quem tem massa ≥ R$ 25k/mês **ou** > 100 colaboradores, e nunca para jornada ≤ 40h (choque zero). **Resolução:** no v1, CTA contextual. O 1-clique entra depois **como experimento de técnica de venda**, que é justamente o objetivo do projeto.

**Unit economics (suposição, taxa Kiwify não verificada, placeholder 9% + R$ 2,49):** 100 compradores × R$ 67 + 20% de bump + 3 diagnósticos ≈ **R$ 6.800 líquidos**. Um diagnóstico equivale a cerca de 7 Kits. Teto de entrega do diagnóstico a R$ 70/h: **~6h**. Medir nos primeiros pilotos.

## 3. Formato e efeito UAU

- **Web estática** após a compra (obrigado da Kiwify → `/kit`), cálculo **no navegador**, sem login, sem DRM, sem upload. Pré-preenche com o que a pessoa digitou na calculadora grátis.
- **Jornada de 5 min:** entrada (jornada + setores) → **revelação** (count-up do R$/ano no acento âmbar; equivalência "= 1,2 mês do seu gasto atual com HE") → waterfall do divisor → Pareto ("3 setores = 81%") → relatório A4 (`@media print`) → CTA do diagnóstico.
- Linguagem visual: ver o documento de pesquisa (ClickHouse + Stripe `tnum` + Wise display 900 + escada de superfícies do Linear; tema escuro na tela, claro no relatório; azul/âmbar CVD-safe).

## 4. Canais: a resposta honesta ao "testar vários canais"

Com 10h/semana, audiência zero e janela até 16/12, **não há volume para testar vários canais com validade estatística**. Para detectar 2% → 4% de conversão são necessários ~1.100 visitantes por braço. A estratégia é instrumentar tudo e extrair **aprendizado qualitativo** por canal:

| Papel | Canais |
|---|---|
| Principais, até decisão | **LinkedIn pessoal** (1 post/sem + DMs aos 20 contatos) · **grupos de DP/contabilidade** (responder com cálculo) |
| Leves | **contadores** (afiliado Kiwify/indicação) · **live relâmpago** com cálculo ao vivo |
| Ativos para depois de 16/12 | SEO de cauda longa na calculadora · Shorts/Reels (reuso do post) · e-mail (só com base consentida ≥ 30) |

Técnicas, **uma variável por semana**: preço-âncora × sem âncora; urgência com a data real 16/12 (sem contagem falsa); bump × 1-clique; post com cálculo × só texto. Instrumentação com R$ 0: `src`/`sck` nos links da Kiwify (confirmar com compra-teste), campo `origem` no lead, Cloudflare Web Analytics, checkbox de consentimento de marketing separado, ledger semanal de experimentos.

**Gate G1 (30 cadastros até 15/11) é improvável** com 20 contatos. Proposta: **10 cadastros com origem + 3 respostas qualificadas**. Decisão do operador.

## 5. Plano e horas (03/11 → 20/12, ~10h/semana)

| Semana | Build | Canais |
|---|---|---|
| S1 até 08/11 | **Passo 0:** consertar a isca (ver 6.1) + instrumentação + consentimento (~7h) | LinkedIn post 1 + 5 DMs |
| S2 até 15/11 | Kit: entrada por setor + `calculo.ts` N setores + golden tests | LinkedIn + grupos + 2 contadores · G1 |
| S3 até 22/11 | Kit: revelação, waterfall, Pareto, relatório A4 | LinkedIn + grupos + FAQ SEO |
| S4 até 29/11 | Página Kiwify, bump, CTA, e2e, revisão adversarial · **Kit no ar** | Live 1 · teste de preço 1 |
| S5–S7 até 20/12 | ajustes | teste 2 · live 2 · lançamento na vigência 16/12 · retro do ledger |

Total de build ≈ **33h** (conserto 3 + instrumentação 4 + Kit 24 + Kiwify 3). Folga apertada. Se o Kit passar de 28h, o teste de preço vai para depois de 16/12.

## 6. Bloqueadores antes de vender

### 6.1 Isca quebrada (verificado e parcialmente corrigido nesta sessão, sem commit)
- **Corrigido:** JSX corrompido em `Calculadora.tsx:64` (impedia o build); `COLABORADORES_MAXIMO` restaurado em `regras.ts` e usado também em `validacao.ts` (a captura de lead respondia 400, ou seja, **nenhum lead chegava**); `lead.ts`/`choque.ts` agora importam de `server/env` (a camada que os testes mockam); jsdom ligado nos testes de UI.
- **Resultado:** 63/75 testes passando (antes 54/62). `astro check`: **0 erros no código de produção**. Os 12 restantes estão todos em arquivos de teste.
- **Causa raiz pendente:** o repositório tem **duas histórias**: a 1ª implementação (`192391a…b40bb5a`, mais completa) e uma reimplementação (`5741ddc…721e241`, −180 linhas em Calculadora, −106 em CapturaView). Os testes descrevem a 1ª. **Decidir a versão canônica é o Passo 0 do build.**
- **Não publicada:** sem remote git, `calculadora-ec141.vercel.app` responde 404 (mas o LEIA-ME do V1 aponta para ela); Resend sem configuração.

### 6.2 Titularidade do He.App: bloqueia o **upsell e o topo**, não o Kit
Hoje a premissa vem só de autodeclaração (`CHECKLIST-LANCAMENTO-CALCULADORA.md:14`). O commit `e9876f3` tirou o bloqueador dos specs sem fechá-lo. Mínimo antes da 1ª venda de R$ 490: (1) declaração datada de onde, quando e com que equipamento o He.App foi feito; (2) leitura do contrato de trabalho e aditivos (exclusividade, não concorrência, cessão de criações).

### 6.3 LGPD
- **Captura:** base legal, transferência internacional via Resend (art. 33), retenção e canal do encarregado na página de privacidade.
- **Diagnóstico:** o operador trata dados de funcionários de terceiros. Precisa de termo de tratamento simples, pedido para remover CPF/matrícula antes do envio e prazo de exclusão declarado.

### 6.4 Copy com promessas indevidas em `_venda/` (retirar antes de publicar)
"LGPD 100%" (`PROPOSTA-COMERCIAL.md:56`, `FAQ-CLIENTE.md:77,120`) · "dados não saem da máquina", falso para o diagnóstico (`PROPOSTA-COMERCIAL.md:27`, `COMECE-AQUI.md:36`; e a linha 86 pede WeTransfer) · "5% de aumento", **errado, o certo é +4,76% e depois +10% cumulativo** (`FAQ-CLIENTE.md:27`) · "economize R$ 490" (`FAQ-CLIENTE.md:158`) · "impacto reduz 20–30%" sem fonte (`MANUAL-DIAGNOSTICO.md:155`) · "revisor jurídico aprovou" (`CHECKLIST-MOVER-PROJETOS-PRONTOS.md:126`) · "primeira análise em 24h" (`FAQ-CLIENTE.md:85`). Incluir "blindagem" no `VOCABULARIO_PROIBIDO` (`texto.ts:51-64`) e estender a guarda às strings fixas.

### 6.5 Premissa a declarar na tela
O custo é `massa × aumento`. Não inclui DSR, reflexos, 13º nem encargos. A tela precisa dizer se a massa informada já inclui esses itens.

## 7. O que a agência NÃO faria
Dashboard V1 antes de 2027 · vários canais em paralelo como se fossem teste estatístico · A/B simultâneo · DRM, bloqueio de reembolso, CPF em marca d'água · upload de planilha no v1 · contagem regressiva falsa · vender o R$ 490 antes da titularidade por escrito · "conformidade"/"compliance"/"violação" em qualquer texto.

## 8. Não verificado
Taxa e comportamento de `src`/`sck` da Kiwify · e2e Playwright (depende do build completo e do Passo 0) · tempo real de um diagnóstico · data exata da 2ª fase (40h) no DOU impresso (`regras.ts` usa 16/12/2027).
