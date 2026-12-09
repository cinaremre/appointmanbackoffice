#!/bin/bash
SA=$(docker exec appointman-db printenv MSSQL_SA_PASSWORD | tr -d '\r')
echo "--- db listesi ---"
docker exec appointman-db /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$SA" -C -h -1 -W -Q "SET NOCOUNT ON; SELECT name FROM sys.databases WHERE database_id > 4" 2>&1 | tr -d '\r'
echo "--- tablo sayilari ---"
docker exec appointman-db /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$SA" -C -h -1 -W -Q "SET NOCOUNT ON; SELECT 'Employees=' + CAST(COUNT(*) AS varchar) FROM AppointManDb.dbo.Employees; SELECT 'TimeOffs=' + CAST(COUNT(*) AS varchar) FROM AppointManDb.dbo.EmployeeTimeOffs; SELECT 'SpecialHours=' + CAST(COUNT(*) AS varchar) FROM AppointManDb.dbo.EmployeeSpecialWorkingHours; SELECT TOP 1 'Migration=' + MigrationId FROM AppointManDb.dbo.__EFMigrationsHistory ORDER BY MigrationId DESC" 2>&1 | tr -d '\r'
echo "--- containers ---"
docker ps -a --format '{{.Names}} | {{.Status}}' | head -15
echo "--- deploy log ---"
ls -la /tmp/sequential-deploy.log 2>/dev/null
tail -20 /tmp/sequential-deploy.log 2>/dev/null
