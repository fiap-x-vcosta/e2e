# Requestly — e2e

Collections do compose local e **environments compartilhados** da org. Detalhe por serviço continua nos respectivos repositórios (ex. [`autenticacao-service/docs/requestly`](https://github.com/fiap-x-vcosta/autenticacao-service/tree/main/docs/requestly), [`upload-service/docs/requestly`](https://github.com/fiap-x-vcosta/upload-service/tree/main/docs/requestly)).

| Arquivo | Uso |
|---------|-----|
| [`sistema.requestly.json`](sistema.requestly.json) | Contrato atual do compose e2e (`autenticacao` + `upload` + `processamento` + `bff` + `notificacao` + `web` + `assinatura` + `bff-admin`) |
| [`environments/fiap-x.requestly.json`](environments/fiap-x.requestly.json) | Environments **Docker** / **Local** / **GCP** (único arquivo; vars por serviço, incl. `assinaturaBaseUrl`, `bffAdminBaseUrl`, `webAdminBaseUrl`) |

## Environments

Importe **uma vez** `environments/fiap-x.requestly.json`. Collections dos serviços **não** trazem `environments` (evita duplicar Docker/Local/GCP a cada reimport).

| Nome | Vars principais | Quando |
|------|-----------------|--------|
| **Docker** | `authBaseUrl=:8081`, `uploadBaseUrl=:8082`, `processamentoBaseUrl=:8083`, `bffBaseUrl=:8084/bff`, `notificacaoBaseUrl=:8085`, `webBaseUrl=:8087`, `assinaturaBaseUrl=:8088`, `bffAdminBaseUrl=:8089/bff-admin`, `webAdminBaseUrl=:8090` | Compose de cada serviço / e2e (`web-admin` no profile `backoffice`) |
| **Local** | bases em `:8080`; `bffBaseUrl=:8084/bff`; `webBaseUrl=:5173`; `assinaturaBaseUrl=:8088`; `bffAdminBaseUrl=:8089/bff-admin`; `webAdminBaseUrl=:5174` | `dotnet run` / `npm run dev` |
| **GCP** | `bffBaseUrl=https://api.vcosta-fiap.online/bff`; `webBaseUrl=https://www.vcosta-fiap.online`; `bffAdminBaseUrl=https://api.vcosta-fiap.online/bff-admin`; `webAdminBaseUrl=https://admin.vcosta-fiap.online` | Janela `demo-up` — APIs `/bff` e `/bff-admin` + fronts CDN |

Variáveis compartilhadas: `token`, `adminToken`, `adminSenha`, `userId`, `videoId`, `serviceAuthKey`, `bffBaseUrl`, `notificacaoBaseUrl`, `webBaseUrl`, `assinaturaBaseUrl`, `bffAdminBaseUrl`, `webAdminBaseUrl`.

No **GCP**, use a collection do [`bff-service`](https://github.com/fiap-x-vcosta/bff-service/tree/main/docs/requestly) (`bffBaseUrl`) e a do [`bff-admin-service`](https://github.com/fiap-x-vcosta/bff-admin-service/tree/main/docs/requestly) (`bffAdminBaseUrl`); os fronts abrem em `webBaseUrl` e `webAdminBaseUrl`. `authBaseUrl` / `uploadBaseUrl` / `processamentoBaseUrl` / `notificacaoBaseUrl` / `assinaturaBaseUrl` não têm rota pública (Gateway só `/bff` e `/bff-admin`); `sistema.requestly.json` e SystemApi (`serviceAuthKey`) ficam para Docker/Local. E-mail real: compose e2e com `EMAIL_USE_STUB=false` + `SENDGRID_*` no `.env` (ou compose do `notificacao-service`); CI/BDD ficam no stub.

Login/registro no `autenticacao-service` (ou via `bff`) grava `token` no environment ativo — `upload` / `bff` reutilizam o mesmo `token`.

Na pasta `08-backoffice`, o login do admin grava `adminToken`, sem sobrescrever o `token` do usuário. Preencha `adminSenha` com a `SEED_ADMIN_SENHA` do `.env` (Docker/Local); não exporte o environment com esse valor.

`serviceAuthKey` no Docker/Local deve coincidir com `SERVICE_AUTH_KEY` do `.env` (`local-service-auth-key-change-me` por padrão). No GCP fica vazio (SystemApi não é público).

## Importar

1. [Requestly API Client](https://requestly.com/) → **Import → Requestly**
2. Importe `environments/fiap-x.requestly.json`
3. Importe as collections desejadas (`sistema.requestly.json`, `bff.requestly.json` e/ou as dos serviços)
4. Selecione **Docker**, **Local** ou **GCP**
5. Docker/Local: health → registro/login → upload/list → progresso → backoffice. GCP: collection do `bff` (health → auth → vídeos)