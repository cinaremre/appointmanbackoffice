#!/bin/bash
echo "########## 0) PRE-CHECK ##########"
docker ps -a --format "{{.Names}} | {{.Status}} | {{.CreatedAt}}" | head -10
echo "--- running builds? ---"
pgrep -fa "docker.*build|compose.*build" | head -5 || echo "no active build process"

echo "########## 1) MOBIL: git pull ##########"
cd /opt/AppointMan || exit 1
git fetch origin main 2>&1 | tail -2
git pull --ff-only origin main 2>&1 | tail -3
echo "--- HEAD ---"
git log --oneline -1

echo "########## 2) BACKOFFICE: git pull ##########"
cd /opt/appointman-backoffice || exit 1
git fetch origin main 2>&1 | tail -2
git pull --ff-only origin main 2>&1 | tail -3
echo "--- HEAD ---"
git log --oneline -1

echo "########## 3) MOBIL: docker build ##########"
cd /opt/AppointMan || exit 1
docker compose -f docker-compose.mobil.yml build appointman.api 2>&1 | tail -20
echo "mobil_build_exit=$?"

echo "########## 4) BACKOFFICE: docker build ##########"
cd /opt/appointman-backoffice || exit 1
docker compose build api frontend 2>&1 | tail -20
echo "backoffice_build_exit=$?"

echo "########## 5) IMAGE TIMES ##########"
docker image inspect appointman-appointman.api --format 'mobil_api={{.Created}}' 2>&1 | head -1
docker image inspect appointman-backoffice-api --format 'bo_api={{.Created}}' 2>&1 | head -1
docker image inspect appointman-backoffice-frontend --format 'bo_frontend={{.Created}}' 2>&1 | head -1

echo "########## DONE ##########"
