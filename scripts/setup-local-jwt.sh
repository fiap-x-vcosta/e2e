#!/usr/bin/env bash
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
dir="$root/.local/jwt"
mkdir -p "$dir"

if [[ ! -f "$dir/private.pem" ]]; then
  openssl genrsa -out "$dir/private.pem" 2048
  openssl rsa -in "$dir/private.pem" -pubout -out "$dir/public.pem"
  chmod 600 "$dir/private.pem"
  echo "Par RSA de teste criado em $dir (não versionado)."
else
  echo "Par RSA já existe em $dir — mantido."
  if [[ ! -f "$dir/public.pem" ]]; then
    openssl rsa -in "$dir/private.pem" -pubout -out "$dir/public.pem"
  fi
fi

env_file="$root/.env"
if [[ ! -f "$env_file" ]]; then
  GCP_REGION="${GCP_REGION:-us-central1}"
  GCP_PROJECT_ID="${GCP_PROJECT_ID:-fiap-x-vcosta}"
  GCP_AR_REPOSITORY="${GCP_AR_REPOSITORY:-fiap-x}"
  IMAGE_TAG="${IMAGE_TAG:-latest}"

  cat >"$env_file" <<EOF
ASPNETCORE_ENVIRONMENT=Development

GCP_REGION=${GCP_REGION}
GCP_PROJECT_ID=${GCP_PROJECT_ID}
GCP_AR_REPOSITORY=${GCP_AR_REPOSITORY}
IMAGE_TAG=${IMAGE_TAG}

WEB_BUILD_CONTEXT=../web
ASSINATURA_BUILD_CONTEXT=../assinatura-service

AUTENTICACAO_BUILD_CONTEXT=../autenticacao-service
BFF_ADMIN_BUILD_CONTEXT=../bff-admin-service
WEB_ADMIN_BUILD_CONTEXT=../web-admin

SEED_ADMIN_EMAIL=admin@teste.com
SEED_ADMIN_SENHA=

NUGET_AUTH_TOKEN=

POSTGRES_USER=postgres
POSTGRES_PASSWORD=postgres
POSTGRES_DB=postgres

PUBSUB_PROJECT_ID=local-e2e

SERVICE_AUTH_KEY=local-service-auth-key-change-me

JWT_ISSUER=autenticacao-service
JWT_AUDIENCE=fiap-x
JWT_KEY_ID=autenticacao-2026

# JWT_SIGNING_KEY_PEM: exportado por ./scripts/compose.sh a partir de .local/jwt/

# Notificação: stub por padrão (CI/BDD). E-mail real só com EMAIL_USE_STUB=false + SendGrid.
EMAIL_USE_STUB=true
SENDGRID_EMAIL=
SENDGRID_API_KEY=

DD_API_KEY=
DD_SITE=datadoghq.com
EOF
  echo "Criado $env_file"
else
  echo "$env_file já existe — mantido."
fi

echo "Use ./scripts/compose.sh up -d (exporta JWT_SIGNING_KEY_PEM a partir de .local/jwt)."
echo "Antes: gcloud auth configure-docker \${GCP_REGION:-us-central1}-docker.pkg.dev"
