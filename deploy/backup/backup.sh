#!/bin/sh
# Encrypted, verified, rotated backup of the CRM (SQL Server):
#   1. BACKUP DATABASE ... WITH CHECKSUM, COPY_ONLY   → online, consistent, no downtime,
#      and it does not disturb any backup chain your DBA already runs
#   2. RESTORE VERIFYONLY WITH CHECKSUM               → the backup is proven readable
#   3. archive uploaded files (attachments, exports)
#   4. gzip + encrypt with age to a PUBLIC key        → the server cannot read its own backups;
#      only the offline private key can (a compromised server does not leak old data)
#   5. checksums, retention, optional off-site copy to S3-compatible storage
set -eu

: "${DB_HOST:=sqlserver}" "${DB_NAME:=CrmDb}" "${DB_USER:=sa}" "${DB_PASSWORD:?DB_PASSWORD is required}"
: "${BACKUP_SHARED_DIR:=/var/opt/mssql/backup}"   # same volume, mounted in the SQL Server container
: "${BACKUP_DIR:=/backups}" "${BACKUP_RETENTION_DAYS:=14}" "${BACKUP_FILES_DIR:=/data/storage}"
: "${BACKUP_AGE_RECIPIENT:?BACKUP_AGE_RECIPIENT is required}"

ts=$(date -u +%Y%m%dT%H%M%SZ)
work=$(mktemp -d)
bak="$BACKUP_SHARED_DIR/crm-$ts.bak"
trap 'rm -rf "$work"; rm -f "$bak"' EXIT
mkdir -p "$BACKUP_DIR"

log() { echo "[backup $(date -u +%H:%M:%S)] $*"; }
sql() { /opt/mssql-tools18/bin/sqlcmd -S "$DB_HOST" -U "$DB_USER" -P "$DB_PASSWORD" -C -b -Q "$1"; }

log "backing up database $DB_NAME@$DB_HOST"
sql "BACKUP DATABASE [$DB_NAME] TO DISK = N'$bak' WITH COPY_ONLY, CHECKSUM, INIT, FORMAT, STATS = 50"
sql "RESTORE VERIFYONLY FROM DISK = N'$bak' WITH CHECKSUM"   # fails if the backup is corrupt
gzip -6 -c "$bak" > "$work/db.bak.gz"
log "backup verified ($(du -h "$work/db.bak.gz" | cut -f1) compressed)"

if [ -d "$BACKUP_FILES_DIR" ]; then
  tar -C "$(dirname "$BACKUP_FILES_DIR")" -czf "$work/files.tar.gz" "$(basename "$BACKUP_FILES_DIR")"
  log "files archived ($(du -h "$work/files.tar.gz" | cut -f1))"
fi

for f in "$work"/db.bak.gz "$work"/files.tar.gz; do
  [ -f "$f" ] || continue
  name="crm-$ts-$(basename "$f").age"
  age --encrypt --recipient "$BACKUP_AGE_RECIPIENT" --output "$BACKUP_DIR/$name" "$f"
  (cd "$BACKUP_DIR" && sha256sum "$name" > "$name.sha256")
  log "encrypted → $name"
done

# Retention: delete local backups older than N days.
find "$BACKUP_DIR" -name 'crm-*' -type f -mtime "+$BACKUP_RETENTION_DAYS" -print -delete | sed 's/^/[backup] expired /'

# Off-site copy (3-2-1 rule): any S3-compatible bucket (AWS, Cloudflare R2, MinIO, Wasabi...).
if [ -n "${BACKUP_S3_URI:-}" ]; then
  aws s3 cp "$BACKUP_DIR/" "$BACKUP_S3_URI/" --recursive --exclude '*' --include "crm-$ts-*" \
    ${BACKUP_S3_ENDPOINT:+--endpoint-url "$BACKUP_S3_ENDPOINT"}
  log "uploaded to $BACKUP_S3_URI"
fi

date -u +%s > "$BACKUP_DIR/.last_success"
log "done"
