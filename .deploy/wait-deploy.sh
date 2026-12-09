#!/bin/bash
for i in $(seq 1 110); do
  if grep -qE 'DEPLOY_FAILED|########## DONE' /tmp/sequential-deploy.log 2>/dev/null; then
    break
  fi
  sleep 10
done
echo "=== SON DURUM ==="
tail -80 /tmp/sequential-deploy.log
