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

## Compose local (imagens do Artifact Registry)

| Host | Serviço |
|------|---------|
| `:8081` | `autenticacao-service` |
| `:5432` | Postgres 16 (database `autenticacao`) |
| `:6379` | Redis 7 (stub do `bff`) |
| `:8086` | Emulador Pub/Sub |
| `:4443` | `fake-gcs-server` (sem buckets nomeados ainda) |

Tópicos criados no emulador (catálogo): `upload-video-atualizado`, `processamento-video-atualizado`, `cancelamento-solicitado`. Sem subscriptions até os consumidores existirem.

### Pré-requisitos

1. Imagem `autenticacao-service:${IMAGE_TAG:-latest}` no Artifact Registry.
2. ADC / login GCP com permissão de **pull** no Artifact Registry.
3. Docker Compose v2.
4. Compose do [`autenticacao-service`](https://github.com/fiap-x-vcosta/autenticacao-service) **parado** se estiver usando as portas `5432` / `8081`.

```bash
./scripts/setup-local-jwt.sh
gcloud auth login   # se ainda não
gcloud auth configure-docker "${GCP_REGION:-us-central1}-docker.pkg.dev"
./scripts/compose.sh pull
./scripts/compose.sh up -d
```

`./scripts/compose.sh` exporta `JWT_SIGNING_KEY_PEM` a partir de `.local/jwt/` (não versionado).

### Health

```bash
curl -fsS http://localhost:8081/autenticacao/health
```

### BDD Reqnroll

Com o compose no ar:

```bash
dotnet test tests/Bdd/E2e.Bdd.csproj -c Release
```

Cenário atual: health, registro, login, JWKS e e-mail SystemApi (`X-Service-Key`).

### Requestly

[`docs/requestly/`](docs/requestly/): collection do compose + environment **Docker** (`:8081`).

### Parar

```bash
./scripts/compose.sh down
# volume do Postgres: ./scripts/compose.sh down -v
```

## Janela GCP (`demo-up` / `demo-down`)

Workflows **manuais** que disparam, via `gh`, os `tf-apply` / `tf-destroy` / `deploy` dos outros repos e esperam o resultado. Uso sob demanda para controlar custo.

| Workflow | Fases |
|----------|-------|
| [`demo-up`](.github/workflows/demo-up.yml) | **infra** (`infra-k8s` ∥ `infra-events`) → **tf-servicos** → **deploy** |
| [`demo-down`](.github/workflows/demo-down.yml) | **k8s** (`infra-k8s`) → **tf-servicos** → **infra** (`infra-events`) |

Serviços na matrix atual: **`autenticacao-service`** (smoke health **in-cluster**). Sempre rode **`demo-down`** após o smoke.

### Secret

| Nome | Onde | Papel |
|------|------|--------|
| `DEMO_ORCHESTRATOR_PAT` | só neste repo | PAT fine-grained com Actions read/write na org (o `GITHUB_TOKEN` do `e2e` não dispara workflow em outro repositório) |

```bash
# Na UI do repo e2e: Actions → demo-up / demo-down → Run workflow
```

## Serviços no e2e (incremental)

O e2e cresce conforme os repos existem. Estado atual:

| Stack / serviço | Papel no e2e |
|-----------------|--------------|
| [`infra-k8s`](https://github.com/fiap-x-vcosta/infra-k8s) | Cluster Autopilot, Gateway, WI, DNS da janela (`demo-up`) |
| [`infra-events`](https://github.com/fiap-x-vcosta/infra-events) | Tópicos Pub/Sub (`demo-up`) |
| [`autenticacao-service`](https://github.com/fiap-x-vcosta/autenticacao-service) | Compose + BDD + 1º smoke GCP (health in-cluster) |

Novos serviços (upload, processamento, `bff`, notificação, web, …) entram estendendo Compose, BDD e `demo-up`.

## Layout

| Peça | Papel |
|------|--------|
| `docker-compose.yml` | Sistema + dependências locais |
| `scripts/` | JWT, compose, init Postgres/Pub/Sub, `gh-dispatch-wait` |
| `tests/Bdd/` | Reqnroll (pt-BR) |
| `e2e.sln` | Solution do BDD |
| `docs/requestly/` | Collections e environment Docker |
| `.github/workflows/ci.yml` | WIF + compose AR + BDD |
| `.github/workflows/demo-up.yml` / `demo-down.yml` | Orquestradores GCP manuais |
| `.github/workflows/demo-phase-*.yml` | Matrix por repo |
| `.cursor/rules/` | Regras para agentes |
