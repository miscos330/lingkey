#!/usr/bin/env bash
# Back up a QilingGate deployment into deploy/backups/qiling-backup-<timestamp>.tar.gz
#
#   ./deploy/backup.sh
#
# The archive contains deploy/.env (with QILING_PEPPER), the /data volume (SQLite database
# and encrypted signing keyring) and, when PostgreSQL is enabled, a pg_dump of the database.
# The gate is paused for a few seconds so the SQLite files are copied consistently.
# Treat archives as secrets: anyone holding one can mint valid license keys.
set -euo pipefail

DEPLOY_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
COMPOSE=(docker compose -f "$DEPLOY_DIR/docker-compose.yml")
BACKUP_DIR="${QILING_BACKUP_DIR:-$DEPLOY_DIR/backups}"
STAMP="$(date -u +%Y%m%d-%H%M%S)"
WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT

[ -f "$DEPLOY_DIR/.env" ] || { echo "deploy/.env not found; nothing to back up." >&2; exit 1; }

uses_postgres() { grep -Eq '^QILING_STORAGE=postgres' "$DEPLOY_DIR/.env"; }

umask 077
mkdir -p "$BACKUP_DIR" "$WORK/vol"
chmod 777 "$WORK/vol"   # writable by the non-root user inside the gate image
cp "$DEPLOY_DIR/.env" "$WORK/env"

if uses_postgres; then
  echo "Dumping PostgreSQL..."
  "${COMPOSE[@]}" exec -T postgres pg_dump -U qiling -d qiling_gate -Fc > "$WORK/postgres.dump"
fi

echo "Pausing qiling-gate to copy /data consistently..."
"${COMPOSE[@]}" stop qiling-gate >/dev/null
restart_gate() { "${COMPOSE[@]}" start qiling-gate >/dev/null || true; }
trap 'restart_gate; rm -rf "$WORK"' EXIT

# Archive /data from inside the image (as its non-root owner) into a single file.
"${COMPOSE[@]}" run --rm --no-deps -T --entrypoint sh -v "$WORK/vol:/backup" qiling-gate \
  -c 'tar -C /data -czf /backup/data.tar.gz . && chmod 644 /backup/data.tar.gz'
cp "$WORK/vol/data.tar.gz" "$WORK/data.tar.gz"
rm -rf "$WORK/vol"

restart_gate
trap 'rm -rf "$WORK"' EXIT
echo "qiling-gate restarted."

ARCHIVE="$BACKUP_DIR/qiling-backup-$STAMP.tar.gz"
tar -C "$WORK" -czf "$ARCHIVE" .
chmod 600 "$ARCHIVE"
echo "Backup written: $ARCHIVE"
echo "Copy it off this server (and keep it private)."
