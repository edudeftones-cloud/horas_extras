# Pesquisa — Referências visuais para o dashboard do produto low-ticket

> **Data:** 01/11/2026
> **Fontes:** `_REPOSITÓRIOS/awesome-design-md` (DESIGN.md de 69 sites reais, interpretações "inspired"), `_REPOSITÓRIOS/ui-ux-pro-max-skill/src/ui-ux-pro-max/data/{products,styles,charts,ux-guidelines}.csv`, `_REPOSITÓRIOS/taste-skill/skills/taste-skill/SKILL.md`, tokens atuais de `_PROJETOS/calculadora-ec141/src/styles/global.css`.
> **Alvo:** o painel do produto de entrada (Kit Choque 5x2 por Setor, recomendado pela célula de Oferta) e, depois, o Dashboard V1.
> **Regra de uso:** extrair **princípios**, nunca copiar marca, logo, nome ou layout identificável de terceiros.

---

## 1. Ponto de partida: a identidade que já existe

A calculadora já tem identidade: fundo grafite azulado `oklch(0.17 0.012 265)`, superfícies em degrau e **um único acento âmbar-laranja** `oklch(0.72 0.17 48)`. O painel pago **herda essa identidade**: a continuidade entre a isca grátis e o produto pago é parte do UAU ("é a mesma coisa, só que com o meu número e por setor").

## 2. Os 8 sites que mais servem, e o que roubar de cada um

| # | Site (DESIGN.md) | Princípio a extrair | Onde aplicar no Kit |
|---|---|---|---|
| 1 | **ClickHouse** | Preto quase puro + **um único acento elétrico usado nos números de destaque** ("2.8k+"). Sem decoração atmosférica. | O número em R$ do choque sai no acento âmbar, enorme. É o mesmo DNA da calculadora. |
| 2 | **Stripe** | **Algarismos tabulares (`font-variant-numeric: tabular-nums`) em toda célula com dinheiro**; tinta navy em vez de preto; o dashboard inverte para shell escuro. | Toda tabela e todo KPI em R$ com `tnum`, para que as colunas alinhem e passem rigor financeiro. |
| 3 | **Wise** | Display **muito pesado (peso 900) e gigante** para o número-herói; cantos de 24px amigáveis; um acento só. | A "revelação": o R$/ano em display 900, 64–96px. Um fintech amigável, não um banco. |
| 4 | **Linear** | Escada de 4 superfícies **sem sombra**, hierarquia por bordas de 1px; o acento só em foco e CTA. | O shell do painel. Densidade sem poluição; o acento nunca é decorativo. |
| 5 | **Revolut / Airtable** | **Bandas de polaridade alternada**: o escuro conta a história, o claro mostra tabela e catálogo. | Tela escura para a revelação; bloco claro para a tabela por setor e o **relatório A4** (imprime bem). |
| 6 | **PostHog** | Callouts em tom pastel ("Dica", "Atenção") no lugar de alarme vermelho. | Avisos como "concentração a verificar" e o rodapé gerencial. Tom neutro, **sem vocabulário de infração**. |
| 7 | **Sentry** | **Destaque de palavra-chave** dentro do título, como syntax highlight. | Headline do resultado: "Sua hora extra fica **R$ 18.430/mês** mais cara a partir de 16/12". |
| 8 | **Supabase / Vercel** | "O screenshot do produto é o argumento": UI composta em vez de foto ou ilustração. | Página de vendas na Kiwify e posts mostram **o próprio painel**, com dados fictícios realistas. |

**Descartados de propósito:**
- Mesh gradient (Stripe/Vercel): caro, e hoje lido como "estética de IA".
- Roxo/lilás: a "Lila ban" do taste-skill.
- Mascotes (PostHog/Sentry): não combinam com quem leva o relatório à diretoria.
- Display serifado: banido em dashboard pelo taste-skill.

## 3. Arquétipo de dashboard (ui-ux-pro-max)

O produto cruza três estilos do `styles.csv`:
- **Executive Dashboard (#30):** poucos KPIs grandes, count-up nos valores, setas de tendência, hover lift.
- **Financial Dashboard (#36):** animação de número, transições de cor por sinal, *audit trail*.
- **Comparative Analysis (#33):** comparação lado a lado, crescimento das barras até o valor, delta com seta.

Para o perfil "Micro SaaS", o `products.csv` recomenda justamente o **Executive Dashboard** com "mostre o produto rápido, velocidade é tudo". A regra de densidade do taste-skill vale aqui: com densidade alta, **nada de card genérico em toda métrica**. Agrupar por `divide-y`, bordas e espaço negativo.

## 4. Gráfico certo para cada pergunta (mapeado do `charts.csv`)

| Pergunta do comprador | Gráfico | Por quê | Evitar |
|---|---|---|---|
| "Quanto vai custar a mais?" | **Número-herói + bullet chart** (hoje vs. 42h vs. 40h) | KPI contra referência em pouco espaço (#18) | Gauge/velocímetro |
| "Como chega nos +10%?" | **Waterfall** 220 → 210 → 200 | Mudança cumulativa (#13). **Mostra visualmente que +10% é contra 220 e não soma com +4,76%**, ou seja, o próprio gráfico impede o erro aritmético que o parecer apontou | Duas barras lado a lado somáveis |
| "Onde está concentrado?" | **Pareto**: barra horizontal ordenada + linha acumulada, com marca nos 80% | Ranking de categorias (#2) | Pizza com 8+ fatias |
| "Que fatia é isso do total?" | **Waffle** ("cada quadrado = R$ 1.000") | Proporção legível e emocional (#19) | Pizza/donut 3D |
| "E se minha jornada já é 40h?" | **Card de estado** "choque zero" com explicação do art. 4º | Ramificação obrigatória, sem gráfico | Mostrar +4,76% errado |
| (Dashboard V1, depois) "Quem foi acionado 6+ dias?" | **Heatmap calendário** semana × dia | Padrão temporal (#5) | Lista vermelha de "infratores" |

**Cor de dados (CVD-safe):** não usar par verde/vermelho para custo. Custo adicional no **âmbar (acento)**, referência/hoje em **azul-acinzentado neutro**, aumento com **seta + sinal + texto**, nunca só cor. Toda visualização tem fallback em tabela (as notas de acessibilidade do `charts.csv`).

## 5. Tipografia e tokens

- **Fonte:** Geist + Geist Mono (OFL, grátis; recomendação do taste-skill para UI de software). A Mono fica só para rótulos técnicos (divisor, data de vigência). Hoje a calculadora usa `system-ui`; trocar nas duas para manter a continuidade.
- **Números:** `tabular-nums` em tudo que é R$ ou %. Formatação pt-BR (`R$ 18.430`), com dados "orgânicos" nos exemplos (R$ 18.437, 47,2%) e nunca redondos de demo.
- **2 temas apenas:**
  - **"Sala de diretoria"** (escuro, para a tela): os tokens atuais da calculadora.
  - **"Relatório A4"** (claro, para impressão/PDF): canvas branco, tinta navy, o mesmo acento escurecido para contraste AA.
- Sem `#000000` puro; sem emoji na UI (ícones Phosphor/Lucide).

## 6. Os 4 momentos UAU, em ordem

1. **Count-up do R$/ano** no acento, em display 900 (Executive + Wise), em cerca de 1,2s, respeitando `prefers-reduced-motion`.
2. **Equivalência concreta** logo abaixo: "equivale a 1,2 mês do seu gasto atual com hora extra", a dor traduzida sem precisar de dado que o comprador não informou. "X salários/ano" só aparece se ele digitar o salário médio (ajuste da célula de UX).
3. **Waterfall que cresce** 220 → 210 → 200 com a data de vigência no eixo, a prova do rigor.
4. **Pareto com o setor campeão destacado** ("3 setores = 81% do impacto"), a ação imediata. É também o gancho natural do upsell: "quer ver **quem** dentro desses setores? → Diagnóstico".

## 7. O que NÃO fazer

- 4 personas, 4 skins, modo TV, white-label: corte já decidido no parecer.
- Linha de 3 cards iguais (o maior tell de template), gradientes neon, glow em botão.
- Vermelho para dizer "irregular" e qualquer selo de "conformidade".
- Gráfico sem tabela equivalente ou cor como único portador de significado.
- Copiar marca ou layout reconhecível dos sites acima: o que se copia é o princípio.

## 7.1 DECISÃO: os modelos que vamos usar (adendo 01/11, pasta `_referencias/Desing System`)

Dos 21 sites de `C:\Users\010754-eduardo\Documents\Eduardo\Inteligencia Artificial\_referencias\Desing System`, 4 têm dashboard real. A escolha combina esses modelos locais com os princípios da seção 2:

| Peça do produto | Modelo-base (local) | O que se usa dele | Combina com |
|---|---|---|---|
| **Kit — tela de resultado (tema escuro "Sala de diretoria")** | **Luminous** (`ai-social-automation.aura.build`) | Paleta `#050505` / `#0A0A0A` + **laranja `#f97316`** (é praticamente o acento âmbar que a calculadora já usa), cards `rounded-xl` com borda em gradiente sutil, `col-span-2` para o KPI-herói | ClickHouse (acento só no número), Linear (superfícies sem sombra) |
| **Kit — grade de métricas** | **Volta EV** (`volta-ev.aura.build`) | Estrutura de dashboard: grid 2/3/4 colunas com um tile grande + tiles menores, valor gigante com unidade pequena ao lado ("78 %"), rótulo em **Space Mono** | Wise (display pesado), Stripe (`tabular-nums`) |
| **Relatório A4 (tema claro)** | **GenLabs — Future Finance** (`genlabs.aura.build`) | Fundo branco/zinc `#fafafa`, laranja `#fb923c` e pêssego `#fed7aa` como acento sobre claro, tom de finanças | Revolut/Airtable (banda clara para tabela e impressão) |
| **Rótulos técnicos** (divisor, vigência, versão das regras) | **FutureUI Industrial** (`futureui.aura.build`) | Escala neutra 950→50 e Space Mono | Vercel (mono para labels) |
| **Página de vendas Kiwify / pricing** | **glass-pricing** | Só a **estrutura** (comparação de planos, destaque do plano central) | **Não** usar a paleta roxa (Lila ban): aplicar a paleta Luminous |

**Tipografia final:** **Bricolage Grotesque** (display, vem do Luminous) + **Inter** para texto de UI + **Space Mono** para números técnicos e rótulos. Fica registrada a divergência com a regra do taste-skill ("sem Inter"): Inter entra só no corpo, onde a legibilidade em pt-BR pesa mais que a originalidade, e o caráter vem da Bricolage. Todas são Google Fonts, licença OFL.

**Descartados da pasta:** glass-effect2, glass-green-effect, parallax-*, green-museum, lumina-video, flux-motion, canvas-visual, imagenation, oryzo, white-medical, wix-space (landing e efeitos 3D/parallax sem dashboard, caros e sem relação com o comprador de RH/DP); hu169yr e digital-architect (portfólio/curso).

**Cuidados:**
- Glow e borda em gradiente: no máximo **um** elemento com glow (o KPI-herói).
- `backdrop-blur` só fora da área impressa, porque blur não imprime e pesa em notebook corporativo.
- Contraste: o laranja `#f97316` sobre `#050505` passa AA para número grande. Sobre branco, no relatório, usar o tom escurecido (≥ 4,5:1).

## 8. Próximo passo

Cruzar este documento com a célula de **Efeito UAU** da agência (UX Architect + Whimsy Injector + Data Viz), que ainda está em execução. A spec final do painel junta os dois: jornada dos 5 minutos (dela) + linguagem visual (desta pesquisa).
