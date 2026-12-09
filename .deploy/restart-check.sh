#!/bin/bash
for c in appointman-api appointman-backoffice-api-1 appointman-backoffice-frontend-1; do
  echo "--- $c ---"
  docker inspect --format 'status={{.State.Status}} startedAt={{.State.StartedAt}} restarts={{.RestartCount}} exitCode={{.State.ExitCode}}' "$c" 2>&1
done
echo "--- simdi (UTC) ---"
date -u
echo "--- baslangic loglari ---"
docker logs appointman-api 2>&1 | grep -c "Application started"
docker logs appointman-backoffice-api-1 2>&1 | grep -c "Application started"
