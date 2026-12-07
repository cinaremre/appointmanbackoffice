#!/bin/bash
echo "########## 1) STOP APIS ##########"
cd /opt/AppointMan && docker compose -f docker-compose.mobil.yml stop appointman.api 2>&1 | tail -3
cd /opt/appointman-backoffice && docker compose stop api 2>&1 | tail -3

echo "########## 2) SA PASSWORD / DB LIST ##########"
SA=$(docker exec appointman-db printenv MSSQL_SA_PASSWORD | tr -d '\r')
echo "sa_len=${#SA}"
DBLIST=$(docker exec appointman-db /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$SA" -C -h -1 -W -Q "SET NOCOUNT ON; SELECT name FROM sys.databases WHERE database_id > 4" 2>&1 | tr -d '\r' | grep -v '^$')
echo "user_dbs_found:"
echo "$DBLIST"

echo "########## 3) DROP DATABASES ##########"
for DB in $DBLIST; do
  case "$DB" in
    rows*|affected*) continue ;;
  esac
  echo "dropping [$DB]"
  docker exec appointman-db /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$SA" -C -Q "ALTER DATABASE [$DB] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$DB];" 2>&1 | tail -5
done

echo "########## 4) VERIFY EMPTY ##########"
docker exec appointman-db /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$SA" -C -h -1 -W -Q "SET NOCOUNT ON; SELECT COUNT(*) FROM sys.databases WHERE database_id > 4" 2>&1 | tr -d '\r'

echo "########## 5) START APIS ##########"
cd /opt/AppointMan && docker compose -f docker-compose.mobil.yml up -d appointman.api 2>&1 | tail -5
cd /opt/appointman-backoffice && docker compose up -d api frontend 2>&1 | tail -5

echo "########## 6) CONTAINERS ##########"
docker ps -a --format "{{.Names}} | {{.Status}}" | head -10

echo "########## DONE ##########"
