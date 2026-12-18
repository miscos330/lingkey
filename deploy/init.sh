#!/usr/bin/env bash
# Generate deploy/.env with fresh secrets for a LingKey production deployment.
#
#   ./deploy/init.sh <domain> [--postgres] [--force]
#
#   <domain>     Public domain name pointing at this server (e.g. gate.example.com).
#                Use "localhost" to try the stack locally with a self-signed certificate.
#   --postgres   Use PostgreSQL 17 instead of the default SQLite.
#   --force      Overwrite an existing deploy/.env (DANGEROUS: the old pepper is lost).
set -euo pipefail

DEPLOY_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ENV_FILE="$DEPLOY_DIR/.env"
EXAMPLE="$DEPLOY_DIR/.env.example"

usage() { sed -n '2,10p' "${BASH_SOURCE[0]}" | sed 's/^# \{0,1\}//'; exit 1; }

DOMAIN=""
USE_POSTGRES=0
FORCE=0
for arg in "$@"; do
  case "$arg" in
    --postgres) USE_POSTGRES=1 ;;
    --force) FORCE=1 ;;
    -h|--help) usage ;;
    -*) echo "Unknown option: $arg" >&2; usage ;;
    *) DOMAIN="$arg" ;;
  esac
done
[ -n "$DOMAIN" ] || usage

if [[ ! "$DOMAIN" =~ ^[A-Za-z0-9]([A-Za-z0-9.-]*[A-Za-z0-9])?$ ]]; then
  echo "Invalid domain: $DOMAIN" >&2
  exit 1
fi

if [ -f "$ENV_FILE" ] && [ "$FORCE" -ne 1 ]; then
  echo "deploy/.env already exists. Refusing to overwrite it: it holds LINGKEY_PEPPER, and losing" >&2
  echo "the pepper makes every issued license key unusable. Use --force only on a fresh install." >&2
  exit 1
fi

command -v openssl >/dev/null 2>&1 || { echo "openssl is required" >&2; exit 1; }

rand_b64() { openssl rand -base64 "$1" | tr -d '\n'; }
rand_pw()  { openssl rand -base64 48 | tr -dc 'A-Za-z0-9' | head -c "$1"; }

PEPPER="base64:$(rand_b64 32)"
ADMIN_PASSWORD="$(rand_pw 24)"
METRICS_TOKEN="$(rand_pw 40)"

# set_kv KEY VALUE: replace "KEY=..." or "# KEY=..." in .env, or append it.
set_kv() {
  local key="$1" value="$2" tmp
  tmp="$(mktemp)"
  awk -v k="$key" -v v="$value" '
    BEGIN { done = 0 }
    $0 ~ "^#? ?" k "=" && !done { print k "=" v; done = 1; next }
    { print }
    END { if (!done) print k "=" v }
  ' "$ENV_FILE" > "$tmp"
  cat "$tmp" > "$ENV_FILE"
  rm -f "$tmp"
}

umask 077
cp "$EXAMPLE" "$ENV_FILE"
chmod 600 "$ENV_FILE"

set_kv LINGKEY_DOMAIN "$DOMAIN"
set_kv LINGKEY_PEPPER "$PEPPER"
set_kv LINGKEY_ADMIN_PASSWORD "$ADMIN_PASSWORD"
set_kv LINGKEY_METRICS_TOKEN "$METRICS_TOKEN"
set_kv LINGKEY_TRUSTED_PROXIES "private"

if [ "$USE_POSTGRES" -eq 1 ]; then
  PG_PASSWORD="$(rand_pw 32)"
  set_kv COMPOSE_PROFILES "postgres"
  set_kv POSTGRES_PASSWORD "$PG_PASSWORD"
  set_kv LINGKEY_STORAGE "postgres"
  set_kv LINGKEY_POSTGRES_DSN "Host=postgres;Port=5432;Database=qiling_gate;Username=qiling;Password=$PG_PASSWORD"
fi

cat <<MSG
Created deploy/.env (mode 600).

  Domain:          https://$DOMAIN
  Storage:         $([ "$USE_POSTGRES" -eq 1 ] && echo "PostgreSQL 17" || echo "SQLite")
  Admin user:      admin
  Admin password:  $ADMIN_PASSWORD

IMPORTANT: back up deploy/.env now and keep it somewhere safe and private.
It contains LINGKEY_PEPPER; without it, the database backups cannot be used.

Next:
  docker compose -f deploy/docker-compose.yml up -d
  docker compose -f deploy/docker-compose.yml ps
MSG
