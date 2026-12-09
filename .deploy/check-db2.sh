#!/bin/bash
SA=$(docker exec appointman-db printenv SA_PASSWORD | tr -d '\r')
echo "sa_len=${#SA}"
echo "--- db listesi ---"
docker exec appointman-db /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$SA" -C -h -1 -W -Q "SET NOCOUNT ON; SELECT name FROM sys.databases WHERE database_id > 4" 2>&1 | tr -d '\r'
echo "--- db isimleri (compose) ---"
grep -h -E 'Database=' /opt/AppointMan/docker-compose.mobil.yml /opt/appointman-backoffice/docker-compose.yml | sed 's/^ *//'
