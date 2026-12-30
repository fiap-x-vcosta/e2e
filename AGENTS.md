# Guia para agentes — `e2e` (FIAP X)

Orquestração e2e do sistema FIAP X: Compose local, BDD Reqnroll, Requestly e smokes GCP via `demo-up` / `demo-down`. Org [`fiap-x-vcosta`](https://github.com/fiap-x-vcosta).

Canon de produto: [`docs`](https://github.com/fiap-x-vcosta/docs).

## Antes de mudar código

1. Não inventar requisito fora do [`docs`](https://github.com/fiap-x-vcosta/docs) + decisões já publicadas na org.
2. Perguntar antes de mudar contrato de BDD, smoke GCP ou ordem do `demo-up` / `demo-down`.
3. **Git:** nunca commit/push direto em `main` — branch → PR → merge humano (ver [`.cursor/rules/git-workflow.mdc`](.cursor/rules/git-workflow.mdc)).
4. Naming: proibida a string que combina o produto com “videos” em camel/kebab/snake. Preferir `fiap-x`, `processamento`, `midia`, `frames`.
5. README autocontido na org — sem links para material fora do Git da org (ver [`.cursor/rules/org-only-canon.mdc`](.cursor/rules/org-only-canon.mdc)).

## Layout

| Peça | Papel |
|------|--------|
| `docker-compose.yml` | `autenticacao` + `assinatura` + `upload` + `processamento` API/worker-inbox/worker + `bff` + `notificacao` API/worker + `web` (nginx; build local `WEB_BUILD_CONTEXT` → `fiap-x-web:local`) + Postgres + Redis + Pub/Sub + fake-gcs; `assinatura` build local (`ASSINATURA_BUILD_CONTEXT`); profile `backoffice`: `bff-admin` `:8089`, `web-admin` `:8090` |
| `docker-compose.backoffice.yml` | Com `--profile backoffice`: rebuild do `autenticacao` (seed admin); CI **não** ativa o profile |
| `scripts/compose.sh` | Wrapper: exporta `JWT_SIGNING_KEY_PEM` e chama `docker compose` |
| `scripts/setup-local-jwt.sh` | Gera `.local/jwt` + `.env` |
| `scripts/init-postgres.sh` | Databases `autenticacao` + `upload` + `processamento` + `notificacao` + `assinatura` (cresce com cada serviço) |
| `scripts/gh-dispatch-wait.sh` | Dispara workflow em outro repo e espera o run |
| `tests/Bdd/` | Reqnroll contra o compose (auth + upload + processamento + bff + notificacao) |
| `e2e.sln` | Solution do BDD |
| `docs/requestly/` | Collection e2e + environments compartilhados (`fiap-x.requestly.json`) |
| `.github/workflows/ci.yml` | WIF + compose AR + BDD |
| `.github/workflows/demo-up.yml` / `demo-down.yml` | Orquestradores GCP manuais |
| `.github/workflows/demo-phase-*.yml` | Matrix por repo (`infra-k8s` ∥ `infra-events` + serviços + `web` TF/publish/smoke) |
| `.cursor/rules/` | Regras obrigatórias para agentes |

## Fora de escopo

Código de microsserviço, root module Terraform, manifests `k8s/` de serviço e pipelines genéricos de `actions` (só consumidos pelos workflows deste repo quando existirem).

## Regras canônicas (resumo)

- Smoke GCP canônico só via este repo (`demo-up` → smoke → **`demo-down`**)
- Serviços individuais **não** têm smoke próprio
- Cresce de forma incremental: cada serviço novo estende Compose/BDD/`demo-up`
- Diagramas C4/fluxos/eventos/ADRs apontam para [`docs`](https://github.com/fiap-x-vcosta/docs)

## Comandos

```bash
./scripts/setup-local-jwt.sh
export NUGET_AUTH_TOKEN=… # PAT read:packages (build da imagem assinatura)
gcloud auth configure-docker us-central1-docker.pkg.dev
./scripts/compose.sh pull --ignore-pull-failures
./scripts/compose.sh up -d --build
curl -fsS http://localhost:8081/autenticacao/health
curl -fsS http://localhost:8082/upload/health
curl -fsS http://localhost:8083/processamento/health
curl -fsS http://localhost:8084/bff/health
curl -fsS http://localhost:8085/notificacao/health
curl -fsS http://localhost:8087/health
curl -fsS http://localhost:8088/assinatura/health
dotnet test tests/Bdd/E2e.Bdd.csproj -c Release
./scripts/compose.sh down -v

# Backoffice local (não entra no CI): SEED_ADMIN_SENHA no .env
./scripts/compose.sh --profile backoffice up -d --build
curl -fsS http://localhost:8089/bff-admin/health
curl -fsS http://localhost:8090/health
./scripts/compose.sh --profile backoffice down

# Janela GCP (custo): Actions → demo-up → validar → demo-down
```
