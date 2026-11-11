# Issue tracker: GitHub

As issues e especificações deste repo ficam nas GitHub Issues de `edudeftones-cloud/horas_extras`. Use a CLI `gh` para todas as operações.

## Convenções

- **Criar issue**: `gh issue create --title "..." --body "..."`. Use heredoc para corpos com várias linhas.
- **Ler issue**: `gh issue view <número> --json number,title,body,labels,comments`.
- **Listar issues**: `gh issue list --state open --json number,title,body,labels,comments` com os filtros `--label` e `--state` necessários.
- **Sub-issue de um pai**: `gh issue create --parent <pai> ...`, ou `gh issue edit <pai> --add-sub-issue <filho>` depois (`gh` 2.94+). Sem sub-issues, coloque `Part of #<pai>` no topo do corpo do filho.
- **Comentar**: `gh issue comment <número> --body "..."`
- **Adicionar / remover rótulos**: `gh issue edit <número> --add-label "..."` / `--remove-label "..."`
- **Fechar**: `gh issue close <número> --comment "..."`

Infira o repo pelo `git remote -v`. O `gh` faz isso sozinho dentro do clone.

## Pull requests como superfície de triagem

**PRs como superfície de pedidos: não.** (Mude para `yes` se o repo passar a tratar PRs externos como pedidos de feature. O `/triage` lê esta flag.)

## Quando a skill pedir "publicar no issue tracker"

Criar uma issue no GitHub.

## Quando a skill pedir "buscar o ticket relevante"

Ler a issue como em **Ler issue** acima.

## Operações de wayfinding

Usadas pelo `/wayfinder`. O **mapa** é uma issue única com rótulo `wayfinder:map`, contendo o corpo Notes / Decisions-so-far / Fog. Os **filhos** são issues ligadas ao mapa como sub-issues, com rótulo `wayfinder:<tipo>` (`research`, `prototype`, `grilling` ou `task`). Quando um filho é reivindicado, ele recebe assignee.

- **Bloqueio**: use as dependências nativas do GitHub (`issue_dependencies_summary.blocked_by`). Adicione a aresta com `gh api --method POST repos/<owner>/<repo>/issues/<filho>/dependencies/blocked_by -F issue_id=<id-numérico-do-bloqueador>`. Sem dependências disponíveis, use uma linha `Blocked by: #<n>` no topo do corpo do filho. Um ticket está desbloqueado quando todos os bloqueadores estão fechados.
- **Consulta da fronteira**: liste os filhos abertos do mapa, descarte os que têm bloqueador aberto ou assignee, e o primeiro na ordem do mapa vence.
- **Reivindicar**: `gh issue edit <n> --add-assignee @me`.
- **Resolver**: `gh issue comment <n> --body "<resposta>"`, depois `gh issue close <n>`, e acrescente um ponteiro (resumo + link) em Decisions-so-far do mapa.
