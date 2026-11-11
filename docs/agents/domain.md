# Domain docs

Como as skills de engenharia devem consumir a documentação de domínio deste repo ao explorar o código.

## Antes de explorar, leia

- **`GLOSSARY.md`** na raiz do repo, se existir.
- **`docs/adr/`**: leia as ADRs que tocam a área em que você vai trabalhar.

Se algum desses arquivos não existir, siga em frente sem comentar a ausência. O `/domain-modeling` (acionado por `/grill-with-docs` e `/improve-codebase-architecture`) cria esses arquivos sob demanda, quando termos ou decisões são resolvidos.

## Estrutura

Layout single-context (o do repo):

```
/
├── GLOSSARY.md
├── docs/adr/
│   ├── 0001-...md
│   └── 0002-...md
└── src/
```

## Use o vocabulário do glossário

Quando a saída nomear um conceito de domínio (título de issue, proposta de refatoração, hipótese, nome de teste), use o termo como definido em `GLOSSARY.md`. Não use sinônimos que o glossário desaconselha.

Se o conceito não estiver no glossário, isso é um sinal: ou você está inventando linguagem que o projeto não usa (reconsidere), ou há uma lacuna real (anote para o `/domain-modeling`).

## Sinalize conflitos com ADRs

Se a saída contradizer uma ADR existente, diga isso explicitamente em vez de sobrescrever em silêncio:

> _Contradiz a ADR-0007 (pedidos orientados a eventos), mas vale reabrir porque…_
