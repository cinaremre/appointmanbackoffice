#!/bin/bash
echo "=== KONTEYNERLER ==="
docker ps --format '{{.Names}} | {{.Status}}'
echo "=== HEALTH ==="
curl -s -o /dev/null -w "mobil=%{http_code}\n" --max-time 10 http://127.0.0.1:8080/health
curl -s -o /dev/null -w "backoffice_frontend=%{http_code}\n" --max-time 10 http://127.0.0.1:8081/
echo "=== SON HATA (varsa) ==="
docker logs --since 10m appointman-api 2>&1 | grep -iE "Unhandled|Invalid column|SqlException" | tail -5 || echo "mobil: hata yok"
docker logs --since 10m appointman-backoffice-api-1 2>&1 | grep -iE "Unhandled|Invalid column|SqlException" | tail -5 || echo "backoffice: hata yok"
