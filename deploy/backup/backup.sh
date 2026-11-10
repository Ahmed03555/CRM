#!/bin/sh
# Encrypted, verified, rotated backup of the CRM:
#   1. pg_dump (custom format, compressed)   → consistent snapshot, no downtime
#   2. verify the dump is readable (pg_restore --list)
#   3. archive uploaded files (attachments, exports)
#   4. encrypt both with age to a PUBLIC key  → the server cannot read its own backups;
#      only the offline private key can (a compromised server does not leak old data)
#   5. checksums, retention, optional off-site copy to S3-compatible storage
set -eu

: "${PGHOST:=postgres}" "${PGUSER:=crm}" "${PGDATABASE:=crm}"
: "${BACKUP_DIR:=/backups}" "${BACKUP_RETENTION_DAYS:=14}" "${BACKUP_FILES_DIR:=/data/storage}"
: "${BACKUP_AGE_RECIPIENT:?BACKUP_AGE_RECIPIENT is required}"

ts=$(date -u +%Y%m%dT%H%M%SZ)
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
mkdir -p "$BACKUP_DIR"

log() { echo "[backup $(date -u +%H:%M:%S)] $*"; }

log "dumping database $PGDATABASE@$PGHOST"
pg_dump --format=custom --compress=6 --no-owner --no-privileges --file="$work/db.dump"
pg_restore --list "$work/db.dump" > /dev/null   # fails if the dump is corrupt
log "dump ok ($(du -h "$work/db.dump" | cut -f1))"

if [ -d "$BACKUP_FILES_DIR" ]; then
  tar -C "$(dirname "$BACKUP_FILES_DIR")" -czf "$work/files.tar.gz" "$(basename "$BACKUP_FILES_DIR")"
  log "files archived ($(du -h "$work/files.tar.gz" | cut -f1))"
fi

for f in "$work"/db.dump "$work"/files.tar.gz; do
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
