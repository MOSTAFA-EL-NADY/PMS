#!/usr/bin/env bash
# Starts a throwaway PostgreSQL 17 on localhost:5432 (database pms, postgres/postgres) for the e2e job.
# The same official image is on three registries; any of them may refuse a pull now and then (rate
# limits), so the next one is tried.
set -euo pipefail

SOURCES=(
  public.ecr.aws/docker/library/postgres:17-alpine
  mirror.gcr.io/library/postgres:17-alpine
  docker.io/library/postgres:17-alpine
)
ROUNDS=3
ROUND_WAIT_SECONDS=20
READY_TIMEOUT_SECONDS=60

# Anonymous pulls: some runner images carry a stale Docker Hub login that makes every pull fail with 401.
DOCKER_CONFIG="$(mktemp -d)"
export DOCKER_CONFIG

image=""
for round in $(seq 1 "$ROUNDS"); do
  for source in "${SOURCES[@]}"; do
    if docker pull --quiet "$source"; then image="$source"; break 2; fi
    echo "::warning::Could not pull $source (round $round of $ROUNDS)"
  done
  [ "$round" -eq "$ROUNDS" ] || sleep "$ROUND_WAIT_SECONDS"
done
if [ -z "$image" ]; then
  echo "::error::No registry served the PostgreSQL image"
  exit 1
fi

docker run -d --name pms-postgres -p 5432:5432 \
  -e POSTGRES_USER=postgres -e POSTGRES_PASSWORD=postgres -e POSTGRES_DB=pms "$image" > /dev/null

# Over TCP: while the image sets the database up, its temporary server listens on the socket only.
for _ in $(seq 1 "$READY_TIMEOUT_SECONDS"); do
  if docker exec pms-postgres pg_isready -h 127.0.0.1 -U postgres -d pms > /dev/null 2>&1; then
    echo "PostgreSQL is ready ($image)"
    exit 0
  fi
  sleep 1
done
echo "::error::PostgreSQL did not start in ${READY_TIMEOUT_SECONDS}s"
docker logs pms-postgres
exit 1
