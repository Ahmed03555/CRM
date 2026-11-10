# Backup sidecar: same PostgreSQL major version as the database (pg_dump must match),
# plus "age" for modern authenticated encryption and the AWS CLI for off-site copies.
FROM postgres:17-alpine
RUN apk add --no-cache age aws-cli tzdata
COPY backup.sh restore.sh entrypoint.sh /usr/local/bin/
RUN chmod +x /usr/local/bin/*.sh
ENTRYPOINT ["/usr/local/bin/entrypoint.sh"]
