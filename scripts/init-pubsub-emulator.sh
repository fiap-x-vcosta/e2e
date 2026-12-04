#!/bin/sh
set -eu

# Emulator HTTP API (mais estável que `gcloud pubsub` neste container).
HOST="${PUBSUB_EMULATOR_HOST:-pubsub:8085}"
PROJECT="${PUBSUB_PROJECT_ID:-local-e2e}"
BASE="http://${HOST}/v1/projects/${PROJECT}"

echo "Waiting for Pub/Sub emulator at ${HOST}..."
i=0
while [ "$i" -lt 60 ]; do
  if curl -fsS "${BASE}/topics" >/dev/null 2>&1; then
    break
  fi
  i=$((i + 1))
  sleep 1
done
curl -fsS "${BASE}/topics" >/dev/null

create_topic() {
  topic="$1"
  code="$(curl -s -o /dev/null -w '%{http_code}' -X PUT "${BASE}/topics/${topic}" || true)"
  case "$code" in
    200|409) ;;
    *)
      echo "failed to create topic ${topic}: HTTP ${code}" >&2
      exit 1
      ;;
  esac
}

create_subscription() {
  sub="$1"
  topic="$2"
  code="$(curl -s -o /dev/null -w '%{http_code}' -X PUT "${BASE}/subscriptions/${sub}" \
    -H "Content-Type: application/json" \
    -d "{\"topic\":\"projects/${PROJECT}/topics/${topic}\"}" || true)"
  case "$code" in
    200|409) ;;
    *)
      echo "failed to create subscription ${sub}: HTTP ${code}" >&2
      exit 1
      ;;
  esac
}

# Catálogo docs/eventos — tópicos; subscriptions dos consumidores presentes.
for topic in \
  upload-video-atualizado \
  processamento-video-atualizado \
  cancelamento-solicitado
do
  create_topic "$topic"
done

create_subscription "upload-processamento-video-atualizado" "processamento-video-atualizado"

echo "Pub/Sub emulator topics and subscriptions ready."
