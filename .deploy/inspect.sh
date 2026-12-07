#!/bin/bash
echo "===== /opt/AppointMan GIT ====="
cd /opt/AppointMan || exit 1
git remote -v
git rev-parse --abbrev-ref HEAD
git log --oneline -3
echo "--- git status ---"
git status --porcelain | head -20

echo "===== /opt/AppointMan SERVICES (docker-compose.yml) ====="
docker compose -f /opt/AppointMan/docker-compose.yml config --services 2>&1 | head -20
echo "--- images ---"
docker compose -f /opt/AppointMan/docker-compose.yml config --images 2>&1 | head -20

echo "===== /opt/AppointMan SERVICES (mobil) ====="
docker compose -f /opt/AppointMan/docker-compose.mobil.yml config --services 2>&1 | head -20
echo "--- images ---"
docker compose -f /opt/AppointMan/docker-compose.mobil.yml config --images 2>&1 | head -20

echo "===== /opt/appointman-backoffice GIT ====="
cd /opt/appointman-backoffice || exit 1
git remote -v
git rev-parse --abbrev-ref HEAD
git log --oneline -3
echo "--- git status ---"
git status --porcelain | head -20

echo "===== /opt/appointman-backoffice SERVICES (docker-compose.yml) ====="
docker compose -f /opt/appointman-backoffice/docker-compose.yml config --services 2>&1 | head -20
echo "--- images ---"
docker compose -f /opt/appointman-backoffice/docker-compose.yml config --images 2>&1 | head -20

echo "===== /opt/appointman-backoffice SERVICES (mobil) ====="
docker compose -f /opt/appointman-backoffice/docker-compose.mobil.yml config --services 2>&1 | head -20
echo "--- images ---"
docker compose -f /opt/appointman-backoffice/docker-compose.mobil.yml config --images 2>&1 | head -20

echo "===== DONE ====="
