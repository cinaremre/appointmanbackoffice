#!/bin/bash
SA=$(docker exec appointman-db printenv SA_PASSWORD | tr -d '\r')
echo "=== YETKI MATRISI (hesabi olan calisanlar) ==="
docker exec appointman-db /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$SA" -C -W -s '|' -Q "SET NOCOUNT ON;
SELECT FirstName,
       CanListEmployees AS List,
       CanManageOwnWorkingHours AS OwnWH,
       CanManageOwnTimeOffs AS OwnLeave,
       CanManageOwnSpecialWorkingHours AS OwnSpec,
       SpecialWorkingHourApprovalRequired AS SpecApr,
       CanAddLeaveForOthers AS LeaveOthers,
       CanEditOthersLeaves AS EditOthers,
       CanEditOwnLeaves AS EditOwn,
       CanEditAllWorkingHours AS AllWH,
       CanEditOthersSpecialHours AS SpecOthers,
       RequireApprovalForOwnLeave AS LeaveApr
FROM AppointManDb.dbo.Employees WHERE UserId IS NOT NULL ORDER BY FirstName" 2>&1 | tr -d '\r'
