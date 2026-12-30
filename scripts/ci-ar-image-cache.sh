#!/usr/bin/env bash
# Cache de imagens do Artifact Registry no CI (save/load).
# Key = digests de :latest — muda no AR sem alterar código do e2e.
set -euo pipefail

SERVICES=(
  autenticacao-service
  upload-service
  processamento-service
  bff-service
  notificacao-service
  assinatura-service
  bff-admin-service
)

require_env() {
  local missing=()
  for name in GCP_PROJECT_ID GCP_REGION GCP_AR_REPOSITORY; do
    [[ -n "${!name:-}" ]] || missing+=("$name")
  done
  if ((${#missing[@]} > 0)); then
    echo "env faltando: ${missing[*]}" >&2
    exit 1
  fi
}

image_ref() {
  local svc="$1"
  printf '%s-docker.pkg.dev/%s/%s/%s:%s\n' \
    "${GCP_REGION}" "${GCP_PROJECT_ID}" "${GCP_AR_REPOSITORY}" "${svc}" "${IMAGE_TAG:-latest}"
}

all_refs() {
  local svc
  for svc in "${SERVICES[@]}"; do
    image_ref "${svc}"
  done
}

resolve_digest() {
  local ref="$1" digest=""
  digest="$(gcloud artifacts docker images describe "${ref}" --format='value(image_summary.digest)' 2>/dev/null || true)"
  if [[ -z "${digest}" ]]; then
    digest="$(
      docker buildx imagetools inspect "${ref}" --format '{{json .}}' \
        | python3 -c 'import json,sys; d=json.load(sys.stdin); print((d.get("manifest") or {}).get("digest") or "")'
    )"
  fi
  printf '%s' "${digest}"
}

cmd_digests() {
  require_env
  local svc ref digest digests=()
  for svc in "${SERVICES[@]}"; do
    ref="$(image_ref "${svc}")"
    digest="$(resolve_digest "${ref}")"
    [[ -n "${digest}" ]] || {
      echo "digest vazio para ${ref}" >&2
      exit 1
    }
    echo "${svc} ${digest}" >&2
    digests+=("${digest}")
  done
  printf '%s\n' "${digests[@]}" | sha256sum | awk '{print $1}'
}

cmd_save() {
  require_env
  local out="${1:?usage: save <tar-path>}"
  local refs=()
  mapfile -t refs < <(all_refs)
  mkdir -p "$(dirname "${out}")"
  docker save -o "${out}" "${refs[@]}"
  ls -lh "${out}" >&2
}

cmd_load() {
  local tar="${1:?usage: load <tar-path>}"
  docker load -i "${tar}"
}

usage() {
  cat >&2 <<'EOF'
usage: ci-ar-image-cache.sh digests|save <tar>|load <tar>
EOF
  exit 2
}

main() {
  local cmd="${1:-}"
  shift || true
  case "${cmd}" in
    digests) cmd_digests "$@" ;;
    save) cmd_save "$@" ;;
    load) cmd_load "$@" ;;
    *) usage ;;
  esac
}

main "$@"
