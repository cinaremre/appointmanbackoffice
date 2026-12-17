#!/usr/bin/env bash
# Run on the Docker host with the full, tested main commit as the only argument.
set -euo pipefail
release=${1:-}
[[ $release =~ ^[0-9a-f]{40}$ ]] || { echo "Expected full release SHA" >&2; exit 2; }
exec 9>/var/lock/appointman-release.lock
flock -n 9 || exit 3
api=/opt/AppointMan
panel=/opt/appointman-backoffice
mobile() { (cd "$api" && docker compose -f docker-compose.mobil.yml "$@"); }
office() { (cd "$panel" && docker compose "$@"); }
sql() {
    docker exec appointman-db sh -ec '
        export SQLCMDPASSWORD="${MSSQL_SA_PASSWORD:-${SA_PASSWORD:?}}"
        exec /opt/mssql-tools18/bin/sqlcmd -b -S localhost -U sa -C -d AppointManDb -Q "$1"
    ' sh "$1"
}
ready() {
    for ((i=0;i<90;i++)); do
        if [[ $(curl --max-time 4 -s -o /dev/null -w '%{http_code}' "$1") == 200 ]]; then return 0; fi
        sleep 2
    done
    echo "Health check failed: $1" >&2
    return 1
}
for repo in "$api" "$panel"; do
    (
        cd "$repo"
        [[ $(git branch --show-current) == main && -z $(git status --porcelain -uno) ]]
        git fetch origin main
        [[ $(git rev-parse FETCH_HEAD) == "$release" ]]
        git merge-base --is-ancestor HEAD "$release"
    )
done
sql "IF OBJECT_ID('dbo.__EFMigrationsHistory') IS NULL THROW 51000, 'Missing migration history', 1;"
for repo in "$api" "$panel"; do git -C "$repo" merge --ff-only "$release"; done
mobile build appointman.api
office build api frontend

# Preserve the existing SQL container and volume. Never reset or reseed by deleting a database.
backup="/var/opt/mssql/data/AppointManDb-${release:0:12}-$(date -u +%Y%m%dT%H%M%SZ).bak"
echo "Backup: $backup"
sql "BACKUP DATABASE [AppointManDb] TO DISK=N'$backup' WITH COPY_ONLY, CHECKSUM;
     RESTORE VERIFYONLY FROM DISK=N'$backup' WITH CHECKSUM;"

# The first API applies EF migrations before accepting requests.
office stop api
mobile up -d --no-deps appointman.api
ready http://127.0.0.1:8080/health
sql "IF NOT EXISTS (SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId='20261216123407_TrialAndMessagingLimits')
     THROW 51001, 'Expected migration not found', 1;"
office up -d --no-deps api frontend
address=$(docker inspect -f '{{with index .NetworkSettings.Networks "appointman_appointman-network"}}{{.IPAddress}}{{end}}' "$(office ps -q api)")
[[ -n $address ]]
ready "http://$address:8080/health"
ready http://127.0.0.1:8081/
ready http://127.0.0.1:8080/health
echo "Verified release $release"
