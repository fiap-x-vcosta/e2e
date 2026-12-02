# e2e

Orquestração e2e do sistema FIAP X ([`fiap-x-vcosta`](https://github.com/fiap-x-vcosta)): Compose local, BDD Reqnroll, Requestly e smokes GCP via `demo-up` / `demo-down`.

Canon de produto: [`docs`](https://github.com/fiap-x-vcosta/docs) — [arquitetura (C4)](https://github.com/fiap-x-vcosta/docs/tree/main/arquitetura), [fluxos e estados](https://github.com/fiap-x-vcosta/docs/tree/main/fluxo-e-estados), [eventos](https://github.com/fiap-x-vcosta/docs/tree/main/eventos), [ADRs](https://github.com/fiap-x-vcosta/docs/tree/main/adrs).

## Escopo

- Compose dos serviços + dependências (Postgres, Redis do `bff`, emulador Pub/Sub, storage)
- BDD Reqnroll (cenários locais; smoke GCP)
- Collections Requestly dos fluxos ponta a ponta
- CI barato em PR/push
- `demo-up` / `demo-down` manuais: sobem e derrubam os stacks GCP presentes para o smoke

**Sem** código de microsserviço e **sem** root module Terraform neste repositório.

## CI vs demo

| Tipo | Quando | Automático? |
|------|--------|-------------|
| **CI** (BDD / Compose) | PR / push | Sim |
| **`demo-up` / `demo-down`** | Smoke GCP / janela demo | Só manual |

Merge em `main` **nunca** sobe stack na GCP. Após qualquer smoke, **`demo-down` é obrigatório** (custo).

## Serviços no e2e (incremental)

O e2e cresce conforme os repos existem. Estado atual:

| Stack / serviço | Papel no e2e |
|-----------------|--------------|
| [`infra-k8s`](https://github.com/fiap-x-vcosta/infra-k8s) | Cluster Autopilot, Gateway, WI, DNS da janela (`demo-up`) |
| [`infra-events`](https://github.com/fiap-x-vcosta/infra-events) | Tópicos Pub/Sub (`demo-up`) |
| [`autenticacao-service`](https://github.com/fiap-x-vcosta/autenticacao-service) | 1º smoke GCP (registro/login/JWKS) |

Novos serviços (upload, processamento, `bff`, notificação, web, …) entram estendendo Compose, BDD e `demo-up`.

## Layout (alvo)

| Peça | Papel |
|------|--------|
| Compose | Ambiente local integrado |
| Reqnroll | BDD local + smoke |
| Requestly | Collections ponta a ponta |
| `.github/workflows/` | CI; `demo-up` / `demo-down` manuais |
| `.cursor/rules/` | Regras para agentes |

Compose, BDD e workflows de demo serão adicionados em PRs seguintes.
