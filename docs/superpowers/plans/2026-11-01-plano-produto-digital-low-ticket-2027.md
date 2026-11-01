# 🚀 Plano Mestre 2026/2027: Transformação do `He.Painel` em Produto Digital Low-Ticket + Ecossistema High-Ticket

> ⛔ **SUPERADO EM 01/11/2026 — NÃO EXECUTAR ESTE PLANO.**
> Avaliação final da agência (8 avaliadores) resultou em **REPROVAR COMO ESTÁ**, por unanimidade. Motivo principal: o núcleo mínimo seguro custa 77–100h e havia ~60h disponíveis até a vigência da EC 141; e o "Detector de Violação 6x1" está juridicamente incorreto (EC 141 art. 7º §2º, art. 7º da transição e art. 8º).
> **Parecer:** `../specs/2026-11-01-parecer-final-produto-digital-ec141.md`
> **Rota de execução vigente:** `../specs/2026-11-01-cenario-c-diagnostico-pago-design.md`
> Mantido no repositório como registro das hipóteses testadas e das decisões D-01 a D-09.

> **Status do Brainstorming:** Validado via `brainstorming` + `multi-agent-brainstorming` (Parecer Oficial das Divisões da Agência: **APPROVED**).  
> **Data:** 01/11/2026  
> **Repositório-Base do Produto:** `horas_extras` (`He.Painel`)  
> **Repositório da Agência Utilizado:** `agency-agents-main`  

---

## 0. Governança do Brainstorming: Understanding Lock & Decision Log

### 0.1. Resumo do Entendimento Confirmado (Understanding Summary)
* **O que está sendo projetado:** A transformação do painel interno de Horas Extras (`He.Painel`) em um **Produto Digital "Plug & Play" de Entrada (Low-Ticket)** para venda em plataformas digitais (Kiwify, Hotmart, Gumroad), composto por:
  1. **Dashboard Executivo Standalone (Local-First / Sem Servidor)** com 7 camadas de inteligência gerencial e financeira;
  2. **Estrutura de Pastas Padrão (`Inbox -> Processamento -> Dashboard`)** que carrega dados automaticamente sem necessidade de Docker ou Active Directory;
  3. **Skill de Automação de Coleta e Higienização + Mapeador Visual Zero-Code** para importar relatórios brutos de qualquer sistema de ponto/ERP;
  4. **Manual Interativo de Implementação em 3 Minutos + Kit de Políticas/Cobrança**;
  5. **Ponte de Upsell Nativa** para vender a **Edição Enterprise** (o backend atual em `.NET 10 + Docker + Login AD/LDAPS + Auditoria`) e **Serviços de Integração via API/RPA** como High-Ticket.
* **Por que existe:** Criar um funil autoliquidável (*Self-Liquidating Funnel*) onde o produto Low-Ticket gera lucro imediato em escala e funciona como um "Cavalo de Troia" para colocar você dentro de empresas que pagam de **R$ 3.500 a R$ 15.000+** por personalização, automação via API e controle de acesso corporativo.
* **Público-Alvo Primário:** Analistas e Gestores de RH/DP, Controllers, Diretores Operacionais, Donos de PMEs (20 a 500 funcionários) e Consultores de RH / BPO Financeiro.

### 0.2. Registro Formal de Decisões (Decision Log)

| ID | Decisão Tomada | Alternativas Consideradas | Objeção da Agência (Review) | Resolução Final & Justificativa |
| :--- | :--- | :--- | :--- | :--- |
| **D-01** | **Arquitetura Híbrida "Zero-Code + AI Skill" (Local-First)** | (A) Exigir Docker/Server no Low-Ticket; (B) Empacotar `.exe` Electron pesado; (C) Depender 100% de CLI de IA. | `Reality Checker`: 80% dos compradores de RH não sabem usar terminal/Docker e antivírus corporativo bloqueia `.exe` desconhecido. | **Aprovada Opção 1:** HTML5/JS Local-First que lê `02_processados/dados_painel.js` automaticamente via `<script>` (zero erro de CORS em `file://`) + Drag & Drop visual na tela + Skill de IA para automação na pasta. |
| **D-02** | **Separação entre Coleta por Pasta (Low-Ticket) e Coleta por API (Upsell)** | Incluir conectores de API REST no pacote barato. | `Offer Strategist` & `DX Engineer`: APIs de ERP exigem token de TI e travam o onboarding do comprador barato. | **Aprovado:** No Low-Ticket o usuário joga o arquivo exportado na pasta `01_arquivos_brutos/`. A conexão direta via API/Webhook entra como **Serviço High-Ticket de Automação**. |
| **D-03** | **Simulador Financeiro (R$) em 3 Modos Progressivos** | Exigir coluna de salário nominal na planilha. | `Master Plan Architect`: Relatórios de ponto raramente trazem salário por sigilo de folha. | **Aprovado:** O painel calcula R$ mesmo sem salário na planilha usando: (1) Valor-Hora Médio Global (slider na tela), (2) Valor-Hora por Função, ou (3) Coluna opcional de Valor-Hora + encargos editáveis. |
| **D-04** | **Higienização Determinística com Reconciliação (`Zero Data Loss`)** | Pedir para um LLM reescrever a planilha inteira no chat. | `AI Data Remediation Engineer`: LLMs alucinam somas em tabelas grandes e vazam PII (nomes/matrículas) na nuvem. | **Aprovado:** A Skill gera/executa regras determinísticas locais e valida `Linhas_Origem == Linhas_Válidas + Linhas_Quarentena`, exibindo painel de inconsistências. |
| **D-05** | **Parametrização e Disclaimer no Radar Trabalhista CLT** | Alertas fixos acusando "Infração Legal". | `Legal Compliance Checker`: Acordos coletivos (CCT), escalas 12x36 e bancos de horas mudam os limites legais. | **Aprovado:** Limites editáveis na tela (padrão: >2h/dia, recorrência >5x/mês) com rodapé jurídico esclarecendo caráter gerencial e preventivo. |
| **D-06** | **Arquitetura UX/UI "4 Painéis em 1" no Mesmo HTML (`data-persona` + `data-theme`)** | (A) 1 único layout fixo; (B) Vários arquivos HTML duplicados na pasta. | `UX Architect`, `UI Designer` & `UI Finish-Gate Reviewer`: Arquivos separados duplicam código de cálculo; layout único falha no *First-Read Object* de cada cargo (CFO quer R$, RH quer CLT, Gestor quer operação). | **Aprovado:** Motor único HTML/CSS usando `CSS Grid Areas` por persona (**4 Visões: CFO, RH/CLT, Operacional e Modo TV**) + **4 Skins Visuais** (Dark, Light, Acessível CVD e Camaleão White-Label via `color-mix()`). |
| **D-07** | **Módulo de Adequação ao Fim da Escala 6x1 (Emenda Constitucional nº 141/2026)** | Manter apenas regras antigas de 44h semanais (divisor 220). | `Legal Compliance Checker` & `Trend Researcher`: A EC 141/2026 (promulgada em 16/10/2026) extingue a 6x1 como regra geral, exige **2 dias de descanso (5x2)** e reduz a jornada para **42h (Dez/2026)** e **40h (Dez/2027)** sem redução salarial. | **Aprovado:** Incluir **Detector de Violação 6x1** (colaboradores acionados >5 dias na semana sem 2 DSRs) e **Simulador do Choque do Divisor (`220 → 210 → 200`)** que mostra o encarecimento automático de +4,76% e +10% no valor da Hora Extra. |
| **D-08** | **Escudo Anti-Pirataria & Segurança Local em 4 Camadas (`Defense-in-Depth`)** | Entregar HTML/JS aberto sem chave de ativação nem proteção contra reembolso fraudulento. | `Security Architect` & `AppSec Engineer`: Sem controle de ativação e marca d'água, compradores pedem reembolso em 7 dias e continuam usando, ou compartilham o `.zip` em grupos de WhatsApp. | **Aprovado:** (1) Ativação via Webhook Kiwify/Hotmart + Cloudflare Worker Free (bloqueia reembolsos, limita a 2 PCs e gera Token `ECDSA` com cache offline de 30d); (2) Marca D'Água Forense com Nome/CPF do comprador (*Social DRM*); (3) Criptografia `AES-256-GCM` com PIN nos Mini-Painéis exportados; (4) Build ofuscado e *Anti-Tamper*. |
| **D-09** | **Camadas de Fronteira 2026/2027: Gatilho In-App por Porte, AEO/GEO (`llms.txt`), MCP Local e Tracking CAPI** | Depender apenas de tráfego tradicional e esperar que o comprador de R$ 97 peça consultoria por conta própria. | `Customer Success Manager`, `AI Citation Strategist`, `MCP Builder` & `Tracking Specialist`: Compradores grandes precisam de um gatilho contextual no momento do uso; buscas em 2027 acontecem no ChatGPT/Perplexity/Gemini; anúncios exigem CAPI. | **Aprovado:** (1) Gatilho automático no painel quando a planilha carregada tiver `>100 colaboradores` ou `>R$ 25k/mês` em HE; (2) `llms.txt` + `FAQPage Schema` sobre a EC 141/2026 na Calculadora Gratuita para ser citado por IAs; (3) Tooling compatível com MCP; (4) Rastreamento Server-Side (Meta CAPI + UTMs/`sck`). |

---

## 1. A Equipe de Elite Escalada (`agency-agents-main`)

| Divisão | Agente | Entregável Específico neste Projeto |
| :--- | :--- | :--- |
| **Engineering** | `Data Visualization Engineer` | Novos gráficos (Pareto 80/20, Intensidade per Capita, Comparativo Mês a Mês, Simulador R$) com leitura em 3s e paleta segura para daltônicos. |
| **Engineering** | `Frontend Developer` | Desacoplamento do SPA `painel.js` para rodar tanto *Standalone* (`file://`) quanto conectado ao backend `.NET 10`. |
| **Engineering** | `AI Data Remediation Engineer` | Motor de conversão da pasta `01_arquivos_brutos/` para `02_processados/` com auditoria de linhas válidas vs. quarentena. |
| **Engineering** | `Prompt Engineer` | Pacote da **Skill de Automação (`SKILL.md` + Prompts universais)** para Claude Code, Antigravity, Cursor e ChatGPT. |
| **Engineering** | `Technical Writer` | **Manual do Comprador** (HTML/PDF interativo) no padrão Divio: Quick Start de 3 min, Guias por ERP e Playbook de Reunião. |
| **Product** | `DX Engineer` | Experiência de "Dia Zero": Modo Demo pré-carregado, Mapeador De-Para de colunas e mensagens de erro humanas. |
| **Product** | `Behavioral Nudge Engine` | Card **"⚡ Top 3 Ações da Semana"** e gerador de cobranças prontas para WhatsApp/E-mail. |
| **Sales & Pricing** | `Offer & Lead Gen Strategist` & `Pricing Analyst` | Estrutura da *Grand Slam Offer*, precificação, Order Bumps, Upsell de Consultores e ponte High-Ticket. |
| **Marketing** | `Growth Hacker` | *Viral Loop* nos relatórios exportados + Calculadora Gratuita de Vazamento de Horas Extras (Lead Magnet). |
| **Testing & Legal** | `Reality Checker` & `Legal Compliance Checker` | Certificação visual multi-dispositivo, conformidade LGPD *Local-First* e termos de uso/licenciamento. |

---

## 2. Arquitetura do Pacote Entregável ("Kit Híbrido Zero-Code + AI Skill")

```text
📦 Kit_Inteligencia_Horas_Extras_Pro/
│
├── 🚀 Abrir_Painel_Executivo.html       <-- O Dashboard completo (abre direto no Chrome/Edge)
├── 📘 Manual_Interativo_3_Minutos.html  <-- Manual visual passo a passo + Playbook de Gestão
├── ⚡ Atualizar_Dados_da_Pasta.bat      <-- (Opcional) Clique duplo para converter planilha bruta sem abrir IA
│
├── 📂 01_arquivos_brutos/               <-- PASTA INBOX: onde o usuário solta o arquivo baixado do ERP/Ponto
│   ├── LEIA-ME_COMO_EXPORTAR.txt
│   └── exemplo_relatorio_ponto_bruto.xlsx
│
├── 📂 02_processados/                   <-- PASTA AUTO-LOAD: lida automaticamente pelo Painel ao abrir
│   ├── dados_painel.js                  <-- Payload JSONP/JS (carrega via <script> sem bloqueio de CORS!)
│   ├── competencia_anterior.js          <-- Para cálculo automático de variação Mês Atual vs. Mês Anterior
│   └── relatorio_qualidade_dados.json   <-- Auditoria de linhas válidas vs. quarentena
│
├── 📂 03_historico_competencias/        <-- Backups automáticos por mês (ex: 2026-10_Outubro.js)
├── 📂 04_exportacoes_gestores/          <-- Onde caem os PDFs e Mini-Painéis HTML recortados por área
│
└── 📂 05_skill_automacao_ia/            <-- A SKILL OFICIAL + CONECTORES DE IA
    ├── SKILL.md                         <-- Skill padrão para Antigravity / Claude Code / Cursor / Windsurf
    ├── PROMPT_UNIVERSAL_CHATGPT_CLAUDE.md <-- Para quem usa ChatGPT/Claude Web sem terminal
    ├── motor_conversao.ps1              <-- Script nativo Windows PowerShell (usado pelo .bat e pela Skill)
    └── perfis_erp/                      <-- Dicionários De-Para (TOTVS, Senior, Pontomais, Secullum, Ahgora)
```

---

## 3. As 7 Melhorias de Alto Valor no Dashboard

1. **Card "⚡ Top 3 Focos de Ação da Semana" (`Behavioral Nudge Engine`):** Destaque em linguagem natural da área mais crítica, recorrência e botão de cobrança imediata.
2. **Simulador de Impacto Financeiro em R$ (`Pricing Analyst`):** Cálculo de custo estimado (50%, 100%, DSR + encargos) com 3 modos (Valor-hora médio global, por função ou nominal) + Slider de Meta de Economia Anual.
3. **Radar de Conformidade Operacional & Limites CLT (`Legal Compliance Checker`):** Extrapolação diária (>2h/dia parametrizável), ranking de habitualidade/recorrência, concentração em domingos/feriados e disclaimer jurídico.
4. **Intensidade Per Capita & Curva de Pareto 80/20 (`Data Visualization Engineer`):** Alternador Volume Total vs. Horas por Colaborador e destaque das seções que geram 80% do volume em paleta CVD-safe.
5. **Comparativo Multi-Competência (`Mês Atual vs. Mês Anterior`):** Badges de variação percentual (`▲/▼ %`) nos KPIs e nos rankings de Diretoria, Gerência e Supervisão.
6. **Gerador de Cobrança & Recorte por Gestor em 1 Clique (`Growth Hacker`):** Texto formatado para WhatsApp/E-mail, Dossiê PDF A4 (`@media print`) e exportação de Mini-Painel HTML exclusivo da área do gestor com selo viral.
7. **Modo Apresentação Executiva + White-Label Instantâneo (`UX Architect`):** Upload de logo e nome da empresa do comprador, Modo TV/Reunião em tela cheia e Modo Demo "Dia Zero" pré-carregado.
8. **Motor UX/UI "4 Painéis em 1" no Mesmo HTML (`UX Architect` + `UI Designer` + `UI Finish-Gate Reviewer`):**
   - **4 Visões por Cargo (`data-persona`):** (1) *Visão Executivo/CFO* (foco em R$, Economia e Pareto), (2) *Visão Auditoria RH & Risco CLT* (foco em >2h/dia, recorrência e cobrança WhatsApp), (3) *Visão Operacional/Gestor* (drill-down completo e intensidade per capita), e (4) *Modo Sala de Reunião / TV*.
   - **4 Skins Visuais Instantâneas (`data-theme`):** (1) *Executive Dark*, (2) *Corporate Light (Print-Ready)*, (3) *High-Contrast CVD-Safe (Daltonismo Zero)*, e (4) *White-Label Camaleão* (deriva toda a paleta a partir de 1 cor da marca do cliente via `color-mix()`).
9. **Módulo Especial Fim da Escala 6x1 — Emenda Constitucional nº 141/2026 (`Legal Compliance Checker` + `Trend Researcher`):**
   - **Detector de Violação da Escala 5x2:** Identifica colaboradores acionados em 6 ou 7 dias na mesma semana (sem os 2 dias de descanso remunerado exigidos pela EC 141/2026).
   - **Simulador do Choque do Divisor (`220 → 210 → 200`):** Calcula o aumento automático de **+4,76% (Dez/2026 — 42h)** e **+10,0% (Dez/2027 — 40h)** no valor de cada Hora Extra por conta da irredutibilidade salarial.
10. **Escudo de Segurança Local & Anti-Pirataria em 4 Camadas (`Security Architect` + `AppSec Engineer`):**
    - **Camada 1:** Validador de Licença via Webhook Kiwify/Hotmart + Cloudflare Worker Free (bloqueia reembolsos, limita a 2 PCs e assina Token `ECDSA` com 30 dias de validade offline).
    - **Camada 2:** Marca D'Água Forense com Nome e CPF mascarado do comprador (*Social DRM*, removível apenas na Licença Consultor White-Label).
    - **Camada 3:** Criptografia `AES-256-GCM` (`Web Crypto API`) protegida por PIN nos Mini-Painéis HTML exportados para gestores.
    - **Camada 4:** Script de empacotamento (`build-dist.ps1`) com minificação, ofuscação e proteção *Anti-Tamper*.

---

## 4. Especificação da Skill de Automação e do Manual

* **Hierarquia Flexível (1 ou 2 Abas):** Aceita tanto planilhas simples de 1 aba (extraindo setores/líderes das próprias colunas) quanto o modelo corporativo de 2 abas (`EXTRAS` + `GESTORES POR SEÇÃO`).
* **Reconciliação Matemática (`Zero Data Loss`):** `Linhas_Brutas == Linhas_Válidas + Quarentena`, exibindo no painel quantas linhas foram higienizadas ou ignoradas (rodapés/totais).
* **Manual Interativo em 4 Partes (Divio):** (1) Quick Start em 3 minutos; (2) Receitas de exportação por ERP; (3) Como usar a Skill e a Pasta Padrão; (4) Playbook de Reunião Mensal + Gancho para Consultoria Enterprise.

---

## 5. Escada de Valor e Precificação 2026/2027

* **Isca Gratuita (Lead Magnet):** Calculadora Web de Vazamento Financeiro com Horas Extras (R$ 0 — captura leads e identifica porte da empresa).
* **Front-End (Low-Ticket):** Radar HE Pro™ Standalone + Pasta Padrão + Skill de IA + Manual (**R$ 97 a R$ 147**).
* **Order Bump #1:** Kit Blindagem & Cobrança Executiva (Comunicados LGPD + Políticas + 12 Scripts) (**+ R$ 37**).
* **Order Bump #2:** Pack de Conectores & Prompts para 10 ERPs de Ponto (**+ R$ 47**).
* **Upsell Pós-Compra:** Licença Consultor / BPO White-Label Multi-CNPJ (**+ R$ 297**).
* **Back-End High-Ticket:** Implantação Corporativa `He.App` (.NET 10 + Docker + Login AD/LDAPS + Auditoria + Conector API ERP) (**R$ 3.500 a R$ 15.000+**).
* **As 4 Camadas de Fronteira 2026/2027 (Auditoria Final da Agência):**
  1. **Gatilho Inteligente In-App por Porte (`Customer Success Manager`):** Quando a planilha carregada tem `>= 100 colaboradores` ou `>= R$ 25k/mês` em HE, o painel exibe convite contextual VIP para implantação Enterprise.
  2. **Descoberta Orgânica por IA — AEO/GEO (`AI Citation Strategist`):** `llms.txt` + `Schema.org (FAQPage/SoftwareApplication)` na Calculadora Gratuita focados na EC 141/2026 (Fim da Escala 6x1) para citação no ChatGPT, Perplexity, Claude e Gemini.
  3. **Compatibilidade MCP (`MCP Builder`):** Suporte para consulta conversacional sobre os dados processados na pasta padrão.
  4. **Atribuição & Tracking Server-Side (`Tracking Specialist`):** Propagação automática de `UTMs`/`fbclid`/`gclid` até o `sck` da Kiwify/Hotmart + estrutura pronta para Meta CAPI.

---

## 6. Roadmap de Implementação (4 Sprints)

* **Sprint 1:** Desacoplamento Standalone (`file://` + Server), Auto-Load da Pasta Padrão (`02_processados/dados_painel.js`), Modo Demo e Importador Visual Drag & Drop (1 ou 2 abas).
* **Sprint 2:** Implementação dos 7 Módulos de Inteligência no Dashboard (Simulador R$, Radar CLT, Per Capita/Pareto, Comparativo Mensal, Gerador WhatsApp/PDF/Mini-HTML e White-Label/Modo Reunião).
* **Sprint 3:** Construção da `SKILL.md`, `PROMPT_UNIVERSAL.md`, `motor_conversao.ps1`/`Atualizar_Dados_da_Pasta.bat` e `Manual_Interativo_3_Minutos.html`.
* **Sprint 4:** Construção da Calculadora Gratuita (Lead Magnet), Copy da Página de Vendas e Certificação de Qualidade (`Reality Checker`).

