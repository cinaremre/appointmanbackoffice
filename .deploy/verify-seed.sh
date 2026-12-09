#!/bin/bash
SA=$(docker exec appointman-db printenv SA_PASSWORD | tr -d '\r')
echo "=== YETKI MATRISI (hesabi olan calisanlar) ==="
docker exec appointman-db /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$SA" -C -W -s '|' -Q "SET NOCOUNT ON;
SELECT FirstName, LastName, CanListEmployees, CanCreateEmployee, CanCreateEmployeeAccount,
       CanEditAllWorkingHours, CanEditOwnWorkingHours, CanAddLeaveForOthers, CanRequestOwnLeave,
       CanEditOthersLeaves, CanEditOwnLeaves, CanEditOthersSpecialHours, CanEditOwnSpecialHours,
       RequireApprovalForOwnLeave, RequireApprovalForOwnSpecialHours
FROM AppointManDb.dbo.Employees WHERE UserId IS NOT NULL ORDER BY FirstName" 2>&1 | tr -d '\r'

echo "=== IZIN DURUMLARI ==="
docker exec appointman-db /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$SA" -C -W -s '|' -Q "SET NOCOUNT ON;
SELECT e.FirstName, t.Status, CONVERT(varchar(10), t.StartDate, 23), CONVERT(varchar(10), t.EndDate, 23)
FROM AppointManDb.dbo.EmployeeTimeOffs t JOIN AppointManDb.dbo.Employees e ON e.Id = t.EmployeeId
ORDER BY e.FirstName, t.StartDate" 2>&1 | tr -d '\r'

echo "=== OZEL SAAT DURUMLARI ==="
docker exec appointman-db /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$SA" -C -W -s '|' -Q "SET NOCOUNT ON;
SELECT e.FirstName, s.Status, CONVERT(varchar(10), s.Date, 23), s.IsClosed
FROM AppointManDb.dbo.EmployeeSpecialWorkingHours s JOIN AppointManDb.dbo.Employees e ON e.Id = s.EmployeeId
ORDER BY e.FirstName, s.Date" 2>&1 | tr -d '\r'
