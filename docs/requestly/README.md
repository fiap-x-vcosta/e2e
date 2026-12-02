# Requestly — e2e

Collections do compose local. Detalhe por serviço continua nos respectivos repositórios (ex. [`autenticacao-service/docs/requestly`](https://github.com/fiap-x-vcosta/autenticacao-service/tree/main/docs/requestly)).

| Arquivo | Uso |
|---------|-----|
| [`sistema.requestly.json`](sistema.requestly.json) | Contrato atual do compose (`autenticacao`) |
| [`environments/docker.requestly.json`](environments/docker.requestly.json) | Environment **Docker** (`localhost:8081`) |

## Environments

| Nome | URL | Quando |
|------|-----|--------|
| **Docker** | `http://localhost:8081` | `./scripts/compose.sh up -d` |

## Importar

1. [Requestly API Client](https://requestly.com/) → **Import → Requestly**
2. Importe `sistema.requestly.json` e/ou `environments/docker.requestly.json`
3. Selecione **Docker**
4. Rode health → registro (e-mail único) → login → JWKS → e-mail SystemApi

`serviceAuthKey` no environment Docker deve coincidir com `SERVICE_AUTH_KEY` do `.env` do compose (`local-service-auth-key-change-me` por padrão).
