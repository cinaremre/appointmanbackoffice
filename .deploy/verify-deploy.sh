#!/bin/bash
echo "=== 1) MOBIL HEALTH ==="
for i in 1 2 3 4 5 6; do
  C=$(curl -s -o /dev/null -w "%{http_code}" --max-time 10 http://127.0.0.1:8080/health || true)
  echo "mobil attempt=$i code=$C"
  [ "$C" = "200" ] && break
  sleep 5
done

echo "=== 2) BACKOFFICE API STARTUP ==="
docker logs appointman-backoffice-api-1 2>&1 | grep -E "Application started|Now listening|SEED|Seed|error|Exception" | tail -15

echo "=== 3) FRONTEND ==="
curl -s -o /dev/null -w "frontend_http=%{http_code}\n" --max-time 10 http://127.0.0.1:8081/

echo "=== 4) DB ICERIK ==="
SA=$(docker exec appointman-db printenv SA_PASSWORD | tr -d '\r')
docker exec appointman-db /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$SA" -C -h -1 -W -Q "SET NOCOUNT ON;
SELECT 'Employees=' + CAST(COUNT(*) AS varchar) FROM AppointManDb.dbo.Employees;
SELECT 'TimeOffs=' + CAST(COUNT(*) AS varchar) FROM AppointManDb.dbo.EmployeeTimeOffs;
SELECT 'SpecialHours=' + CAST(COUNT(*) AS varchar) FROM AppointManDb.dbo.EmployeeSpecialWorkingHours;
SELECT 'Businesses=' + CAST(COUNT(*) AS varchar) FROM AppointManDb.dbo.Businesses;
SELECT TOP 1 'Migration=' + MigrationId FROM AppointManDb.dbo.__EFMigrationsHistory ORDER BY MigrationId DESC" 2>&1 | tr -d '\r'

echo "=== 5) KONTEYNERLER ==="
docker ps -a --format '{{.Names}} | {{.Status}}'

echo "=== 6) IMAGE TARIHI ==="
docker image inspect appointman-appointman.api --format 'mobil= {{.Created}}' 2>&1
docker image inspect appointman-backoffice-api --format 'bo_api= {{.Created}}' 2>&1
docker image inspect appointman-backoffice-frontend --format 'bo_fe= {{.Created}}' 2>&1
