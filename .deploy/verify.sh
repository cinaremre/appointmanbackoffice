#!/bin/bash
echo "===== MOBIL REPO HEAD ====="
cd /opt/AppointMan && git log --oneline -1

echo "===== BACKOFFICE REPO HEAD ====="
cd /opt/appointman-backoffice && git log --oneline -1

echo "===== CONTAINERS ====="
docker ps -a | head -15

echo "===== MOBIL API HEALTH (8080) ====="
curl -s -o /dev/null -w "health_http=%{http_code}\n" --max-time 15 http://127.0.0.1:8080/health

echo "===== POSTALCODE COLUMN NULLABLE? ====="
docker exec appointman-db /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$SA_PASSWORD" -C -Q "SELECT COLUMN_NAME, IS_NULLABLE FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME='Businesses' AND COLUMN_NAME='PostalCode'" 2>&1 | head -10

echo "===== DONE ====="
