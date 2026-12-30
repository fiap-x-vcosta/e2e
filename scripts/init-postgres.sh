#!/bin/bash
set -euo pipefail

psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" <<-EOSQL
  SELECT 'CREATE DATABASE autenticacao'
  WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'autenticacao')\gexec
  SELECT 'CREATE DATABASE upload'
  WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'upload')\gexec
  SELECT 'CREATE DATABASE processamento'
  WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'processamento')\gexec
  SELECT 'CREATE DATABASE notificacao'
  WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'notificacao')\gexec
  SELECT 'CREATE DATABASE assinatura'
  WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'assinatura')\gexec
EOSQL
