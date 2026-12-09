#!/bin/bash
SA=$(docker exec appointman-db printenv SA_PASSWORD | tr -d '\r')
echo "=== Employees kolonlari ==="
docker exec appointman-db /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$SA" -C -h -1 -W -Q "SET NOCOUNT ON; SELECT name FROM sys.columns WHERE object_id = OBJECT_ID('AppointManDb.dbo.Employees') ORDER BY column_id" 2>&1 | tr -d '\r'
echo "=== Migration listesi ==="
docker exec appointman-db /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$SA" -C -h -1 -W -Q "SET NOCOUNT ON; SELECT MigrationId FROM AppointManDb.dbo.__EFMigrationsHistory ORDER BY MigrationId" 2>&1 | tr -d '\r'
