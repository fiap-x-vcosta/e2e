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
| **CI** (BDD / Compose) | PR / push | Sim — imagens AR com cache GHA (key = digests de `:latest`; hit evita egress) |
| **`demo-up` / `demo-down`** | Smoke GCP / janela demo | Só manual |

Merge em `main` **nunca** sobe stack na GCP. Após qualquer smoke, **`demo-down` é obrigatório** (custo).

## Compose local (imagens do Artifact Registry)

| Host | Serviço |
|------|---------|
| `:8081` | `autenticacao-service` |
| `:8082` | `upload-service` (API); worker no mesmo compose |
| `:8083` | `processamento-service` (API); `worker-inbox` + worker no mesmo compose |
| `:8084` | `bff-service` (PathBase `/bff`) |
| `:8085` | `notificacao-service` (API); worker no mesmo compose (`Email__UseStub=true`) |
| `:8087` | [`web`](https://github.com/fiap-x-vcosta/web) (nginx estático; proxy `/bff/` → `bff`) |
| `:8088` | [`assinatura-service`](https://github.com/fiap-x-vcosta/assinatura-service) (o registro do `autenticacao` cria a assinatura no `minimo`) |
| `:8089` | [`bff-admin-service`](https://github.com/fiap-x-vcosta/bff-admin-service) (PathBase `/bff-admin`) |
| `:8090` | [`web-admin`](https://github.com/fiap-x-vcosta/web-admin) (profile `backoffice`; nginx estático; proxy `/bff-admin/` → `bff-admin`) |
| `:5432` | Postgres 16 (`autenticacao`, `upload`, `processamento`, `notificacao`, `assinatura`) |
| `:6379` | Redis 7 (cache-aside do `bff`) |
| `:8086` | Emulador Pub/Sub |
| `:4443` | `fake-gcs-server` (buckets `fiap-x-upload-originais` / `fiap-x-upload-thumbs` / `fiap-x-processamento-frames`) |
| `:9090` | [gcp-emulator-ui](https://github.com/drehelis/gcp-emulator-ui) (Storage + Pub/Sub) |

Tópicos do catálogo + subscriptions de serviço (`upload-processamento-video-atualizado`, `processamento-upload-video-atualizado`, `processamento-cancelamento-solicitado`, `notificacao-upload-video-atualizado`, `notificacao-processamento-video-atualizado`) e `debug-*` para inspecionar na UI.

Tópico de plataforma (fora do catálogo): `upload-originais-object-finalize` — notificação de objeto no frio de originais ([ADR 006](https://github.com/fiap-x-vcosta/docs/blob/main/adrs/006-upload-url-assinada-finalize.md)). O fake-gcs não emite `OBJECT_FINALIZE`; o compose usa um **proxy** na frente do fake-gcs que, após PUT 2xx, publica nesse tópico no emulator. O worker de `upload` só consome a subscription.

No compose, `upload` aponta `Processamento__BaseUrl` para `processamento-api`. URL de leitura no emulador aponta para o fake-gcs (`alt=media`); o worker de `processamento` usa FFmpeg real (`Media__UseStub=false`). Handoff (`upload-video-atualizado` → `Enfileirado`) roda no `processamento-worker-inbox` (`Hosting__RunHandoffConsumer=true`); o `processamento-worker` só claim/FFmpeg/cancel ([ADR 007](https://github.com/fiap-x-vcosta/docs/blob/main/adrs/007-keda-processamento-worker.md)). Réplicas fixas no Compose; escala KEDA só na janela GCP. Upload do original: sessão via `/bff` + PUT direto no storage (URL assinada).

### Pré-requisitos

1. Imagens `autenticacao-service`, `upload-service`, `processamento-service`, `bff-service`, `notificacao-service`, `assinatura-service` e `bff-admin-service` (`${IMAGE_TAG:-latest}`) no Artifact Registry. O `web` **não** está no AR (publish-gcs); o compose sempre **builda** do clone local (`WEB_BUILD_CONTEXT`, default `../web`, tag `fiap-x-web:local`).
2. ADC / login GCP com permissão de **pull** no Artifact Registry.
3. Docker Compose v2.
4. Compose dos serviços individuais **parado** se estiver usando as portas `5432` / `8081`–`8085` / `8087`–`8089` / `4443`.
5. Clone do [`web`](https://github.com/fiap-x-vcosta/web) irmão a este repo (ou ajuste `WEB_BUILD_CONTEXT` no `.env`).
6. `SEED_ADMIN_SENHA` preenchida no `.env`.

```bash
./scripts/setup-local-jwt.sh
gcloud auth login   # se ainda não
gcloud auth configure-docker "${GCP_REGION:-us-central1}-docker.pkg.dev"
./scripts/compose.sh pull --ignore-pull-failures
./scripts/compose.sh up -d --build
```

`./scripts/compose.sh` exporta `JWT_SIGNING_KEY_PEM` a partir de `.local/jwt/` (não versionado). O `autenticacao` chama `assinatura` em `http://assinatura:8080`. O upload valida JWT via JWKS interno do `autenticacao`. SPA em http://localhost:8087 (mesma origem para `/bff`). Volume Postgres já existente: o job `postgres-ensure-assinatura` cria o database `assinatura` se faltar. O CI **não** ativa o profile `backoffice` (só `web-admin`).

### Backoffice

O `bff-admin` (`:8089`) sobe no stack padrão, e o `autenticacao` cria o administrador no startup com `SEED_ADMIN_EMAIL` e `SEED_ADMIN_SENHA` do `.env`. O `./scripts/setup-local-jwt.sh` gera uma senha aleatória ao criar o `.env`; sem ela, o compose não sobe.

O seed só grava a senha ao criar o administrador. Para trocá-la, recrie o volume (`./scripts/compose.sh down -v`, que apaga os dados locais).

O `web-admin` (`:8090`) fica no profile `backoffice`, com build do clone irmão (`WEB_ADMIN_BUILD_CONTEXT`, default `../web-admin`):

```bash
./scripts/compose.sh --profile backoffice up -d --build
```

SPA admin: http://localhost:8090 (mesma origem para `/bff-admin`). Login: `admin@teste.com` e a senha de `SEED_ADMIN_SENHA`.

### Health

```bash
curl -fsS http://localhost:8081/autenticacao/health
curl -fsS http://localhost:8082/upload/health
curl -fsS http://localhost:8083/processamento/health
curl -fsS http://localhost:8084/bff/health
curl -fsS http://localhost:8085/notificacao/health
curl -fsS http://localhost:8087/health
curl -fsS http://localhost:8088/assinatura/health
curl -fsS http://localhost:8089/bff-admin/health
# profile backoffice:
curl -fsS http://localhost:8090/health
```

UI dos emuladores: http://localhost:9090 (buckets + tópicos; use as subscriptions `debug-*` para puxar mensagens).

### BDD Reqnroll

Com o compose no ar:

```bash
dotnet test tests/Bdd/E2e.Bdd.csproj -c Release
```

Cenários: auth, upload (triagem/thumbs), processamento (sucesso, cancelamento, paralelo), **BFF** (auth/upload/progresso/download/cancel via `/bff`), **notificação** (outbox stub: sucesso / falha de triagem / sem e-mail em cancelamento) e **backoffice** (login com `role=admin`, listagem, troca de plano, 403 para usuário comum e 401 sem token), com fixture `tests/Bdd/Fixtures/sample.mp4`. Assertivas de e-mail leem `email_outbox` no Postgres (`EMAIL_USE_STUB=true` por padrão; sem SendGrid no CI). A senha do admin vem de `SEED_ADMIN_SENHA` no ambiente ou no `.env`.

E-mail real (SendGrid) só no compose local: no `.env` (não versionado) defina `EMAIL_USE_STUB=false`, `SENDGRID_API_KEY` e `SENDGRID_EMAIL` (remetente verificado) e suba de novo `notificacao` / `notificacao-worker`. CI e BDD continuam no stub.

### Requestly

[`docs/requestly/`](docs/requestly/): collection do compose + environments compartilhados em [`environments/fiap-x.requestly.json`](docs/requestly/environments/fiap-x.requestly.json) (`Docker` / `Local` / `GCP`; `authBaseUrl`, `uploadBaseUrl`, `processamentoBaseUrl`, `bffBaseUrl`, `notificacaoBaseUrl`, `webBaseUrl`, `assinaturaBaseUrl`, `bffAdminBaseUrl`, `webAdminBaseUrl`, `token`, `adminToken`, …).

### Parar

```bash
./scripts/compose.sh down
# volume do Postgres: ./scripts/compose.sh down -v
```

## Janela GCP (`demo-up` / `demo-down`)

Workflows **manuais** que disparam, via `gh`, os `tf-apply` / `tf-destroy` / `deploy` dos outros repos e esperam o resultado. Uso sob demanda para controlar custo.

| Workflow | Fases |
|----------|-------|
| [`demo-up`](.github/workflows/demo-up.yml) | **infra** (`infra-k8s` ∥ `infra-events`) → **tf-servicos** (incl. `web` e `web-admin`) → **deploy** (`assinatura` → core → `bff` ∥ `bff-admin` → publish-gcs de `web` ∥ `web-admin`) → **smoke** |
| [`demo-down`](.github/workflows/demo-down.yml) | **k8s** (`infra-k8s`) → **tf-servicos** (todos em paralelo, incl. `web` e `web-admin`) → **infra** (`infra-events`) |

Ordem do deploy:

1. `assinatura-service` — o `autenticacao` cria a assinatura do administrador no startup e não sobe sem ele.
2. Core em paralelo: `autenticacao-service`, `upload-service`, `processamento-service`, `notificacao-service`.
3. `bff-service` e `bff-admin-service`.
4. `publish-gcs` do `web` e do `web-admin`.

Smoke: HTTPS em `/bff/health`, `/bff-admin/health`, `www` e `admin`, mais o redirect apex→`www`.

A senha do administrador na janela é gerada pelo Terraform do `autenticacao-service`, na chave `SeedAdmin__Senha` do secret `autenticacao-service-app-config` (Secret Manager).

Sempre rode **`demo-down`** após o smoke: o Cloud SQL e os load balancers do `web` e do `web-admin` têm custo fixo.

### Smoke KEDA (`processamento-worker`)

Após `demo-up` (operator no `infra-k8s` + ScaledObject no deploy do `processamento-service`):

```bash
gcloud container clusters get-credentials fiap-x-gke --region us-central1 --dns-endpoint
kubectl get pods -n keda
kubectl get scaledobject,triggerauthentication -n fiap-x
kubectl get deploy processamento-api processamento-worker-inbox processamento-worker -n fiap-x
```

- Fila vazia: `processamento-worker` em **0** réplicas; `processamento-worker-inbox` permanece **1**.
- Após upload que gera handoff (`Enfileirado`): o ScaledObject sobe o worker (até 10); o job conclui e, com cooldown, volta a 0.
- Canon: [ADR 007](https://github.com/fiap-x-vcosta/docs/blob/main/adrs/007-keda-processamento-worker.md).

### Secret

| Nome | Onde | Papel |
|------|------|--------|
| `DEMO_ORCHESTRATOR_PAT` | só neste repo | PAT fine-grained: Actions read/write nos repos orquestrados (`infra-k8s`, `infra-events`, os sete serviços, `web` e `web-admin`) + `contents:read` no [`web`](https://github.com/fiap-x-vcosta/web) (CI checkout do build context) |

```bash
# Na UI do repo e2e: Actions → demo-up / demo-down → Run workflow
```

## Serviços no e2e (incremental)

O e2e cresce conforme os repos existem. Estado atual:

| Stack / serviço | Papel no e2e |
|-----------------|--------------|
| [`infra-k8s`](https://github.com/fiap-x-vcosta/infra-k8s) | Cluster Autopilot, Gateway, WI, DNS da janela + operator KEDA (`demo-up`) |
| [`infra-events`](https://github.com/fiap-x-vcosta/infra-events) | Tópicos Pub/Sub (`demo-up`) |
| [`autenticacao-service`](https://github.com/fiap-x-vcosta/autenticacao-service) | Compose + BDD + smoke GCP (health in-cluster) |
| [`upload-service`](https://github.com/fiap-x-vcosta/upload-service) | Compose API+worker + BDD triagem/thumbs + smoke GCP |
| [`processamento-service`](https://github.com/fiap-x-vcosta/processamento-service) | Compose API + worker-inbox + worker; BDD handoff/sucesso/cancelamento/paralelo; smoke KEDA na janela GCP |
| [`bff-service`](https://github.com/fiap-x-vcosta/bff-service) | Compose PathBase `/bff` + Redis + BDD borda pública + smoke GCP (deploy após deps) |
| [`notificacao-service`](https://github.com/fiap-x-vcosta/notificacao-service) | Compose API+worker + BDD outbox stub + smoke GCP (e-mail real na janela) |
| [`web`](https://github.com/fiap-x-vcosta/web) | Compose nginx `:8087` + Requestly `webBaseUrl` + TF GCS/LB/CDN + `publish-gcs` no `demo-up` |
| [`assinatura-service`](https://github.com/fiap-x-vcosta/assinatura-service) | Compose `:8088` + BDD (assinatura no registro, limites do plano) + smoke GCP (primeiro deploy da janela) |
| [`bff-admin-service`](https://github.com/fiap-x-vcosta/bff-admin-service) | Compose `:8089` PathBase `/bff-admin` + BDD backoffice + smoke GCP (`/bff-admin/health`) |
| [`web-admin`](https://github.com/fiap-x-vcosta/web-admin) | Compose profile `backoffice` nginx `:8090` + Requestly `webAdminBaseUrl` + TF GCS/LB/CDN + `publish-gcs` no `demo-up` |

## Layout

| Peça | Papel |
|------|--------|
| `docker-compose.yml` | Sistema + dependências locais (`assinatura` e `bff-admin` no stack default); profile `backoffice` (`web-admin`) |
| `scripts/` | JWT, compose, init Postgres, `gh-dispatch-wait` (Pub/Sub init no compose) |
| `tests/Bdd/` | Reqnroll (pt-BR) + fixture MP4 |
| `e2e.sln` | Solution do BDD |
| `docs/requestly/` | Collections e environments compartilhados |
| `.github/workflows/ci.yml` | WIF + compose AR (cache por digest) + BDD |
| `.github/workflows/demo-up.yml` / `demo-down.yml` | Orquestradores GCP manuais |
| `.github/workflows/demo-phase-*.yml` | Matrix por repo |
| `.cursor/rules/` | Regras para agentes |
