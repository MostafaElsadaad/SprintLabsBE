#!/usr/bin/env bash
# Root-owned forced SSH command. Input: gzip-compressed tested ARM64 Docker image.
set -euo pipefail
umask 077
root=/opt/noxed-staging/backend
exec 9>"$root/deploy.lock"
flock -x 9
gzip -dc | docker load >/dev/null
image=$(docker image inspect noxed-api:staging-ci --format '{{.Id}}')
stamp=$(date -u +%Y%m%dT%H%M%SZ)
mkdir -p "$root/backups"
mysqldump --single-transaction --hex-blob --set-gtid-purged=OFF Noxed_Game_Staging | gzip >"$root/backups/$stamp.sql.gz"
had_previous=false
if docker container inspect noxed-api-staging >/dev/null 2>&1; then
    had_previous=true
    docker rm -f noxed-api-staging-previous >/dev/null 2>&1 || true
    docker stop noxed-api-staging >/dev/null
    docker rename noxed-api-staging noxed-api-staging-previous
fi
rollback() {
    docker rm -f noxed-api-staging >/dev/null 2>&1 || true
    if $had_previous; then
        docker rename noxed-api-staging-previous noxed-api-staging
        docker start noxed-api-staging >/dev/null
    fi
    echo 'Staging deploy failed. Previous container restored; database backup retained for review.' >&2
}
trap rollback ERR
docker run -d --name noxed-api-staging --restart unless-stopped \
    --network noxed-staging-net --add-host host.docker.internal:host-gateway \
    --memory 1g --cpu-shares 128 --env-file "$root/runtime.env" \
    -v /var/secrets/firebase:/var/secrets/firebase:ro \
    -p 127.0.0.1:8180:8080 "$image" >/dev/null
ready=false
for attempt in $(seq 1 40); do
    if curl -fsS --max-time 5 'http://127.0.0.1:8180/api/v1/Question?grade=7&count=1' >/dev/null; then ready=true; break; fi
    sleep 2
done
$ready
trap - ERR
echo "Staging backend deployed: $image"
