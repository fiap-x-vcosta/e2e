# Guia para agentes — `e2e` (FIAP X)

Orquestração e2e do sistema FIAP X: Compose local, BDD Reqnroll, Requestly e smokes GCP via `demo-up` / `demo-down`. Org [`fiap-x-vcosta`](https://github.com/fiap-x-vcosta).

Canon de produto: [`docs`](https://github.com/fiap-x-vcosta/docs).

## Antes de mudar código

1. Não inventar requisito fora do [`docs`](https://github.com/fiap-x-vcosta/docs) + decisões já publicadas na org.
2. Perguntar antes de mudar contrato de BDD, smoke GCP ou ordem do `demo-up` / `demo-down`.
3. **Git:** nunca commit/push direto em `main` — branch → PR → merge humano (ver [`.cursor/rules/git-workflow.mdc`](.cursor/rules/git-workflow.mdc)).
4. Naming: proibida a string que combina o produto com “videos” em camel/kebab/snake. Preferir `fiap-x`, `processamento`, `midia`, `frames`.
5. README autocontido na org — sem links para material fora do Git da org (ver [`.cursor/rules/org-only-canon.mdc`](.cursor/rules/org-only-canon.mdc)).

## Layout (alvo)

| Peça | Papel |
|------|--------|
| Compose | Serviços + Postgres + Redis (`bff`) + emulador Pub/Sub + storage |
| Reqnroll | BDD local e smoke GCP |
| Requestly | Collections dos fluxos ponta a ponta |
| CI | Gate barato (BDD/compose) em PR/push |
| `demo-up` / `demo-down` | Orquestra TF/deploy dos stacks presentes; **manual**; sempre derrubar após o smoke |
| `.cursor/rules/` | Regras obrigatórias para agentes |

## Fora de escopo

Código de microsserviço, root module Terraform, manifests `k8s/` de serviço e pipelines genéricos de `actions` (só consumidos pelos workflows deste repo quando existirem).

## Regras canônicas (resumo)

- Smoke GCP canônico só via este repo (`demo-up` → smoke → **`demo-down`**)
- Serviços individuais **não** têm smoke próprio
- Cresce de forma incremental: cada serviço novo estende Compose/BDD/`demo-up`
- Diagramas C4/fluxos/eventos/ADRs apontam para [`docs`](https://github.com/fiap-x-vcosta/docs)
