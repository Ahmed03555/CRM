#!/bin/sh
# Schedules backup.sh with cron (default: every day at 02:00 UTC) and optionally runs one at start.
set -eu

# Any explicit command (e.g. `docker run crm-backup age-keygen`) runs instead of the scheduler.
if [ "$#" -gt 0 ]; then
  exec "$@"
fi

: "${BACKUP_CRON:=0 2 * * *}"
: "${BACKUP_AGE_RECIPIENT:?BACKUP_AGE_RECIPIENT (age public key) is required — see README → Backups}"

# Pass the container environment to cron jobs (busybox crond starts with an empty env).
env | grep -E '^(PG|BACKUP_|AWS_)' | sed 's/^/export /; s/=\(.*\)$/="\1"/' > /etc/backup.env
echo "$BACKUP_CRON . /etc/backup.env && /usr/local/bin/backup.sh >> /proc/1/fd/1 2>&1" > /etc/crontabs/root

if [ "${BACKUP_ON_START:-false}" = "true" ]; then
  /usr/local/bin/backup.sh
fi

echo "[backup] scheduled: $BACKUP_CRON"
exec crond -f -l 8
