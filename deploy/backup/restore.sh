#!/bin/sh
# Restores a backup produced by backup.sh.
#   restore.sh <timestamp> [--files]
#   e.g. restore.sh 20261110T020000Z --files
# Requires the PRIVATE age key mounted at $BACKUP_AGE_IDENTITY (default /run/secrets/backup-key.txt).
# Stop the api/worker containers first so nothing writes during the restore.
set -eu

ts="${1:?usage: restore.sh <timestamp> [--files]}"
: "${PGHOST:=postgres}" "${PGUSER:=crm}" "${PGDATABASE:=crm}"
: "${BACKUP_DIR:=/backups}" "${BACKUP_FILES_DIR:=/data/storage}"
: "${BACKUP_AGE_IDENTITY:=/run/secrets/backup-key.txt}"

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT

db="$BACKUP_DIR/crm-$ts-db.dump.age"
[ -f "$db" ] || { echo "backup $db not found"; exit 1; }

echo "[restore] verifying checksum"
(cd "$BACKUP_DIR" && sha256sum -c "crm-$ts-db.dump.age.sha256")

echo "[restore] decrypting"
age --decrypt --identity "$BACKUP_AGE_IDENTITY" --output "$work/db.dump" "$db"

echo "[restore] restoring database $PGDATABASE (existing objects are replaced)"
pg_restore --clean --if-exists --no-owner --no-privileges --single-transaction --dbname="$PGDATABASE" "$work/db.dump"

if [ "${2:-}" = "--files" ] && [ -f "$BACKUP_DIR/crm-$ts-files.tar.gz.age" ]; then
  echo "[restore] restoring files"
  age --decrypt --identity "$BACKUP_AGE_IDENTITY" --output "$work/files.tar.gz" "$BACKUP_DIR/crm-$ts-files.tar.gz.age"
  tar -C "$(dirname "$BACKUP_FILES_DIR")" -xzf "$work/files.tar.gz"
fi

echo "[restore] done"
