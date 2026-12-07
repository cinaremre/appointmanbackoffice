#!/bin/bash
echo "===== MOBIL REPO HEAD ====="
cd /opt/AppointMan && git log --oneline -1

echo "===== BACKOFFICE REPO HEAD ====="
cd /opt/appointman-backoffice && git log --oneline -1

echo "===== CONTAINERS ====="
docker ps -a --format "table {{.Names}}\t{{.Image}}\t{{.Status}}\t{{.CreatedAt}}" | head -15

echo "===== IMAGE BUILD TIMES ====="
docker image inspect appointman-appointman.api --format 'mobil_api_image_created={{.Created}}' 2>&1 | head -2
docker image inspect appointman-backoffice-api --format 'backoffice_api_image_created={{.Created}}' 2>&1 | head -2
docker image inspect appointman-backoffice-frontend --format 'backoffice_frontend_image_created={{.Created}}' 2>&1 | head -2

echo "===== HEALTH ====="
curl -s -o /dev/null -w "mobil_health_http=%{http_code}\n" --max-time 15 http://127.0.0.1:8080/health

echo "===== DONE ====="
