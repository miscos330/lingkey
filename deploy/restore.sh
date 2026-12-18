#!/usr/bin/env bash
# Restore a LingKey deployment from an archive created by deploy/backup.sh.
#
#   ./deploy/restore.sh <archive.tar.gz> [--yes]
#
# Replaces the current /data volume (and the PostgreSQL database, if enabled) with the archive's
# contents. If deploy/.env is missing, it is restored from the archive; if it exists, its
# LINGKEY_PEPPER must match the archive's, otherwise restored license keys would not validate.
set -euo pipefail

DEPLOY_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
COMPOSE=(docker compose -f "$DEPLOY_DIR/docker-compose.yml")

ARCHIVE="${1:-}"
[ -n "$ARCHIVE" ] && [ -f "$ARCHIVE" ] || { sed -n '2,8p' "${BASH_SOURCE[0]}" | sed 's/^# \{0,1\}//'; exit 1; }
ASSUME_YES=0
[ "${2:-}" = "--yes" ] && ASSUME_YES=1

WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT
tar -C "$WORK" -xzf "$ARCHIVE"
[ -f "$WORK/env" ] && [ -f "$WORK/data.tar.gz" ] || { echo "Not a LingKey backup archive." >&2; exit 1; }

pepper_of() { grep -E '^(LINGKEY|QILING)_PEPPER=' "$1" | head -n1 | cut -d= -f2-; }

if [ -f "$DEPLOY_DIR/.env" ]; then
  if [ "$(pepper_of "$DEPLOY_DIR/.env")" != "$(pepper_of "$WORK/env")" ]; then
    echo "LINGKEY_PEPPER in deploy/.env differs from the backup's." >&2
    echo "Move deploy/.env aside to restore the backup's configuration, then run this again." >&2
    exit 1
  fi
else
  (umask 077; cp "$WORK/env" "$DEPLOY_DIR/.env")
  echo "Restored deploy/.env from the backup."
fi

if [ "$ASSUME_YES" -ne 1 ]; then
  read -r -p "This REPLACES the current LingKey data. Continue? [y/N] " answer
  case "$answer" in y|Y|yes|YES) ;; *) echo "Aborted."; exit 1 ;; esac
fi

uses_postgres() { grep -Eq '^(LINGKEY|QILING)_STORAGE=postgres' "$DEPLOY_DIR/.env"; }

"${COMPOSE[@]}" stop lingkey >/dev/null 2>&1 || true

mkdir -p "$WORK/vol"
cp "$WORK/data.tar.gz" "$WORK/vol/data.tar.gz"
chmod 755 "$WORK/vol"
chmod 644 "$WORK/vol/data.tar.gz"
"${COMPOSE[@]}" run --rm --no-deps -T --entrypoint sh -v "$WORK/vol:/backup:ro" lingkey \
  -c 'find /data -mindepth 1 -delete && tar -C /data -xzf /backup/data.tar.gz'
echo "Restored /data."

if uses_postgres; then
  [ -f "$WORK/postgres.dump" ] || { echo "Backup has no postgres.dump but LINGKEY_STORAGE=postgres." >&2; exit 1; }
  "${COMPOSE[@]}" up -d postgres >/dev/null
  until "${COMPOSE[@]}" exec -T postgres pg_isready -U qiling -d qiling_gate >/dev/null 2>&1; do sleep 2; done
  "${COMPOSE[@]}" exec -T postgres pg_restore -U qiling -d qiling_gate --clean --if-exists --no-owner < "$WORK/postgres.dump"
  echo "Restored PostgreSQL database."
fi

"${COMPOSE[@]}" up -d
echo "LingKey restarted from $ARCHIVE"
