#!/usr/bin/env bash
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
cd "$root"

if [[ ! -f .env ]]; then
  echo "Falta .env — rode ./scripts/setup-local-jwt.sh primeiro." >&2
  exit 1
fi

if [[ ! -f .local/jwt/private.pem ]]; then
  echo "Falta .local/jwt/private.pem — rode ./scripts/setup-local-jwt.sh primeiro." >&2
  exit 1
fi

# PEM com newlines reais (ImportFromPem / JwtIssuer). Não coloque o corpo no .env.
export JWT_SIGNING_KEY_PEM
JWT_SIGNING_KEY_PEM="$(cat .local/jwt/private.pem)"

use_backoffice=0
next_is_profile=0
for arg in "$@"; do
  if [[ "$next_is_profile" -eq 1 ]]; then
    [[ "$arg" == "backoffice" ]] && use_backoffice=1
    next_is_profile=0
    continue
  fi
  case "$arg" in
    --profile=backoffice) use_backoffice=1 ;;
    --profile) next_is_profile=1 ;;
  esac
done

if [[ "${COMPOSE_PROFILES:-}" == *backoffice* ]]; then
  use_backoffice=1
fi

compose_args=(--env-file .env)
if [[ "$use_backoffice" -eq 1 ]]; then
  compose_args+=(-f docker-compose.yml -f docker-compose.backoffice.yml)
fi

exec docker compose "${compose_args[@]}" "$@"
