#!/usr/bin/env bash
set -euo pipefail

usage() {
  echo "usage: $0 <repo> <workflow-file>" >&2
  exit 2
}

[[ $# -eq 2 ]] || usage

repo="$1"
workflow="$2"
org="${ORG:-fiap-x-vcosta}"
full="${org}/${repo}"
poll_seconds="${POLL_SECONDS:-20}"
# Garante que o gh não resolva o repo do checkout (e2e) no lugar do alvo.
export GH_REPO="$full"

before="$(gh run list --workflow "$workflow" --limit 1 --json databaseId --jq '.[0].databaseId // empty')"

gh workflow run "$workflow"

run_id=""
# ~10 min para o run aparecer na listagem
attempts=$(( 600 / poll_seconds ))
for _ in $(seq 1 "$attempts"); do
  candidate="$(gh run list --workflow "$workflow" --limit 1 --json databaseId --jq '.[0].databaseId // empty')"
  if [[ -n "$candidate" && "$candidate" != "$before" ]]; then
    run_id="$candidate"
    break
  fi
  sleep "$poll_seconds"
done

if [[ -z "$run_id" ]]; then
  echo "não apareceu run novo para ${full} / ${workflow}" >&2
  exit 1
fi

echo "watching ${full} ${workflow} run ${run_id} (interval ${poll_seconds}s)"

# Espera o GET do run estabilizar (404 transitório após o dispatch) e conclui via API —
# evita gh run watch apontar para o repo do checkout (Actions) ou falhar no primeiro 404.
visible=0
for _ in $(seq 1 "$attempts"); do
  if gh api "repos/${full}/actions/runs/${run_id}" --jq '.id' >/dev/null 2>&1; then
    visible=1
    break
  fi
  sleep "$poll_seconds"
done

if [[ "$visible" -ne 1 ]]; then
  echo "run ${run_id} não ficou visível em repos/${full}/actions/runs" >&2
  exit 1
fi

# Sem teto curto: stacks TF/deploy da demo podem passar de 1h.
# status + conclusion no mesmo GET (evita race: completed com conclusion ainda null).
while true; do
  read -r status conclusion < <(
    gh api "repos/${full}/actions/runs/${run_id}" --jq '[.status, (.conclusion // "")] | @tsv'
  )
  echo "run ${run_id}: status=${status} conclusion=${conclusion:-pending}"
  if [[ "$status" == "completed" ]]; then
    if [[ -z "$conclusion" ]]; then
      sleep "$poll_seconds"
      continue
    fi
    if [[ "$conclusion" == "success" ]]; then
      exit 0
    fi
    echo "run ${run_id} concluído com conclusion=${conclusion}" >&2
    exit 1
  fi
  sleep "$poll_seconds"
done
