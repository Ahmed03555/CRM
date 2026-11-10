#!/bin/sh
# Restores a backup produced by backup.sh.
#   restore.sh <timestamp> [--files]
#   e.g. restore.sh 20261110T020000Z --files
# Requires the PRIVATE age key mounted at $BACKUP_AGE_IDENTITY (default /run/secrets/backup-key.txt).
# Stop the api/worker containers first so nothing writes during the restore.
set -eu

ts="${1:?usage: restore.sh <timestamp> [--files]}"
: "${DB_HOST:=sqlserver}" "${DB_NAME:=CrmDb}" "${DB_USER:=sa}" "${DB_PASSWORD:?DB_PASSWORD is required}"
: "${BACKUP_SHARED_DIR:=/var/opt/mssql/backup}"
: "${BACKUP_DIR:=/backups}" "${BACKUP_FILES_DIR:=/data/storage}"
: "${BACKUP_AGE_IDENTITY:=/run/secrets/backup-key.txt}"

work=$(mktemp -d)
bak="$BACKUP_SHARED_DIR/restore-$ts.bak"
trap 'rm -rf "$work"; rm -f "$bak"' EXIT
sql() { /opt/mssql-tools18/bin/sqlcmd -S "$DB_HOST" -U "$DB_USER" -P "$DB_PASSWORD" -C -b -Q "$1"; }

db="$BACKUP_DIR/crm-$ts-db.bak.gz.age"
[ -f "$db" ] || { echo "backup $db not found"; exit 1; }

echo "[restore] verifying checksum"
(cd "$BACKUP_DIR" && sha256sum -c "crm-$ts-db.bak.gz.age.sha256")

echo "[restore] decrypting"
age --decrypt --identity "$BACKUP_AGE_IDENTITY" --output "$work/db.bak.gz" "$db"
gunzip -c "$work/db.bak.gz" > "$bak"
chown 10001:0 "$bak" 2>/dev/null || true
chmod 640 "$bak"

echo "[restore] restoring database $DB_NAME (existing database is replaced)"
sql "IF DB_ID(N'$DB_NAME') IS NOT NULL ALTER DATABASE [$DB_NAME] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
     RESTORE DATABASE [$DB_NAME] FROM DISK = N'$bak' WITH REPLACE, CHECKSUM, STATS = 50;
     ALTER DATABASE [$DB_NAME] SET MULTI_USER;"

if [ "${2:-}" = "--files" ] && [ -f "$BACKUP_DIR/crm-$ts-files.tar.gz.age" ]; then
  echo "[restore] restoring files"
  age --decrypt --identity "$BACKUP_AGE_IDENTITY" --output "$work/files.tar.gz" "$BACKUP_DIR/crm-$ts-files.tar.gz.age"
  tar -C "$(dirname "$BACKUP_FILES_DIR")" -xzf "$work/files.tar.gz"
fi

echo "[restore] done"
