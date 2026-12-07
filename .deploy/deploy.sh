#!/bin/bash
echo "########## 1) MOBIL API: git pull ##########"
cd /opt/AppointMan || exit 1
git fetch origin main 2>&1 | tail -3
git pull --ff-only origin main 2>&1 | tail -15
echo "--- HEAD now ---"
git log --oneline -1

echo "########## 2) MOBIL API: rebuild ##########"
docker compose -f docker-compose.mobil.yml up -d --build appointman.api 2>&1 | tail -25

echo "########## 3) BACKOFFICE: git pull ##########"
cd /opt/appointman-backoffice || exit 1
git fetch origin main 2>&1 | tail -3
git pull --ff-only origin main 2>&1 | tail -15
echo "--- HEAD now ---"
git log --oneline -1

echo "########## 4) BACKOFFICE: rebuild ##########"
docker compose up -d --build api frontend 2>&1 | tail -25

echo "########## 5) CONTAINERS ##########"
docker ps -a | head -15

echo "########## DONE ##########"
