#!/bin/bash
echo "===== POSTALCODE COLUMN NULLABLE ====="
docker exec appointman-db sh -c 'sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C -h -1 -W -Q "SET NOCOUNT ON; SELECT IS_NULLABLE FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME=''Businesses'' AND COLUMN_NAME=''PostalCode''"' 2>&1 | head -5

echo "===== MIGRATION APPLIED? ====="
docker exec appointman-db sh -c 'sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C -h -1 -W -Q "SET NOCOUNT ON; SELECT TOP 3 MigrationId FROM __EFMigrationsHistory ORDER BY MigrationId DESC"' 2>&1 | head -6

echo "===== MOBIL API LAST LOGS ====="
docker logs --tail 15 appointman-api 2>&1 | tail -15

echo "===== DONE ====="
