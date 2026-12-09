# Requestly — e2e

Collections do compose local e **environments compartilhados** da org. Detalhe por serviço continua nos respectivos repositórios (ex. [`autenticacao-service/docs/requestly`](https://github.com/fiap-x-vcosta/autenticacao-service/tree/main/docs/requestly), [`upload-service/docs/requestly`](https://github.com/fiap-x-vcosta/upload-service/tree/main/docs/requestly)).

| Arquivo | Uso |
|---------|-----|
| [`sistema.requestly.json`](sistema.requestly.json) | Contrato atual do compose e2e (`autenticacao` + `upload` + `processamento` + `bff`) |
| [`environments/fiap-x.requestly.json`](environments/fiap-x.requestly.json) | Environments **Docker** / **Local** (único arquivo; vars por serviço) |

## Environments

Importe **uma vez** `environments/fiap-x.requestly.json`. Collections dos serviços **não** trazem `environments` (evita duplicar Docker/Local a cada reimport).

| Nome | Vars principais | Quando |
|------|-----------------|--------|
| **Docker** | `authBaseUrl=:8081`, `uploadBaseUrl=:8082`, `processamentoBaseUrl=:8083`, `bffBaseUrl=:8084/bff` | Compose de cada serviço / e2e |
| **Local** | bases em `:8080`; `bffBaseUrl=:8084/bff` | `dotnet run` (um serviço por vez na porta padrão) |

Variáveis compartilhadas: `token`, `userId`, `videoId`, `serviceAuthKey`, `bffBaseUrl`.

Login/registro no `autenticacao-service` (ou via `bff`) grava `token` no environment ativo — `upload` / `bff` reutilizam o mesmo `token`.

`serviceAuthKey` deve coincidir com `SERVICE_AUTH_KEY` do `.env` (`local-service-auth-key-change-me` por padrão).

## Importar

1. [Requestly API Client](https://requestly.com/) → **Import → Requestly**
2. Importe `environments/fiap-x.requestly.json`
3. Importe as collections desejadas (`sistema.requestly.json` e/ou as dos serviços)
4. Selecione **Docker** (ou **Local**)
5. Rode health → registro/login no auth → upload/list/thumbs → progresso SystemApi no processamento
