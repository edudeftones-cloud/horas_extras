# Semana 1 do Cenário C — Calculadora do Choque 5x2 (plano de implementação)

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Publicar uma calculadora pública que mostra, a partir de 3 números, quanto a hora extra da empresa encarece com a EC 141/2026, e captura o contato de quem calcular.

**Architecture:** Projeto Astro novo e independente (`_PROJETOS/calculadora-ec141`), com a camada de servidor copiada de `site_eduardo-impl` (leitura de JSON com limite, checagem de origem, falha fechada). As regras da EC 141 são **dado versionado**, não código espalhado. O navegador coleta e exibe; **todo cálculo é feito e conferido no servidor**. Nenhum dado pessoal de funcionário entra no sistema — só 3 agregados e o contato de quem pede.

**Tech Stack:** Node 22+, Astro 7, Preact 10, Tailwind 4 (via `@tailwindcss/vite`), Zod 4, Vitest 5, Playwright, Resend (captura de lead), adaptador Vercel.

**Raiz do projeto novo (NOVO_PROJ):** `C:\Users\010754-eduardo\Documents\Eduardo\Inteligencia Artificial\_PROJETOS\calculadora-ec141`
**Raiz da base a copiar (BASE):** `C:\Users\010754-eduardo\Documents\Eduardo\Inteligencia Artificial\_PROJETOS\site_eduardo-impl`

**Spec:** `../specs/2026-11-01-cenario-c-diagnostico-pago-design.md`
**Orçamento:** ~10h até 08/11/2026. Tarefas 1–6 ≈ 7h (código). Tarefas 7–8 ≈ 2,5h (sem código). **Sem folga** — se a Tarefa 4 estourar, corte o gráfico antes de cortar teste.

## Global Constraints

- Node `>=22`. Todo comando roda na raiz de NOVO_PROJ.
- Idioma de todo identificador, texto e commit: **português do Brasil**.
- **Vocabulário proibido em qualquer texto visível ao usuário:** `violação`, `infração`, `irregular`, `ilegal`, `conformidade`, `adequação à EC 141`, `multa`, `autuação`. A calculadora é **gerencial e financeira**, não jurídica. Há um teste que garante isso (Tarefa 2, Passo 9).
- Toda regra derivada da EC 141 carrega **fonte e `versao`** no mesmo objeto. Mudou valor, muda `versao`.
- Datas de vigência, exatas: **Fase 1 em 16/12/2026** (teto de 42h) e **Fase 2 em 16/12/2027** (teto de 40h). Base: EC 141 de 16/10/2026, publicada no DOU em edição extra no mesmo dia; prazo de 2 meses encerra em 15/12/2026; vigência no dia seguinte (LC 95/1998, art. 8º, §1º).
- **O aumento da Fase 2 é cumulativo contra o divisor original, nunca somado ao da Fase 1.** Para 44h: Fase 1 = +4,76%, Fase 2 = +10,0% (não +14,76%).
- **Art. 4º da EC 141:** jornada já ≤ 40h não sofre redução. Nesses casos o choque é **zero**.
- **O navegador nunca é fonte de verdade do cálculo.** O resultado exibido vem sempre da resposta do servidor.
- **Nenhum dado pessoal de funcionário** é aceito, transmitido ou armazenado. As entradas são 3 agregados.
- Nada de segredo em arquivo versionado. Chaves só em variável de ambiente.

---

### Task 1: Scaffold do projeto e camada de servidor

**Files:**
- Create: `NOVO_PROJ/package.json`
- Create: `NOVO_PROJ/astro.config.mjs`
- Create: `NOVO_PROJ/tsconfig.json`
- Create: `NOVO_PROJ/vitest.config.ts`
- Create: `NOVO_PROJ/.gitignore`
- Create: `NOVO_PROJ/src/styles/global.css`
- Copy: `BASE/src/server/http.ts` → `NOVO_PROJ/src/server/http.ts`
- Copy: `BASE/src/server/http.test.ts` → `NOVO_PROJ/src/server/http.test.ts`

**Interfaces:**
- Consumes: nada (primeira tarefa).
- Produces: `src/server/http.ts` exportando `RespostaHttp { status: number; corpo: unknown; cabecalhos?: Record<string,string> }`, `LIMITE_CORPO: number`, `lerJson(request, limite?): Promise<{ok:true;dado:unknown}|{ok:false;resposta:RespostaHttp}>`, `origemPermitida(request, siteUrl): boolean`, `paraResponse(r): Response`, `protegido(fn): Promise<RespostaHttp>`.

- [ ] **Step 1: Criar o diretório e inicializar o git**

```bash
mkdir -p "C:/Users/010754-eduardo/Documents/Eduardo/Inteligencia Artificial/_PROJETOS/calculadora-ec141"
cd "C:/Users/010754-eduardo/Documents/Eduardo/Inteligencia Artificial/_PROJETOS/calculadora-ec141"
git init
```

- [ ] **Step 2: Escrever `package.json`**

```json
{
  "name": "calculadora-ec141",
  "type": "module",
  "private": true,
  "engines": { "node": ">=22" },
  "scripts": {
    "dev": "astro dev",
    "build": "astro check && astro build",
    "preview": "astro preview",
    "test": "vitest run",
    "test:e2e": "playwright test"
  },
  "dependencies": {
    "@astrojs/node": "^11.1.7",
    "@astrojs/preact": "^6.0.6",
    "@astrojs/vercel": "^11.0.13",
    "@tailwindcss/vite": "^4.3.3",
    "astro": "^7.3.8",
    "preact": "^10.29.8",
    "resend": "^6.32.1",
    "tailwindcss": "^4.3.3",
    "zod": "^4.6.5"
  },
  "devDependencies": {
    "@astrojs/check": "^0.9.10",
    "@playwright/test": "^1.64.0",
    "@testing-library/preact": "^3.2.4",
    "jsdom": "^30.1.2",
    "typescript": "^6.0.3",
    "vitest": "^5.0.3"
  }
}
```

- [ ] **Step 3: Escrever `astro.config.mjs`**

A rota de API precisa rodar no servidor, então `output` é `"server"` com pré-renderização por página (as páginas estáticas declaram `prerender = true`).

```js
// @ts-check
import { defineConfig, envField } from "astro/config";
import preact from "@astrojs/preact";
import vercel from "@astrojs/vercel";
import node from "@astrojs/node";
import tailwindcss from "@tailwindcss/vite";

// E2E=1 só nos testes ponta a ponta: o adaptador Node permite `astro preview`.
const e2e = process.env.E2E === "1";

export default defineConfig({
  site: process.env.SITE_URL ?? "http://localhost:4321",
  output: "server",
  adapter: e2e ? node({ mode: "standalone" }) : vercel(),
  integrations: [preact()],
  vite: { plugins: [tailwindcss()] },
  env: {
    schema: {
      SITE_URL: envField.string({ context: "server", access: "public", default: "http://localhost:4321" }),
      RESEND_API_KEY: envField.string({ context: "server", access: "secret", optional: true }),
      LEAD_EMAIL_PARA: envField.string({ context: "server", access: "secret", optional: true }),
      LEAD_EMAIL_DE: envField.string({ context: "server", access: "secret", optional: true }),
    },
  },
});
```

- [ ] **Step 4: Escrever `tsconfig.json`**

```json
{
  "extends": "astro/tsconfigs/strict",
  "include": [".astro/types.d.ts", "**/*"],
  "exclude": ["dist"],
  "compilerOptions": {
    "jsx": "react-jsx",
    "jsxImportSource": "preact",
    "strict": true
  }
}
```

- [ ] **Step 5: Escrever `vitest.config.ts`**

```ts
import { defineConfig } from "vitest/config";

export default defineConfig({
  test: {
    include: ["src/**/*.test.{ts,tsx}"],
    environment: "node",
  },
  oxc: { jsx: { runtime: "automatic", importSource: "preact" } },
});
```

- [ ] **Step 6: Escrever `.gitignore`**

```text
node_modules/
dist/
.astro/
.vercel/
test-results/
playwright-report/
.env
.env.*
!.env.example
```

- [ ] **Step 7: Escrever `src/styles/global.css`**

```css
@import "tailwindcss";

@theme {
  --color-fundo: oklch(0.17 0.012 265);
  --color-superficie: oklch(0.23 0.014 265);
  --color-borda: oklch(0.33 0.016 265);
  --color-texto: oklch(0.96 0.004 265);
  --color-texto-fraco: oklch(0.74 0.012 265);
  --color-acento: oklch(0.72 0.17 48);
}

html { color-scheme: dark; }

body {
  background-color: var(--color-fundo);
  color: var(--color-texto);
  font-family: ui-sans-serif, system-ui, sans-serif;
}
```

- [ ] **Step 8: Copiar a camada de servidor da base, com os testes**

```bash
cd "C:/Users/010754-eduardo/Documents/Eduardo/Inteligencia Artificial/_PROJETOS/calculadora-ec141"
mkdir -p src/server
cp "../site_eduardo-impl/src/server/http.ts" src/server/http.ts
cp "../site_eduardo-impl/src/server/http.test.ts" src/server/http.test.ts
```

- [ ] **Step 9: Instalar dependências e rodar os testes copiados**

Run: `npm install && npm test`
Expected: PASS — só os testes de `src/server/http.test.ts`. Se algum falhar, é porque o arquivo copiado importa algo que não veio; copie a dependência faltante do mesmo diretório `BASE/src/server/` e rode de novo.

- [ ] **Step 10: Commit**

```bash
git add -A
git commit -m "chore: scaffold do projeto e camada de servidor reaproveitada"
```

---

### Task 2: Núcleo de cálculo do choque do divisor

O coração do produto. É aritmética pura, sem I/O, sem framework — e é onde um erro vira número errado em público.

**Files:**
- Create: `NOVO_PROJ/src/choque/tipos.ts`
- Create: `NOVO_PROJ/src/choque/regras.ts`
- Create: `NOVO_PROJ/src/choque/calculo.ts`
- Create: `NOVO_PROJ/src/choque/calculo.test.ts`
- Create: `NOVO_PROJ/src/choque/texto.ts`
- Create: `NOVO_PROJ/src/choque/texto.test.ts`

**Interfaces:**
- Consumes: nada da Tarefa 1.
- Produces:
  - `tipos.ts`: `EntradaChoque { jornadaSemanalAtual: number; massaMensalHeReais: number; colaboradores: number }`; `FaseChoque { id: string; rotulo: string; jornadaSemanal: number; divisor: number; aumentoValorHora: number; custoMensalAdicional: number; custoAnualAdicional: number }`; `ResultadoChoque { versaoRegras: string; divisorAtual: number; isentoArt4: boolean; fases: FaseChoque[] }`
  - `regras.ts`: `REGRAS` (objeto `as const`).
  - `calculo.ts`: `calcularChoque(entrada: EntradaChoque): ResultadoChoque`; `divisorDe(jornadaSemanal: number): number`; `class EntradaInvalidaError extends Error`.
  - `texto.ts`: `TEXTOS` (objeto `as const`) e `VOCABULARIO_PROIBIDO: readonly string[]`.

- [ ] **Step 1: Escrever `src/choque/tipos.ts`**

```ts
/** As 3 entradas da calculadora. Nenhuma identifica pessoa. */
export interface EntradaChoque {
  /** Jornada semanal contratual atual, em horas. Ex.: 44. */
  jornadaSemanalAtual: number;
  /** Quanto a empresa gasta por mês em hora extra, em reais. */
  massaMensalHeReais: number;
  /** Quantidade de colaboradores. Usado para qualificar o lead, não para o cálculo. */
  colaboradores: number;
}

export interface FaseChoque {
  id: string;
  /** Rótulo com a data de vigência, pronto para a tela. */
  rotulo: string;
  /** Jornada semanal depois do teto desta fase. */
  jornadaSemanal: number;
  /** Divisor mensal correspondente (jornada semanal x 5). */
  divisor: number;
  /** Fração, não porcentagem. 0.047619... = +4,76%. Cumulativo contra o divisor atual. */
  aumentoValorHora: number;
  custoMensalAdicional: number;
  custoAnualAdicional: number;
}

export interface ResultadoChoque {
  versaoRegras: string;
  divisorAtual: number;
  /** EC 141, art. 4º: jornada já <= 40h não sofre redução. Aqui o choque é zero. */
  isentoArt4: boolean;
  fases: FaseChoque[];
}
```

- [ ] **Step 2: Escrever `src/choque/regras.ts`**

```ts
/**
 * Regras derivadas da Emenda Constitucional nº 141, de 16/10/2026.
 * Fonte: planalto.gov.br/ccivil_03/constituicao/emendas/emc/emc141.htm
 * Publicada no DOU em edição extra em 16/10/2026.
 *
 * Datas de vigência: o prazo de 2 meses do art. 6º, I encerra em 15/12/2026 e a norma
 * vigora no dia seguinte (LC 95/1998, art. 8º, §1º) => 16/12/2026. O art. 6º, II vale
 * um ano depois => 16/12/2027.
 *
 * Mudou qualquer valor aqui? Troque `versao`.
 */
export const REGRAS = {
  versao: "ec141-2026-11-01",
  /** Teto da CF antes da EC 141. Entrada acima disso é inválida. */
  jornadaMaximaAnterior: 44,
  /** Art. 4º: jornadas já neste patamar ou abaixo não sofrem redução. */
  isencaoArt4: 40,
  /** Art. 6º: redução em duas fases. */
  fases: [
    { id: "fase1", rotulo: "A partir de 16/12/2026", tetoSemanal: 42 },
    { id: "fase2", rotulo: "A partir de 16/12/2027", tetoSemanal: 40 },
  ],
} as const;

/** Multiplicador do divisor mensal: 44h/semana => divisor 220. */
export const SEMANAS_DO_DIVISOR = 5;
```

- [ ] **Step 3: Escrever o teste que falha, com os casos de ouro**

```ts
import { describe, expect, it } from "vitest";
import { calcularChoque, divisorDe, EntradaInvalidaError } from "./calculo";
import { REGRAS } from "./regras";

const base = { massaMensalHeReais: 25_000, colaboradores: 120 };

describe("divisorDe", () => {
  it("converte jornada semanal em divisor mensal", () => {
    expect(divisorDe(44)).toBe(220);
    expect(divisorDe(42)).toBe(210);
    expect(divisorDe(40)).toBe(200);
  });
});

describe("calcularChoque", () => {
  it("para 44h, a fase 2 é cumulativa contra 220 e não a soma das duas fases", () => {
    const r = calcularChoque({ ...base, jornadaSemanalAtual: 44 });
    expect(r.divisorAtual).toBe(220);
    expect(r.isentoArt4).toBe(false);

    const [f1, f2] = r.fases;
    expect(f1.divisor).toBe(210);
    expect(f1.aumentoValorHora).toBeCloseTo(0.047619, 6);
    expect(f1.custoMensalAdicional).toBeCloseTo(1190.476190, 6);
    expect(f1.custoAnualAdicional).toBeCloseTo(14285.714286, 6);

    expect(f2.divisor).toBe(200);
    expect(f2.aumentoValorHora).toBeCloseTo(0.1, 10);
    expect(f2.custoMensalAdicional).toBeCloseTo(2500, 10);

    // A armadilha que este teste existe para impedir:
    expect(f2.aumentoValorHora).not.toBeCloseTo(f1.aumentoValorHora + 0.1, 6);
  });

  it("isenta quem já está em 40h (art. 4º): choque zero nas duas fases", () => {
    const r = calcularChoque({ ...base, jornadaSemanalAtual: 40 });
    expect(r.isentoArt4).toBe(true);
    expect(r.divisorAtual).toBe(200);
    for (const f of r.fases) {
      expect(f.jornadaSemanal).toBe(40);
      expect(f.aumentoValorHora).toBe(0);
      expect(f.custoMensalAdicional).toBe(0);
      expect(f.custoAnualAdicional).toBe(0);
    }
  });

  it("para quem já está em 42h, a fase 1 não muda nada e a fase 2 sobe 5%", () => {
    const r = calcularChoque({ ...base, jornadaSemanalAtual: 42 });
    expect(r.isentoArt4).toBe(false);
    expect(r.fases[0].aumentoValorHora).toBe(0);
    expect(r.fases[1].aumentoValorHora).toBeCloseTo(0.05, 10);
  });

  it("trata jornada intermediária de 43h pelo teto, não pelo degrau de 44h", () => {
    const r = calcularChoque({ ...base, jornadaSemanalAtual: 43 });
    expect(r.divisorAtual).toBe(215);
    expect(r.fases[0].jornadaSemanal).toBe(42);
    expect(r.fases[0].aumentoValorHora).toBeCloseTo(215 / 210 - 1, 10);
    expect(r.fases[1].aumentoValorHora).toBeCloseTo(0.075, 10);
  });

  it("com massa de HE zero, o aumento percentual existe mas o custo é zero", () => {
    const r = calcularChoque({ ...base, massaMensalHeReais: 0, jornadaSemanalAtual: 44 });
    expect(r.fases[1].aumentoValorHora).toBeCloseTo(0.1, 10);
    expect(r.fases[1].custoMensalAdicional).toBe(0);
  });

  it("carimba a versão das regras no resultado", () => {
    const r = calcularChoque({ ...base, jornadaSemanalAtual: 44 });
    expect(r.versaoRegras).toBe(REGRAS.versao);
  });

  it.each([45, 0, -1, Number.NaN, Number.POSITIVE_INFINITY])("recusa jornada inválida: %s", (j) => {
    expect(() => calcularChoque({ ...base, jornadaSemanalAtual: j })).toThrow(EntradaInvalidaError);
  });

  it.each([-1, Number.NaN])("recusa massa de HE inválida: %s", (m) => {
    expect(() => calcularChoque({ ...base, massaMensalHeReais: m, jornadaSemanalAtual: 44 })).toThrow(
      EntradaInvalidaError,
    );
  });
});
```

- [ ] **Step 4: Rodar o teste e confirmar que falha**

Run: `npm test -- src/choque/calculo.test.ts`
Expected: FAIL — `Failed to resolve import "./calculo"`.

- [ ] **Step 5: Escrever `src/choque/calculo.ts`**

```ts
import { REGRAS, SEMANAS_DO_DIVISOR } from "./regras";
import type { EntradaChoque, FaseChoque, ResultadoChoque } from "./tipos";

export class EntradaInvalidaError extends Error {
  constructor(public readonly campo: string) {
    super(`entrada inválida: ${campo}`);
    this.name = "EntradaInvalidaError";
  }
}

export function divisorDe(jornadaSemanal: number): number {
  return jornadaSemanal * SEMANAS_DO_DIVISOR;
}

export function calcularChoque(entrada: EntradaChoque): ResultadoChoque {
  const { jornadaSemanalAtual, massaMensalHeReais } = entrada;

  if (
    !Number.isFinite(jornadaSemanalAtual) ||
    jornadaSemanalAtual <= 0 ||
    jornadaSemanalAtual > REGRAS.jornadaMaximaAnterior
  ) {
    throw new EntradaInvalidaError("jornadaSemanalAtual");
  }
  if (!Number.isFinite(massaMensalHeReais) || massaMensalHeReais < 0) {
    throw new EntradaInvalidaError("massaMensalHeReais");
  }

  const divisorAtual = divisorDe(jornadaSemanalAtual);

  const fases: FaseChoque[] = REGRAS.fases.map((fase) => {
    // O teto da fase só reduz quem está acima dele. Quem já está abaixo não muda (art. 4º).
    const jornadaSemanal = Math.min(jornadaSemanalAtual, fase.tetoSemanal);
    const divisor = divisorDe(jornadaSemanal);
    // Cumulativo contra o divisor ATUAL, nunca encadeado fase a fase.
    const aumentoValorHora = divisorAtual / divisor - 1;
    const custoMensalAdicional = massaMensalHeReais * aumentoValorHora;
    return {
      id: fase.id,
      rotulo: fase.rotulo,
      jornadaSemanal,
      divisor,
      aumentoValorHora,
      custoMensalAdicional,
      custoAnualAdicional: custoMensalAdicional * 12,
    };
  });

  return {
    versaoRegras: REGRAS.versao,
    divisorAtual,
    isentoArt4: jornadaSemanalAtual <= REGRAS.isencaoArt4,
    fases,
  };
}
```

- [ ] **Step 6: Rodar o teste e confirmar que passa**

Run: `npm test -- src/choque/calculo.test.ts`
Expected: PASS — 13 testes.

- [ ] **Step 7: Commit**

```bash
git add src/choque
git commit -m "feat(choque): núcleo de cálculo do divisor com casos de ouro da EC 141"
```

- [ ] **Step 8: Escrever `src/choque/texto.ts`**

Todo texto visível fica num módulo só, para que o teste de vocabulário consiga varrer tudo de uma vez.

```ts
export const TEXTOS = {
  titulo: "Quanto sua hora extra vai encarecer",
  descricao:
    "Calcule, em reais, o efeito da nova jornada semanal sobre o custo da sua hora extra. Três números, resultado na tela.",
  chamada: "Calcular",
  recalcular: "Calcular de novo",
  erroCalculo: "Não consegui calcular agora. Confira os números e tente de novo.",
  rotulos: {
    jornada: "Jornada semanal atual (horas)",
    massa: "Gasto mensal com hora extra (R$)",
    colaboradores: "Número de colaboradores",
    nome: "Seu nome",
    email: "Seu e-mail",
    empresa: "Empresa",
  },
  dicas: {
    jornada: "A jornada contratual, não a praticada. Em geral 44.",
    massa: "O valor que aparece na folha do último mês. Aproximado serve.",
  },
  resultado: {
    tituloIsento: "Sua jornada já está em 40 horas ou menos",
    corpoIsento:
      "Nesse caso não há redução de jornada a aplicar, e o valor da sua hora extra não muda por causa dela.",
    tituloComChoque: "O valor da sua hora extra sobe automaticamente",
    corpoComChoque:
      "O salário não pode cair quando a jornada diminui. Menos horas no mês com o mesmo salário significa um valor-hora maior, e a hora extra é calculada sobre ele.",
    divisorAtual: "Divisor atual",
    porMes: "por mês",
    porAno: "por ano",
  },
  captura: {
    titulo: "Quer o cálculo sobre os seus dados reais?",
    corpo:
      "Esta conta usa médias. Com o relatório de ponto do último mês é possível ver onde a hora extra se concentra e quais áreas respondem pela maior parte dela.",
    chamada: "Quero falar sobre um diagnóstico",
    enviado: "Recebido. Respondo no seu e-mail.",
    erro: "Não consegui registrar seu contato agora. Tente de novo em alguns minutos.",
  },
  rodape: {
    natureza:
      "Documento de natureza gerencial e financeira. Não é parecer jurídico nem contábil.",
    regimes:
      "Regimes especiais, acordos e convenções coletivas e as exclusões previstas na própria emenda exigem análise profissional específica.",
    fonte:
      "Base: Emenda Constitucional nº 141, de 16 de outubro de 2026, arts. 4º e 6º. Vigência da primeira fase em 16/12/2026 e da segunda em 16/12/2027.",
    privacidade: "Privacidade",
    avisoDados: "Não envie planilhas nem dados de funcionários nesta página.",
  },
} as const;

/**
 * Termos que afirmam ilicitude ou conformidade legal. Proibidos porque não há parecer
 * jurídico por trás deste produto. Ver spec 2026-11-01, seção 3.2.
 */
export const VOCABULARIO_PROIBIDO: readonly string[] = [
  "violação",
  "violacao",
  "infração",
  "infracao",
  "irregular",
  "ilegal",
  "conformidade",
  "adequação à EC",
  "adequacao a EC",
  "multa",
  "autuação",
  "autuacao",
];
```

- [ ] **Step 9: Escrever o teste de vocabulário e rodá-lo**

```ts
import { describe, expect, it } from "vitest";
import { TEXTOS, VOCABULARIO_PROIBIDO } from "./texto";

function todasAsFrases(valor: unknown): string[] {
  if (typeof valor === "string") return [valor];
  if (valor !== null && typeof valor === "object") {
    return Object.values(valor).flatMap(todasAsFrases);
  }
  return [];
}

describe("vocabulário dos textos", () => {
  const frases = todasAsFrases(TEXTOS);

  it("coletou todas as frases do módulo", () => {
    expect(frases.length).toBeGreaterThan(20);
  });

  it.each(VOCABULARIO_PROIBIDO)("não usa o termo proibido %s", (termo) => {
    const achados = frases.filter((f) => f.toLowerCase().includes(termo.toLowerCase()));
    expect(achados).toEqual([]);
  });

  it("declara a natureza gerencial e a fonte da regra", () => {
    expect(TEXTOS.rodape.natureza).toMatch(/não é parecer jurídico/i);
    expect(TEXTOS.rodape.fonte).toMatch(/141/);
    expect(TEXTOS.rodape.fonte).toMatch(/16\/12\/2026/);
  });
});
```

Run: `npm test -- src/choque/texto.test.ts`
Expected: PASS.

- [ ] **Step 10: Commit**

```bash
git add src/choque/texto.ts src/choque/texto.test.ts
git commit -m "feat(choque): textos da calculadora com teste de vocabulário proibido"
```

---

### Task 3: Validação e rota de API com recálculo no servidor

**Files:**
- Create: `NOVO_PROJ/src/server/validacao.ts`
- Create: `NOVO_PROJ/src/server/calcularChoque.ts`
- Create: `NOVO_PROJ/src/server/calcularChoque.test.ts`
- Create: `NOVO_PROJ/src/pages/api/choque.ts`

**Interfaces:**
- Consumes: `calcularChoque`, `EntradaInvalidaError` (Tarefa 2); `RespostaHttp`, `lerJson`, `origemPermitida`, `paraResponse`, `protegido` (Tarefa 1).
- Produces: `esquemaChoque` (Zod); `criarCalcularChoqueHttp(deps?: { aoCalcular?: (r: ResultadoChoque) => Promise<void> }): (corpo: unknown) => Promise<RespostaHttp>`; rota `POST /api/choque` devolvendo `{ resultado: ResultadoChoque }` com status 200.

- [ ] **Step 1: Escrever `src/server/validacao.ts`**

```ts
import { z } from "zod";

/** Limites generosos mas finitos: barram abuso sem recusar empresa grande de verdade. */
export const esquemaChoque = z.strictObject({
  jornadaSemanalAtual: z.number().positive().max(44),
  massaMensalHeReais: z.number().nonnegative().max(100_000_000),
  colaboradores: z.number().int().positive().max(1_000_000),
});
```

- [ ] **Step 2: Escrever o teste que falha**

```ts
import { describe, expect, it } from "vitest";
import { criarCalcularChoqueHttp } from "./calcularChoque";

const valido = { jornadaSemanalAtual: 44, massaMensalHeReais: 25_000, colaboradores: 120 };

describe("criarCalcularChoqueHttp", () => {
  it("devolve 200 e o resultado para corpo válido", async () => {
    const calcular = criarCalcularChoqueHttp();
    const r = await calcular(valido);
    expect(r.status).toBe(200);
    const corpo = r.corpo as { resultado: { fases: { aumentoValorHora: number }[] } };
    expect(corpo.resultado.fases[1].aumentoValorHora).toBeCloseTo(0.1, 10);
  });

  it("devolve 400 para campo faltando", async () => {
    const calcular = criarCalcularChoqueHttp();
    const r = await calcular({ jornadaSemanalAtual: 44 });
    expect(r.status).toBe(400);
    expect(r.corpo).toEqual({ erro: "dados_invalidos" });
  });

  it("devolve 400 para campo extra, sem silenciar", async () => {
    const calcular = criarCalcularChoqueHttp();
    const r = await calcular({ ...valido, cpf: "000" });
    expect(r.status).toBe(400);
  });

  it("devolve 400 para jornada acima de 44", async () => {
    const calcular = criarCalcularChoqueHttp();
    const r = await calcular({ ...valido, jornadaSemanalAtual: 48 });
    expect(r.status).toBe(400);
  });

  it("chama o observador com o resultado, e falha dele não derruba a resposta", async () => {
    const vistos: number[] = [];
    const calcular = criarCalcularChoqueHttp({
      aoCalcular: async (r) => {
        vistos.push(r.divisorAtual);
        throw new Error("falha de medição");
      },
    });
    const r = await calcular(valido);
    expect(r.status).toBe(200);
    expect(vistos).toEqual([220]);
  });
});
```

- [ ] **Step 3: Rodar e confirmar que falha**

Run: `npm test -- src/server/calcularChoque.test.ts`
Expected: FAIL — `Failed to resolve import "./calcularChoque"`.

- [ ] **Step 4: Escrever `src/server/calcularChoque.ts`**

```ts
import { calcularChoque, EntradaInvalidaError } from "../choque/calculo";
import type { ResultadoChoque } from "../choque/tipos";
import type { RespostaHttp } from "./http";
import { esquemaChoque } from "./validacao";

export interface DepsChoque {
  /** Medição agregada. Opcional: sem ela o cálculo funciona igual. */
  aoCalcular?: (resultado: ResultadoChoque) => Promise<void>;
}

export function criarCalcularChoqueHttp(deps: DepsChoque = {}) {
  return async (corpo: unknown): Promise<RespostaHttp> => {
    const lido = esquemaChoque.safeParse(corpo);
    if (!lido.success) return { status: 400, corpo: { erro: "dados_invalidos" } };

    let resultado: ResultadoChoque;
    try {
      resultado = calcularChoque(lido.data);
    } catch (e) {
      if (e instanceof EntradaInvalidaError) return { status: 400, corpo: { erro: "dados_invalidos" } };
      throw e;
    }

    try {
      await deps.aoCalcular?.(resultado);
    } catch {
      /* medir nunca derruba o resultado */
    }

    return { status: 200, corpo: { resultado } };
  };
}
```

- [ ] **Step 5: Rodar e confirmar que passa**

Run: `npm test -- src/server/calcularChoque.test.ts`
Expected: PASS — 5 testes.

- [ ] **Step 6: Escrever a rota `src/pages/api/choque.ts`**

```ts
import type { APIRoute } from "astro";
import { SITE_URL } from "astro:env/server";
import { criarCalcularChoqueHttp } from "../../server/calcularChoque";
import { lerJson, origemPermitida, paraResponse, protegido } from "../../server/http";

export const prerender = false;

const calcular = criarCalcularChoqueHttp();

export const POST: APIRoute = async ({ request }) =>
  paraResponse(
    await protegido(async () => {
      if (!origemPermitida(request, SITE_URL)) return { status: 403, corpo: { erro: "origem" } };
      const lido = await lerJson(request);
      if (!lido.ok) return lido.resposta;
      return calcular(lido.dado);
    }),
  );
```

- [ ] **Step 7: Rodar a suíte inteira**

Run: `npm test`
Expected: PASS — testes de `http`, `calculo`, `texto` e `calcularChoque`.

- [ ] **Step 8: Commit**

```bash
git add src/server src/pages/api
git commit -m "feat(api): rota de cálculo com validação Zod e recálculo no servidor"
```

---

### Task 4: Interface da calculadora

**Files:**
- Create: `NOVO_PROJ/src/choque/ui/formatar.ts`
- Create: `NOVO_PROJ/src/choque/ui/formatar.test.ts`
- Create: `NOVO_PROJ/src/choque/ui/api.ts`
- Create: `NOVO_PROJ/src/choque/ui/Calculadora.tsx`
- Create: `NOVO_PROJ/src/choque/ui/ResultadoView.tsx`

**Interfaces:**
- Consumes: `TEXTOS` (Tarefa 2); `ResultadoChoque`, `EntradaChoque` (Tarefa 2); rota `POST /api/choque` (Tarefa 3).
- Produces: `formatarReais(valor: number): string`; `formatarPercentual(fracao: number): string`; `pedirCalculo(entrada: EntradaChoque): Promise<ResultadoChoque>`; componentes Preact `Calculadora` (sem props) e `ResultadoView({ resultado }: { resultado: ResultadoChoque })`.

- [ ] **Step 1: Escrever o teste de formatação, que falha**

```ts
import { describe, expect, it } from "vitest";
import { formatarPercentual, formatarReais } from "./formatar";

describe("formatarReais", () => {
  it("usa padrão brasileiro com duas casas", () => {
    expect(formatarReais(1190.47619)).toBe("R$ 1.190,48");
    expect(formatarReais(0)).toBe("R$ 0,00");
    expect(formatarReais(14285.714286)).toBe("R$ 14.285,71");
  });
});

describe("formatarPercentual", () => {
  it("converte fração em percentual com duas casas", () => {
    expect(formatarPercentual(0.047619)).toBe("4,76%");
    expect(formatarPercentual(0.1)).toBe("10,00%");
    expect(formatarPercentual(0)).toBe("0,00%");
  });
});
```

Run: `npm test -- src/choque/ui/formatar.test.ts`
Expected: FAIL — import não resolve.

- [ ] **Step 2: Escrever `src/choque/ui/formatar.ts`**

```ts
const MOEDA = new Intl.NumberFormat("pt-BR", {
  style: "currency",
  currency: "BRL",
  minimumFractionDigits: 2,
  maximumFractionDigits: 2,
});

const PERCENTUAL = new Intl.NumberFormat("pt-BR", {
  minimumFractionDigits: 2,
  maximumFractionDigits: 2,
});

export function formatarReais(valor: number): string {
  // NBSP do Intl trocado por espaço comum para o texto casar em teste e em leitor de tela.
  return MOEDA.format(valor).replace(/\u00a0/g, " ");
}

export function formatarPercentual(fracao: number): string {
  return `${PERCENTUAL.format(fracao * 100)}%`;
}
```

- [ ] **Step 3: Rodar e confirmar que passa**

Run: `npm test -- src/choque/ui/formatar.test.ts`
Expected: PASS — 2 testes.

- [ ] **Step 4: Escrever `src/choque/ui/api.ts`**

```ts
import type { EntradaChoque, ResultadoChoque } from "../tipos";

export class FalhaDeCalculoError extends Error {}

export async function pedirCalculo(entrada: EntradaChoque): Promise<ResultadoChoque> {
  const resposta = await fetch("/api/choque", {
    method: "POST",
    headers: { "content-type": "application/json" },
    body: JSON.stringify(entrada),
  });
  if (!resposta.ok) throw new FalhaDeCalculoError(`status ${resposta.status}`);
  const corpo = (await resposta.json()) as { resultado: ResultadoChoque };
  return corpo.resultado;
}
```

- [ ] **Step 5: Escrever `src/choque/ui/ResultadoView.tsx`**

```tsx
import { TEXTOS } from "../texto";
import type { ResultadoChoque } from "../tipos";
import { formatarPercentual, formatarReais } from "./formatar";

export function ResultadoView({ resultado }: { resultado: ResultadoChoque }) {
  const t = TEXTOS.resultado;

  if (resultado.isentoArt4) {
    return (
      <section class="rounded-lg border border-borda bg-superficie p-6" aria-live="polite">
        <h2 class="text-xl font-semibold">{t.tituloIsento}</h2>
        <p class="mt-2 text-texto-fraco">{t.corpoIsento}</p>
      </section>
    );
  }

  return (
    <section class="rounded-lg border border-borda bg-superficie p-6" aria-live="polite">
      <h2 class="text-xl font-semibold">{t.tituloComChoque}</h2>
      <p class="mt-2 text-texto-fraco">{t.corpoComChoque}</p>
      <p class="mt-4 text-sm text-texto-fraco">
        {t.divisorAtual}: <strong class="text-texto">{resultado.divisorAtual}</strong>
      </p>

      <dl class="mt-6 grid gap-4 sm:grid-cols-2">
        {resultado.fases.map((fase) => (
          <div key={fase.id} class="rounded border border-borda p-4">
            <dt class="text-sm text-texto-fraco">{fase.rotulo}</dt>
            <dd class="mt-1 text-3xl font-semibold text-acento">
              +{formatarPercentual(fase.aumentoValorHora)}
            </dd>
            <dd class="mt-2 text-sm">
              {formatarReais(fase.custoMensalAdicional)} {t.porMes}
            </dd>
            <dd class="text-sm text-texto-fraco">
              {formatarReais(fase.custoAnualAdicional)} {t.porAno}
            </dd>
            <dd class="mt-2 text-xs text-texto-fraco">
              {fase.jornadaSemanal}h/semana, divisor {fase.divisor}
            </dd>
          </div>
        ))}
      </dl>
    </section>
  );
}
```

- [ ] **Step 6: Escrever `src/choque/ui/Calculadora.tsx`**

```tsx
import { useState } from "preact/hooks";
import { TEXTOS } from "../texto";
import type { EntradaChoque, ResultadoChoque } from "../tipos";
import { pedirCalculo } from "./api";
import { ResultadoView } from "./ResultadoView";

// A entrada fica guardada no estado "pronto" porque a Tarefa 5 precisa do número de
// colaboradores para pré-preencher a captura, sem pedir o dado duas vezes.
type Estado =
  | { fase: "formulario" }
  | { fase: "calculando" }
  | { fase: "pronto"; resultado: ResultadoChoque; entrada: EntradaChoque }
  | { fase: "erro" };

const CAMPO = "mt-1 w-full rounded border border-borda bg-fundo px-3 py-2";

export function Calculadora() {
  const [estado, setEstado] = useState<Estado>({ fase: "formulario" });

  async function enviar(evento: SubmitEvent) {
    evento.preventDefault();
    const dados = new FormData(evento.currentTarget as HTMLFormElement);
    const entrada: EntradaChoque = {
      jornadaSemanalAtual: Number(dados.get("jornada")),
      massaMensalHeReais: Number(dados.get("massa")),
      colaboradores: Number(dados.get("colaboradores")),
    };
    setEstado({ fase: "calculando" });
    try {
      const resultado = await pedirCalculo(entrada);
      setEstado({ fase: "pronto", resultado, entrada });
    } catch {
      setEstado({ fase: "erro" });
    }
  }

  return (
    <div class="grid gap-8">
      <form onSubmit={enviar} class="grid gap-4">
        <label class="block">
          <span class="text-sm">{TEXTOS.rotulos.jornada}</span>
          <input name="jornada" type="number" min="1" max="44" step="0.5" required value="44" class={CAMPO} />
          <span class="mt-1 block text-xs text-texto-fraco">{TEXTOS.dicas.jornada}</span>
        </label>

        <label class="block">
          <span class="text-sm">{TEXTOS.rotulos.massa}</span>
          <input name="massa" type="number" min="0" step="0.01" required class={CAMPO} />
          <span class="mt-1 block text-xs text-texto-fraco">{TEXTOS.dicas.massa}</span>
        </label>

        <label class="block">
          <span class="text-sm">{TEXTOS.rotulos.colaboradores}</span>
          <input name="colaboradores" type="number" min="1" step="1" required class={CAMPO} />
        </label>

        <button
          type="submit"
          disabled={estado.fase === "calculando"}
          class="rounded bg-acento px-4 py-2 font-semibold text-fundo disabled:opacity-60"
        >
          {estado.fase === "pronto" ? TEXTOS.recalcular : TEXTOS.chamada}
        </button>
      </form>

      {estado.fase === "pronto" && <ResultadoView resultado={estado.resultado} />}
      {estado.fase === "erro" && (
        <p role="alert" class="rounded border border-borda bg-superficie p-4">
          {TEXTOS.erroCalculo}
        </p>
      )}
    </div>
  );
}
```

O formulário de captura entra na Tarefa 5, que modifica este arquivo. Aqui ele ainda não aparece — a Tarefa 4 fecha com a calculadora funcionando e compilando.

- [ ] **Step 7: Rodar a suíte e o type-check**

Run: `npm test && npx astro check`
Expected: PASS nos testes; `astro check` sem erro. Se `astro check` reclamar de `astro:env/server`, rode `npx astro sync` primeiro e repita.

- [ ] **Step 8: Commit**

```bash
git add src/choque/ui
git commit -m "feat(ui): formulário e resultado da calculadora do choque"
```

---

### Task 5: Página pública, privacidade e captura de lead

**Files:**
- Create: `NOVO_PROJ/src/layouts/Base.astro`
- Create: `NOVO_PROJ/src/pages/index.astro`
- Create: `NOVO_PROJ/src/pages/privacidade.astro`
- Create: `NOVO_PROJ/src/server/registrarLead.ts`
- Create: `NOVO_PROJ/src/server/registrarLead.test.ts`
- Create: `NOVO_PROJ/src/pages/api/lead.ts`
- Create: `NOVO_PROJ/src/choque/ui/CapturaView.tsx`
- Modify: `NOVO_PROJ/src/choque/ui/Calculadora.tsx` (renderizar a captura depois do resultado)
- Create: `NOVO_PROJ/.env.example`

**Interfaces:**
- Consumes: `TEXTOS` (Tarefa 2); `RespostaHttp`, `lerJson`, `origemPermitida`, `paraResponse`, `protegido` (Tarefa 1); componente `Calculadora` e estado `{ fase: "pronto"; resultado; entrada }` (Tarefa 4).
- Produces: `esquemaLead` (Zod); `criarRegistrarLead(deps: { enviar: (lead: Lead) => Promise<void> }): (corpo: unknown) => Promise<RespostaHttp>`; `Lead { nome: string; email: string; empresa: string; colaboradores: number }`; rota `POST /api/lead`; componente `CapturaView({ colaboradores }: { colaboradores: number })`.

- [ ] **Step 1: Escrever `src/layouts/Base.astro`**

```astro
---
import "../styles/global.css";
import { TEXTOS } from "../choque/texto";

interface Props { titulo: string; descricao: string }
const { titulo, descricao } = Astro.props;
---
<!doctype html>
<html lang="pt-BR">
  <head>
    <meta charset="utf-8" />
    <meta name="viewport" content="width=device-width, initial-scale=1" />
    <title>{titulo}</title>
    <meta name="description" content={descricao} />
  </head>
  <body>
    <main id="conteudo" class="mx-auto w-full max-w-3xl px-4 py-12">
      <slot />
    </main>
    <footer class="mx-auto w-full max-w-3xl px-4 pb-12 text-xs text-texto-fraco">
      <p>{TEXTOS.rodape.natureza}</p>
      <p class="mt-1">{TEXTOS.rodape.regimes}</p>
      <p class="mt-1">{TEXTOS.rodape.fonte}</p>
      <p class="mt-3"><a href="/privacidade" class="underline">{TEXTOS.rodape.privacidade}</a></p>
    </footer>
  </body>
</html>
```

- [ ] **Step 2: Escrever `src/pages/index.astro`**

```astro
---
import Base from "../layouts/Base.astro";
import { Calculadora } from "../choque/ui/Calculadora";
import { TEXTOS } from "../choque/texto";

export const prerender = true;
---
<Base titulo={TEXTOS.titulo} descricao={TEXTOS.descricao}>
  <h1 class="text-3xl font-semibold">{TEXTOS.titulo}</h1>
  <p class="mt-3 text-texto-fraco">{TEXTOS.descricao}</p>
  <p class="mt-2 text-xs text-texto-fraco">{TEXTOS.rodape.avisoDados}</p>

  <div class="mt-8">
    <Calculadora client:load />
  </div>
</Base>
```

- [ ] **Step 3: Escrever `src/pages/privacidade.astro`**

```astro
---
import Base from "../layouts/Base.astro";

export const prerender = true;

const titulo = "Privacidade";
const descricao = "Quais dados esta calculadora coleta, para quê e como pedir a exclusão.";
---
<Base titulo={titulo} descricao={descricao}>
  <h1 class="text-3xl font-semibold">{titulo}</h1>

  <h2 class="mt-8 text-xl font-semibold">O que é coletado</h2>
  <p class="mt-2 text-texto-fraco">
    Para calcular, três números agregados: jornada semanal, gasto mensal com hora extra e número de
    colaboradores. Nenhum deles identifica pessoa alguma e nenhum é armazenado.
  </p>
  <p class="mt-2 text-texto-fraco">
    Se você pedir contato, também nome, e-mail e empresa. Esses dados são usados apenas para
    responder ao seu pedido.
  </p>

  <h2 class="mt-8 text-xl font-semibold">O que não é aceito</h2>
  <p class="mt-2 text-texto-fraco">
    Esta página não recebe planilhas, relatórios de ponto nem qualquer dado de funcionário. Não há
    campo de envio de arquivo.
  </p>

  <h2 class="mt-8 text-xl font-semibold">Exclusão</h2>
  <p class="mt-2 text-texto-fraco">
    Para pedir acesso, correção ou exclusão dos seus dados, responda ao e-mail de contato recebido.
  </p>
</Base>
```

- [ ] **Step 4: Escrever o teste da captura, que falha**

```ts
import { describe, expect, it, vi } from "vitest";
import { criarRegistrarLead } from "./registrarLead";

const valido = { nome: "Ana", email: "ana@empresa.com.br", empresa: "Empresa", colaboradores: 120 };

describe("criarRegistrarLead", () => {
  it("devolve 200 e envia o lead", async () => {
    const enviar = vi.fn(async () => {});
    const registrar = criarRegistrarLead({ enviar });
    const r = await registrar(valido);
    expect(r.status).toBe(200);
    expect(enviar).toHaveBeenCalledWith(valido);
  });

  it("devolve 400 para e-mail inválido", async () => {
    const registrar = criarRegistrarLead({ enviar: async () => {} });
    const r = await registrar({ ...valido, email: "nao-e-email" });
    expect(r.status).toBe(400);
    expect(r.corpo).toEqual({ erro: "dados_invalidos" });
  });

  it("devolve 400 para campo extra", async () => {
    const registrar = criarRegistrarLead({ enviar: async () => {} });
    const r = await registrar({ ...valido, cpf: "000" });
    expect(r.status).toBe(400);
  });

  it("devolve 503 quando o envio falha, sem vazar o motivo", async () => {
    const registrar = criarRegistrarLead({
      enviar: async () => {
        throw new Error("chave inválida da Resend");
      },
    });
    const r = await registrar(valido);
    expect(r.status).toBe(503);
    expect(r.corpo).toEqual({ erro: "captura_indisponivel" });
    expect(JSON.stringify(r.corpo)).not.toMatch(/Resend/);
  });
});
```

Run: `npm test -- src/server/registrarLead.test.ts`
Expected: FAIL — import não resolve.

- [ ] **Step 5: Escrever `src/server/registrarLead.ts`**

```ts
import { z } from "zod";
import type { RespostaHttp } from "./http";

export const esquemaLead = z.strictObject({
  nome: z.string().trim().min(1).max(120),
  email: z.string().trim().email().max(200),
  empresa: z.string().trim().min(1).max(160),
  colaboradores: z.number().int().positive().max(1_000_000),
});

export type Lead = z.infer<typeof esquemaLead>;

export interface DepsLead {
  enviar: (lead: Lead) => Promise<void>;
}

export function criarRegistrarLead(deps: DepsLead) {
  return async (corpo: unknown): Promise<RespostaHttp> => {
    const lido = esquemaLead.safeParse(corpo);
    if (!lido.success) return { status: 400, corpo: { erro: "dados_invalidos" } };

    try {
      await deps.enviar(lido.data);
    } catch (e) {
      // Falha de captura é visível para quem opera, nunca silenciosa, e nunca detalhada na resposta.
      console.error("falha_captura_lead", e instanceof Error ? e.name : "desconhecido");
      return { status: 503, corpo: { erro: "captura_indisponivel" } };
    }

    return { status: 200, corpo: { ok: true } };
  };
}
```

- [ ] **Step 6: Rodar e confirmar que passa**

Run: `npm test -- src/server/registrarLead.test.ts`
Expected: PASS — 4 testes.

- [ ] **Step 7: Escrever a rota `src/pages/api/lead.ts`**

```ts
import type { APIRoute } from "astro";
import { LEAD_EMAIL_DE, LEAD_EMAIL_PARA, RESEND_API_KEY, SITE_URL } from "astro:env/server";
import { Resend } from "resend";
import { lerJson, origemPermitida, paraResponse, protegido } from "../../server/http";
import { criarRegistrarLead, type Lead } from "../../server/registrarLead";

export const prerender = false;

async function enviarPorEmail(lead: Lead): Promise<void> {
  if (!RESEND_API_KEY || !LEAD_EMAIL_PARA || !LEAD_EMAIL_DE) {
    throw new Error("captura nao configurada");
  }
  const resend = new Resend(RESEND_API_KEY);
  const { error } = await resend.emails.send({
    from: LEAD_EMAIL_DE,
    to: LEAD_EMAIL_PARA,
    subject: `Lead calculadora: ${lead.empresa} (${lead.colaboradores} colaboradores)`,
    text: `Nome: ${lead.nome}\nE-mail: ${lead.email}\nEmpresa: ${lead.empresa}\nColaboradores: ${lead.colaboradores}`,
  });
  if (error) throw new Error(error.name);
}

const registrar = criarRegistrarLead({ enviar: enviarPorEmail });

export const POST: APIRoute = async ({ request }) =>
  paraResponse(
    await protegido(async () => {
      if (!origemPermitida(request, SITE_URL)) return { status: 403, corpo: { erro: "origem" } };
      const lido = await lerJson(request);
      if (!lido.ok) return lido.resposta;
      return registrar(lido.dado);
    }),
  );
```

- [ ] **Step 8: Escrever `src/choque/ui/CapturaView.tsx`**

Sem este componente a rota `/api/lead` nunca é chamada e a isca não captura nada.

```tsx
import { useState } from "preact/hooks";
import { TEXTOS } from "../texto";

type Estado = { fase: "formulario" } | { fase: "enviando" } | { fase: "enviado" } | { fase: "erro" };

const CAMPO = "mt-1 w-full rounded border border-borda bg-fundo px-3 py-2";

export function CapturaView({ colaboradores }: { colaboradores: number }) {
  const [estado, setEstado] = useState<Estado>({ fase: "formulario" });

  async function enviar(evento: SubmitEvent) {
    evento.preventDefault();
    const dados = new FormData(evento.currentTarget as HTMLFormElement);
    setEstado({ fase: "enviando" });
    try {
      const resposta = await fetch("/api/lead", {
        method: "POST",
        headers: { "content-type": "application/json" },
        body: JSON.stringify({
          nome: String(dados.get("nome") ?? ""),
          email: String(dados.get("email") ?? ""),
          empresa: String(dados.get("empresa") ?? ""),
          colaboradores,
        }),
      });
      setEstado({ fase: resposta.ok ? "enviado" : "erro" });
    } catch {
      setEstado({ fase: "erro" });
    }
  }

  if (estado.fase === "enviado") {
    return (
      <p role="status" class="rounded-lg border border-borda bg-superficie p-6">
        {TEXTOS.captura.enviado}
      </p>
    );
  }

  return (
    <section class="rounded-lg border border-borda bg-superficie p-6">
      <h2 class="text-xl font-semibold">{TEXTOS.captura.titulo}</h2>
      <p class="mt-2 text-texto-fraco">{TEXTOS.captura.corpo}</p>

      <form onSubmit={enviar} class="mt-4 grid gap-4">
        <label class="block">
          <span class="text-sm">{TEXTOS.rotulos.nome}</span>
          <input name="nome" type="text" required maxLength={120} class={CAMPO} />
        </label>
        <label class="block">
          <span class="text-sm">{TEXTOS.rotulos.email}</span>
          <input name="email" type="email" required maxLength={200} class={CAMPO} />
        </label>
        <label class="block">
          <span class="text-sm">{TEXTOS.rotulos.empresa}</span>
          <input name="empresa" type="text" required maxLength={160} class={CAMPO} />
        </label>
        <button
          type="submit"
          disabled={estado.fase === "enviando"}
          class="rounded border border-acento px-4 py-2 font-semibold text-acento disabled:opacity-60"
        >
          {TEXTOS.captura.chamada}
        </button>
        {estado.fase === "erro" && (
          <p role="alert" class="text-sm text-texto-fraco">{TEXTOS.captura.erro}</p>
        )}
      </form>
    </section>
  );
}
```

- [ ] **Step 9: Modificar `src/choque/ui/Calculadora.tsx` para renderizar a captura**

Trocar a linha do estado `"pronto"` pelo bloco com os dois componentes, e adicionar o import.

Adicionar após o import de `ResultadoView`:

```tsx
import { CapturaView } from "./CapturaView";
```

Substituir:

```tsx
      {estado.fase === "pronto" && <ResultadoView resultado={estado.resultado} />}
```

por:

```tsx
      {estado.fase === "pronto" && (
        <>
          <ResultadoView resultado={estado.resultado} />
          <CapturaView colaboradores={estado.entrada.colaboradores} />
        </>
      )}
```

- [ ] **Step 10: Escrever `.env.example`**

```text
SITE_URL=http://localhost:4321
RESEND_API_KEY=
LEAD_EMAIL_PARA=
LEAD_EMAIL_DE=
```

- [ ] **Step 11: Rodar a suíte inteira e o type-check**

Run: `npm test && npx astro sync && npx astro check`
Expected: PASS nos testes, `astro check` sem erro.

- [ ] **Step 12: Commit**

```bash
git add -A
git commit -m "feat(site): página da calculadora, privacidade e captura de lead por e-mail"
```

---

### Task 6: Verificação ponta a ponta e publicação

**Files:**
- Create: `NOVO_PROJ/playwright.config.ts`
- Create: `NOVO_PROJ/tests/calculadora.spec.ts`
- Create: `NOVO_PROJ/README.md`

**Interfaces:**
- Consumes: tudo das Tarefas 1–5.
- Produces: nada consumido por outra tarefa.

- [ ] **Step 1: Escrever `playwright.config.ts`**

A variável vai em `env`, não como prefixo do comando: `E2E=1 npm run ...` é sintaxe POSIX e falha no `cmd.exe`, que é o shell que o Playwright usa no Windows.

```ts
import { defineConfig } from "@playwright/test";

export default defineConfig({
  testDir: "tests",
  use: { baseURL: "http://localhost:4321" },
  webServer: {
    command: "npm run build && npm run preview",
    url: "http://localhost:4321",
    env: { E2E: "1" },
    reuseExistingServer: false,
    timeout: 180_000,
  },
});
```

- [ ] **Step 2: Escrever `tests/calculadora.spec.ts`**

```ts
import { expect, test } from "@playwright/test";

test("calcula o choque de 44h e mostra os dois percentuais", async ({ page }) => {
  await page.goto("/");
  await page.fill('input[name="jornada"]', "44");
  await page.fill('input[name="massa"]', "25000");
  await page.fill('input[name="colaboradores"]', "120");
  await page.getByRole("button", { name: /calcular/i }).click();

  await expect(page.getByText("+4,76%")).toBeVisible();
  await expect(page.getByText("+10,00%")).toBeVisible();
  await expect(page.getByText("R$ 2.500,00")).toBeVisible();
});

test("mostra a isenção para quem já está em 40h", async ({ page }) => {
  await page.goto("/");
  await page.fill('input[name="jornada"]', "40");
  await page.fill('input[name="massa"]', "25000");
  await page.fill('input[name="colaboradores"]', "120");
  await page.getByRole("button", { name: /calcular/i }).click();

  await expect(page.getByText(/já está em 40 horas ou menos/i)).toBeVisible();
});

test("o formulário de captura aparece depois do cálculo", async ({ page }) => {
  await page.goto("/");
  await expect(page.getByRole("button", { name: /quero falar sobre um diagnóstico/i })).toHaveCount(0);

  await page.fill('input[name="jornada"]', "44");
  await page.fill('input[name="massa"]', "25000");
  await page.fill('input[name="colaboradores"]', "120");
  await page.getByRole("button", { name: /^calcular$/i }).click();

  // Não submete: enviar de verdade mandaria e-mail a cada execução do teste.
  await expect(page.getByRole("button", { name: /quero falar sobre um diagnóstico/i })).toBeVisible();
  await expect(page.locator('input[name="email"]')).toBeVisible();
});

test("não existe campo de envio de arquivo em nenhum formulário", async ({ page }) => {
  await page.goto("/");
  await expect(page.locator('input[type="file"]')).toHaveCount(0);
});

test("a página declara a natureza gerencial e não afirma ilicitude", async ({ page }) => {
  await page.goto("/");
  const texto = (await page.textContent("body")) ?? "";
  expect(texto).toMatch(/não é parecer jurídico/i);
  for (const proibido of ["violação", "infração", "conformidade", "multa"]) {
    expect(texto.toLowerCase()).not.toContain(proibido);
  }
});
```

- [ ] **Step 3: Instalar o navegador e rodar os testes ponta a ponta**

Run: `npx playwright install chromium && npm run test:e2e`
Expected: PASS — 5 testes.

- [ ] **Step 4: Escrever `README.md`**

```markdown
# Calculadora do Choque 5x2

Calculadora pública que mostra, em reais, o efeito da nova jornada semanal (EC 141/2026)
sobre o custo da hora extra. Isca de captação do diagnóstico pago.

## Rodar

```bash
npm install
cp .env.example .env   # preencha RESEND_API_KEY, LEAD_EMAIL_PARA e LEAD_EMAIL_DE
npm run dev
```

## Verificar

```bash
npm test          # unidade
npm run test:e2e  # ponta a ponta
npx astro check   # tipos
```

## Regras

As regras da EC 141 ficam em `src/choque/regras.ts`, com fonte e campo `versao`.
Mudou valor, muda a versão. Os casos de ouro do cálculo estão em
`src/choque/calculo.test.ts` — inclusive o teste que impede somar os aumentos
das duas fases em vez de calcular cada um contra o divisor original.

## Natureza

Produto gerencial e financeiro. Não emite parecer jurídico. O vocabulário que afirma
ilicitude ou conformidade é proibido e há teste garantindo isso
(`src/choque/texto.test.ts`).
```

- [ ] **Step 5: Commit**

```bash
git add -A
git commit -m "test(e2e): fluxo da calculadora e guarda de vocabulário; docs: README"
```

- [ ] **Step 6: Publicar**

Run: `npx vercel --prod`
Expected: URL de produção. Depois, no painel da Vercel, definir `SITE_URL` com o domínio final, `RESEND_API_KEY`, `LEAD_EMAIL_PARA` e `LEAD_EMAIL_DE`, e **reimplantar** para as variáveis valerem.

- [ ] **Step 7: Conferir em produção, na mão**

Abrir a URL e repetir os 3 casos: 44h, 40h e um pedido de contato. Confirmar que o e-mail do lead chegou. Se a captura devolver 503, as variáveis não subiram — corrija antes de divulgar o link, senão o G0 passa com lead vazando no vazio.

---

### Task 7: Roteiro do dossiê do diagnóstico (sem código)

**Files:**
- Create: `horas_extras/docs/produto/roteiro-dossie-diagnostico.md`

- [ ] **Step 1: Escrever o roteiro em uma página, com os 4 blocos da spec**

O arquivo deve ter, nesta ordem, com um exemplo numérico preenchido em cada bloco: (1) custo real de HE em R$ no mês, com encargos e DSR, e a massa anualizada; (2) concentração — Pareto de setores e gestores, e intensidade por colaborador; (3) impacto do divisor sobre a folha do cliente, com a ramificação do art. 4º; (4) mapa de dias acionados, com a redação exata `colaboradores acionados 6+ dias na semana — verificar`.

Ao final, o rodapé obrigatório, copiado literalmente de `TEXTOS.rodape` do projeto da calculadora, para que dossiê e site digam a mesma coisa.

- [ ] **Step 2: Revisar contra o vocabulário proibido**

Run: `grep -niE "violaç|violac|infraç|infrac|irregular|ilegal|conformidade|multa|autuaç|autuac" "docs/produto/roteiro-dossie-diagnostico.md"`
Expected: nenhuma linha. Qualquer achado precisa ser reescrito antes do commit.

- [ ] **Step 3: Commit**

```bash
cd "C:/Users/010754-eduardo/Documents/Eduardo/Inteligencia Artificial/_PROJETOS/horas_extras"
git add docs/produto/roteiro-dossie-diagnostico.md
git commit -m "docs(produto): roteiro do dossiê do diagnóstico pago"
```

---

### Task 8: Lista de 20 contatos nominais (sem código)

**Files:**
- Create: `horas_extras/docs/produto/contatos-semana2.md` (não versionar dado pessoal de terceiro além de nome e empresa — ver Passo 2)

- [ ] **Step 1: Montar a tabela de 20 linhas**

Colunas: `Nome` | `Empresa` | `Papel` (RH/DP, contador, dono, gestor) | `Porte estimado` | `Como conheço` | `Gancho` (o motivo pelo qual a nova jornada dói nessa empresa) | `Status`.

Regra de preenchimento: só entra quem você consegue abordar sem apresentação de terceiro. Vinte nomes reais valem mais que cinquenta hipotéticos. Priorize empresa com operação em 6 dias (varejo, serviços, saúde, logística), onde a mudança para 5x2 é concreta.

- [ ] **Step 2: Manter o arquivo fora do versionamento se incluir contato**

Se a tabela tiver e-mail ou telefone, não comite: adicione `docs/produto/contatos-semana2.md` ao `.gitignore` do repositório. Nome, empresa e papel podem ser versionados; dado de contato de terceiro, não.

- [ ] **Step 3: Verificar o gate G0**

Run: `grep -c "^|" "docs/produto/contatos-semana2.md"`
Expected: 22 ou mais (20 linhas + cabeçalho + separador). Menos que isso, o G0 de 08/11 não passou.

---

## Verificação final da Semana 1 (gate G0, 08/11/2026)

Três coisas precisam ser verdade, com evidência:

1. **Calculadora no ar.** A URL de produção responde, os 3 casos manuais conferem e um e-mail de lead de teste chegou na sua caixa.
2. **Roteiro do dossiê escrito** e livre do vocabulário proibido (o `grep` da Tarefa 7 passa limpo).
3. **20 contatos nominais listados**, com gancho preenchido em cada linha.

Falhou qualquer um dos três? A Semana 2 não começa pela divulgação — começa terminando isto. Divulgar uma calculadora que não captura lead queima o canal e não dá para repetir.
