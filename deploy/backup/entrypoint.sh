#!/bin/sh
# Schedules backup.sh with cron (default: every day at 02:00 UTC) and optionally runs one at start.
set -eu

# Any explicit command (e.g. `docker run crm-backup age-keygen`) runs instead of the scheduler.
if [ "$#" -gt 0 ]; then
  exec "$@"
fi

: "${BACKUP_CRON:=0 2 * * *}"
: "${BACKUP_AGE_RECIPIENT:?BACKUP_AGE_RECIPIENT (age public key) is required — see README → Backups}"
: "${BACKUP_SHARED_DIR:=/var/opt/mssql/backup}"

# SQL Server runs as uid 10001 ("mssql") and must be able to write the .bak into the shared volume.
mkdir -p "$BACKUP_SHARED_DIR" && chown 10001:0 "$BACKUP_SHARED_DIR" && chmod 770 "$BACKUP_SHARED_DIR"

# Pass the container environment to cron jobs (cron starts jobs with an empty environment).
env | grep -E '^(DB_|BACKUP_|AWS_)' | sed 's/^/export /; s/=\(.*\)$/="\1"/' > /etc/backup.env
chmod 600 /etc/backup.env
echo "$BACKUP_CRON root . /etc/backup.env && /usr/local/bin/backup.sh >> /proc/1/fd/1 2>&1" > /etc/cron.d/crm-backup
chmod 644 /etc/cron.d/crm-backup

if [ "${BACKUP_ON_START:-false}" = "true" ]; then
  /usr/local/bin/backup.sh || echo "[backup] initial backup failed (will retry on schedule)"
fi

echo "[backup] scheduled: $BACKUP_CRON"
exec cron -f
