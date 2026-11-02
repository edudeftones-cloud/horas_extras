# Auditoria da Agência — Melhores práticas e camadas 2026/2027

> **Data:** 01/11/2026
> **Pergunta do operador:** "Estamos usando as melhores práticas e metodologias e contemplando todas as camadas para esse tipo de produto para 2026/2027?"
> **Objeto:** `2026-11-01-sintese-agencia-produto-low-ticket.md` + código de `calculadora-ec141`.
> **Painel:** 4 células independentes, sem acesso à opinião prévia do orquestrador:
> - Produto e Tendências (Product Manager + Trend Researcher)
> - Distribuição e Retenção (AI Citation Strategist + Email Strategist + Customer Success)
> - Engenharia e Segurança (Software Architect + Privacy Engineer + Accessibility Auditor)
> - Negócio e Operação, red team (Business Strategist + CFO + Strategy Duel)

---

## 1. Veredito

**Não. A metodologia de decisão é de alto nível, mas faltam as camadas de execução.**

| Célula | Nota | Frase-resumo |
|---|---|---|
| Produto e Tendências | **6,5** | Método forte; constrói antes de validar e não tem ciclo pós-compra |
| Distribuição e Retenção | **4** | Forte em oferta e honestidade; pós-venda, prova social, e-mail e AEO ausentes |
| Engenharia e Segurança | **4** | Núcleo de cálculo exemplar; build, CI, deploy e LGPD da captura não estão publicáveis |
| Negócio e Operação | **3** | A conta não fecha: custo de hora, fiscal, titularidade, pós-16/12 e documentos contraditórios |
| **Média** | **~4,4/10** | Sobe para ~7 com as correções da seção 4 |

## 2. O que é melhor que a prática comum (não cortar)

Convergência das 4 células:
- Golden tests da EC 141, recálculo no servidor, validação Zod estrita, limites de borda (`http.ts`).
- Honestidade estatística: admite que tráfego zero não gera A/B válido, coisa que quase ninguém admite.
- Uma variável por semana, hipótese e critério de corte escritos antes, ledger de experimentos.
- Escassez real (3 vagas por capacidade) em vez de contagem falsa.
- Guarda de vocabulário, seção "não verificado", red team.
- Corte do dashboard para 2027 com justificativa; local-first como diferencial de confiança.
- Decisão deliberada de **não** colocar IA generativa no produto, já que o valor é aritmética auditável. Precisa ser registrada como decisão.

## 3. Mapa de camadas (consolidado)

| Camada | Status | Fonte da evidência |
|---|---|---|
| Problema e dor em R$ | ✅ COBERTA | síntese §1, §3 |
| Escada de oferta | ✅ COBERTA | síntese §2 |
| Núcleo de cálculo e testes de domínio | ✅ COBERTA | `calculo.test.ts`, `regras.ts` |
| Experimentos e aprendizado | ✅ COBERTA | síntese §4 |
| Isca com valor rápido | 🟡 PARCIAL | calculadora existe, mas o build falha e não está publicada (404) |
| Preço | 🟡 PARCIAL | **5 preços diferentes circulando** (R$ 67 / 97 / 147 / 290–697) |
| Distribuição | 🟡 PARCIAL | canais definidos, sem ligação post → origem medida |
| Unit economics | 🟡 PARCIAL | taxa Kiwify não verificada (fontes: 8,99% + R$ 2,49 ou 4,99% + R$ 1) |
| Acessibilidade WCAG 2.2 | 🟡 PARCIAL | contraste de texto OK; borda do input ~1,56:1 (falha plausível de 1.4.11); sem axe |
| Política de privacidade | 🟡 PARCIAL | faltam controlador, base legal, Resend e Vercel com transferência (art. 33), retenção |
| Titularidade | 🟡 PARCIAL | identificada, nunca resolvida; **origem do `calculo.ts` precisa ser registrada** |
| Validação com o público antes do build | ❌ AUSENTE | 24h de build sem uma entrevista |
| Pós-compra, ativação e retenção | ❌ AUSENTE | nenhuma sequência, nenhum evento de ativação, nenhum ciclo de reembolso |
| Prova social | ❌ AUSENTE | sem mecanismo com zero clientes |
| E-mail e nutrição | ❌ AUSENTE | adiado; leads capturados sem sequência |
| CI, remote, deploy | ❌ AUSENTE | sem `.github/`, sem remote, sem projeto publicado |
| Segurança de borda | ❌ AUSENTE | sem CSP/headers, sem rate limit ou Turnstile em `/api/lead` |
| Analytics e origem | ❌ AUSENTE | sem script, campo `origem` inexistente: **o objetivo "testar canais" fica sem dado** |
| Consentimento na captura | ❌ AUSENTE | `CapturaView.tsx` sem checkbox nem link de privacidade |
| Operação fiscal | ❌ AUSENTE | quem emite nota, de que tipo, e o papel da Kiwify estão indefinidos |
| Capacidade do operador | ❌ AUSENTE | horas do diagnóstico nunca medidas (estimativas de 3,5h a 60h) |
| Governança (fonte única) | ❌ AUSENTE | 28 documentos de 01/11, contraditórios (INDICE diz "bloqueadores: nenhum", "começar V1 agora") |
| Estratégia pós-16/12 | ❌ AUSENTE | nada para jan–dez/2027; próximo gatilho real em 16/12/2027 (40h) |

## 4. Lacunas priorizadas

### Bloqueiam a primeira venda
| # | Lacuna | Horas |
|---|---|---|
| B1 | **Fonte única da verdade**: `STATUS.md` com preço, gate e bloqueadores; demais docs marcados como superados | 2 |
| B2 | **Build verde + versão canônica** da calculadora (duas histórias no git) | 3–4 |
| B3 | **Repo privado + CI** (build, check, vitest, e2e em todo push) + **Cloudflare Pages** (a Vercel Hobby tem termos não comerciais: conferir) | 3 |
| B4 | **LGPD da captura**: checkbox separado, link, política completa | 4 |
| B5 | **Titularidade**: declaração datada + leitura do contrato + nota de origem do `calculo.ts` | 2–3 (+ consulta gratuita) |
| B6 | **Decisão fiscal** por produto (pesquisa Sebrae ou prefeitura) e **taxa Kiwify oficial** | 3–5 |

### Fazem o projeto cumprir o próprio objetivo
| # | Lacuna | Horas |
|---|---|---|
| O1 | **6–8 entrevistas** (DP, contadores) antes do build do Kit: "pagaria R$ 67 por isso?" | 4 |
| O2 | **Medição**: campo `origem`, `src`/`sck`, Cloudflare Web Analytics, evento de ativação "relatório gerado" | 3–4 |
| O3 | **Sequência pós-compra transacional**: D0 acesso · D1 preencher setores · D2 como ler sem virar parecer · D4 levar à diretoria · D5 convite ao diagnóstico **só para quem gerou o relatório e está acima do limiar** · D7 pedido de depoimento | 3–4 |
| O4 | **Prova social com zero clientes**: 5–8 beta testers com permissão escrita, rotulados como beta, e **método publicado** (fórmula, premissas, golden tests) | 4 (+ espera) |
| O5 | **Medir horas reais** do diagnóstico em 2 pilotos antes de vender em escala (o líquido de R$ ~443 cai para R$ 11/h se levar 40h) | 6–8 |
| O6 | Borda: CSP/headers + Turnstile em `/api/lead` | 2–3 |

### Ficam para 2027 (não cabem e não pagam agora)
- AEO: página-definição com autor e data + baseline manual de 20 prompts em 4 motores (~4h, em janeiro). **`llms.txt` e schema FAQ não são alavanca**: sem efeito mensurável em estudo com 300 mil domínios, e o rich result de FAQ saiu do Google em 2026 (fontes secundárias). Citação por IA depende quase só de menções de terceiros.
- Recorrência (radar mensal, atualizações regulatórias): só depois de validar, porque cria custo de manutenção a cada mudança de regra.
- Conteúdo evergreen para o gatilho de 16/12/2027 (40h, +10% cumulativo) e para a LC do art. 5º (MEI/ME/EPP).

## 5. A aritmética que muda o plano

| | Horas |
|---|---|
| Plano original (síntese §5) | 33–34 |
| Bloqueadores B1–B6 | 17–21 |
| Objetivo O1–O6 | 22–27 |
| **Total** | **~72–82** |
| Disponível até 29/11 (10h/sem) | **~43** |
| Disponível até 16/12 | **~65** |

**Não cabe tudo antes de 16/12.** Isso força uma escolha (seção 6).

## 6. O melhor argumento contra a tese, e o veredito

**Contra:** "low-ticket para testar canais" com audiência zero e R$ 0 de tráfego não gera volume para testar nada, e o Kit gasta ~24h antes de um sinal de compra. O tema esfria depois de 16/12.

**Veredito do red team:** a tese **se sustenta só como experimento qualitativo e barato**, não como plano de teste estatístico de canais nem como build de 34h antes de haver comprador.

**Recomendação consolidada da agência:** inverter a ordem dentro do mesmo produto.
1. **S1–S2:** B1–B6 + O1 (entrevistas) + O2 (medição) + calculadora publicada com origem medida. É aqui que o teste de canais começa de fato: a isca grátis é o instrumento de medição.
2. **Gate em 15/11:** se as entrevistas e os cadastros sinalizarem demanda, construir o Kit (S3–S4) junto com O3/O4. Se não, o Kit não é construído e o aprendizado de canais continua com a calculadora + diagnóstico.
3. **Opção de pré-venda** (técnica a testar): página Kiwify do Kit com entrega em data fixa e reembolso garantido, para validar com dinheiro antes das 24h de build.

## 7. Validação cruzada com a avaliação anterior do orquestrador

| Ponto | Orquestrador | Agência |
|---|---|---|
| CI e enforcement | lacuna #1 | ✅ confirmado (B3) |
| Fonte única da verdade | lacuna #2 | ✅ confirmado, pior que o estimado (28 docs) |
| Pós-venda e retenção | lacuna | ✅ confirmado (O3) |
| Prova social | lacuna | ✅ confirmado (O4) |
| Fiscal e operação | lacuna | ✅ confirmado (B6) |
| `llms.txt` + schema FAQ | recomendado | ❌ **corrigido**: não é alavanca em 2026 |
| Custo extra | ~10h | ❌ **subestimado**: são ~40–48h |
| Entrevistas antes do build | não citado | 🆕 novo (O1) |
| Horas reais do diagnóstico | não citado | 🆕 novo (O5) |
| Vercel Hobby não comercial / Cloudflare Pages | não citado | 🆕 novo (B3) |
| CSP, rate limit, Turnstile | não citado | 🆕 novo (O6) |
| Preço único (5 valores circulando) | não citado | 🆕 novo (B1) |
| Origem do `calculo.ts` na titularidade | não citado | 🆕 novo (B5) |
| Risco de produto de data única | não citado | 🆕 novo (seção 4, 2027) |

## 8. Não verificado
Taxa oficial da Kiwify (fontes conflitantes) · termos da Vercel Hobby e regras da ANPD para pequeno porte (de memória) · descontinuação do rich result de FAQ (fonte secundária) · data da fase 40h no DOU impresso · contraste exato e foco visível no navegador.
