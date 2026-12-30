# Requestly — e2e

Collections do compose local e **environments compartilhados** da org. Detalhe por serviço continua nos respectivos repositórios (ex. [`autenticacao-service/docs/requestly`](https://github.com/fiap-x-vcosta/autenticacao-service/tree/main/docs/requestly), [`upload-service/docs/requestly`](https://github.com/fiap-x-vcosta/upload-service/tree/main/docs/requestly)).

| Arquivo | Uso |
|---------|-----|
| [`sistema.requestly.json`](sistema.requestly.json) | Contrato atual do compose e2e (`autenticacao` + `upload` + `processamento` + `bff` + `notificacao` + `web`) |
| [`environments/fiap-x.requestly.json`](environments/fiap-x.requestly.json) | Environments **Docker** / **Local** / **GCP** (único arquivo; vars por serviço, incl. `assinaturaBaseUrl`, `bffAdminBaseUrl`, `webAdminBaseUrl` em Docker/Local) |

## Environments

Importe **uma vez** `environments/fiap-x.requestly.json`. Collections dos serviços **não** trazem `environments` (evita duplicar Docker/Local/GCP a cada reimport).

| Nome | Vars principais | Quando |
|------|-----------------|--------|
| **Docker** | `authBaseUrl=:8081`, `uploadBaseUrl=:8082`, `processamentoBaseUrl=:8083`, `bffBaseUrl=:8084/bff`, `notificacaoBaseUrl=:8085`, `webBaseUrl=:8087`, `assinaturaBaseUrl=:8088`, `bffAdminBaseUrl=:8089/bff-admin`, `webAdminBaseUrl=:8090` | Compose de cada serviço / e2e (`bff-admin` e `web-admin` no profile `backoffice`) |
| **Local** | bases em `:8080`; `bffBaseUrl=:8084/bff`; `webBaseUrl=:5173`; `assinaturaBaseUrl=:8088`; `bffAdminBaseUrl=:8089/bff-admin`; `webAdminBaseUrl=:5174` | `dotnet run` / `npm run dev` |
| **GCP** | `bffBaseUrl=https://api.vcosta-fiap.online/bff`; `webBaseUrl=https://www.vcosta-fiap.online` | Janela `demo-up` — API `/bff` + front CDN |

Variáveis compartilhadas: `token`, `userId`, `videoId`, `serviceAuthKey`, `bffBaseUrl`, `notificacaoBaseUrl`, `webBaseUrl`, `assinaturaBaseUrl`, `bffAdminBaseUrl`, `webAdminBaseUrl`.

No **GCP**, use a collection do [`bff-service`](https://github.com/fiap-x-vcosta/bff-service/tree/main/docs/requestly) (`bffBaseUrl`) e abra o front em `webBaseUrl`. `authBaseUrl` / `uploadBaseUrl` / `processamentoBaseUrl` / `notificacaoBaseUrl` não têm rota pública (Gateway só `/bff`); `sistema.requestly.json` e SystemApi (`serviceAuthKey`) ficam para Docker/Local. E-mail real: compose e2e com `EMAIL_USE_STUB=false` + `SENDGRID_*` no `.env` (ou compose do `notificacao-service`); CI/BDD ficam no stub.

Login/registro no `autenticacao-service` (ou via `bff`) grava `token` no environment ativo — `upload` / `bff` reutilizam o mesmo `token`.

`serviceAuthKey` no Docker/Local deve coincidir com `SERVICE_AUTH_KEY` do `.env` (`local-service-auth-key-change-me` por padrão). No GCP fica vazio (SystemApi não é público).

## Importar

1. [Requestly API Client](https://requestly.com/) → **Import → Requestly**
2. Importe `environments/fiap-x.requestly.json`
3. Importe as collections desejadas (`sistema.requestly.json`, `bff.requestly.json` e/ou as dos serviços)
4. Selecione **Docker**, **Local** ou **GCP**
5. Docker/Local: health → registro/login → upload/list → progresso. GCP: collection do `bff` (health → auth → vídeos)