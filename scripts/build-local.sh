#!/usr/bin/env bash
# Builda imagens Docker a partir dos clones irmãos (código local) com as tags
# que o docker-compose.yml espera — sem pull do Artifact Registry.
#
# Uso:
#   ./scripts/build-local.sh              # todos os serviços + web
#   ./scripts/build-local.sh upload bff   # só alguns
#   ./scripts/build-local.sh --list
#
# Requer NUGET_AUTH_TOKEN (PAT read:packages) ou `gh auth` com token.
# Depois: ./scripts/compose.sh up -d --build   (sem pull)
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
cd "$root"

if [[ ! -f .env ]]; then
  echo "Falta .env — rode ./scripts/setup-local-jwt.sh primeiro." >&2
  exit 1
fi

# shellcheck disable=SC1091
set -a
# Valores do .env (GCP_*, IMAGE_TAG, WEB_BUILD_CONTEXT). JWT PEM fica no compose.sh.
source .env
set +a

: "${GCP_REGION:?GCP_REGION ausente no .env}"
: "${GCP_PROJECT_ID:?GCP_PROJECT_ID ausente no .env}"
: "${GCP_AR_REPOSITORY:?GCP_AR_REPOSITORY ausente no .env}"
IMAGE_TAG="${IMAGE_TAG:-latest}"
WEB_BUILD_CONTEXT="${WEB_BUILD_CONTEXT:-../web}"

img_prefix="${GCP_REGION}-docker.pkg.dev/${GCP_PROJECT_ID}/${GCP_AR_REPOSITORY}"
workspace="$(cd "$root/.." && pwd)"

declare -A REPO_BY_NAME=(
  [autenticacao]=autenticacao-service
  [autenticacao-service]=autenticacao-service
  [upload]=upload-service
  [upload-service]=upload-service
  [processamento]=processamento-service
  [processamento-service]=processamento-service
  [bff]=bff-service
  [bff-service]=bff-service
  [notificacao]=notificacao-service
  [notificacao-service]=notificacao-service
  [web]=web
)

DOTNET_SERVICES=(
  autenticacao-service
  upload-service
  processamento-service
  bff-service
  notificacao-service
)

usage() {
  cat <<EOF
Uso: $(basename "$0") [serviço...] [--list] [-h|--help]

Builda imagens locais com as tags do compose (${img_prefix}/<repo>:${IMAGE_TAG}).

Sem argumentos: autenticação, upload, processamento, bff, notificação e web.
Argumentos: nomes curtos ou de repo (ex. upload, bff-service, web).

Variáveis:
  NUGET_AUTH_TOKEN   PAT GitHub Packages (read:packages); senão tenta \`gh auth token\`
  WEB_BUILD_CONTEXT  clone do front (default: ${WEB_BUILD_CONTEXT})
EOF
}

resolve_nuget_token() {
  if [[ -n "${NUGET_AUTH_TOKEN:-}" ]]; then
    return 0
  fi
  if command -v gh >/dev/null 2>&1; then
    if token="$(gh auth token 2>/dev/null)" && [[ -n "$token" ]]; then
      NUGET_AUTH_TOKEN="$token"
      export NUGET_AUTH_TOKEN
      echo "NUGET_AUTH_TOKEN obtido via gh auth token."
      return 0
    fi
  fi
  echo "Defina NUGET_AUTH_TOKEN (PAT read:packages) ou autentique o gh CLI." >&2
  exit 1
}

build_dotnet() {
  local repo="$1"
  local context="${workspace}/${repo}"
  local tag="${img_prefix}/${repo}:${IMAGE_TAG}"

  if [[ ! -f "${context}/Dockerfile" ]]; then
    echo "Dockerfile ausente: ${context}/Dockerfile" >&2
    exit 1
  fi

  echo "==> ${repo} → ${tag}"
  DOCKER_BUILDKIT=1 docker build \
    --secret id=nuget_token,env=NUGET_AUTH_TOKEN \
    -t "$tag" \
    "$context"
}

build_web() {
  local context="$WEB_BUILD_CONTEXT"
  if [[ "$context" != /* ]]; then
    context="${root}/${context}"
  fi
  context="$(cd "$context" && pwd)"

  if [[ ! -f "${context}/Dockerfile" ]]; then
    echo "Dockerfile ausente: ${context}/Dockerfile (ajuste WEB_BUILD_CONTEXT no .env)" >&2
    exit 1
  fi

  echo "==> web → fiap-x-web:local (context ${context})"
  DOCKER_BUILDKIT=1 docker build \
    --build-arg VITE_BFF_BASE_URL=/bff \
    -t fiap-x-web:local \
    "$context"
}

targets=()
list_only=0

while [[ $# -gt 0 ]]; do
  case "$1" in
    -h | --help)
      usage
      exit 0
      ;;
    --list)
      list_only=1
      shift
      ;;
    -*)
      echo "Opção desconhecida: $1" >&2
      usage >&2
      exit 1
      ;;
    *)
      key="$1"
      if [[ -z "${REPO_BY_NAME[$key]+x}" ]]; then
        echo "Serviço desconhecido: $key" >&2
        echo "Válidos: ${!REPO_BY_NAME[*]}" >&2
        exit 1
      fi
      targets+=("${REPO_BY_NAME[$key]}")
      shift
      ;;
  esac
done

if [[ "$list_only" -eq 1 ]]; then
  printf '%s\n' "${DOTNET_SERVICES[@]}" web
  exit 0
fi

if [[ ${#targets[@]} -eq 0 ]]; then
  targets=("${DOTNET_SERVICES[@]}" web)
fi

# Dedup preservando ordem
declare -A seen=()
unique=()
for t in "${targets[@]}"; do
  if [[ -z "${seen[$t]+x}" ]]; then
    seen[$t]=1
    unique+=("$t")
  fi
done
targets=("${unique[@]}")

needs_nuget=0
for t in "${targets[@]}"; do
  if [[ "$t" != web ]]; then
    needs_nuget=1
    break
  fi
done

if [[ "$needs_nuget" -eq 1 ]]; then
  resolve_nuget_token
fi

export DOCKER_BUILDKIT=1

echo "Workspace: ${workspace}"
echo "Tag AR local: ${img_prefix}/<serviço>:${IMAGE_TAG}"
echo "Alvos: ${targets[*]}"
echo

for t in "${targets[@]}"; do
  if [[ "$t" == web ]]; then
    build_web
  else
    build_dotnet "$t"
  fi
done

echo
echo "OK. Suba sem pull do AR:"
echo "  ./scripts/compose.sh up -d --build"
echo "(--build cobre gcs-finalize-proxy e rebuild do web se o context mudou)"
