#!/bin/bash
echo "--- db container env (pass anahtarlari) ---"
docker exec appointman-db env | grep -i -E 'PASS|MSSQL' | sed 's/=.*/=<gizli>/'
echo "--- uzunluk ---"
SA=$(docker exec appointman-db printenv MSSQL_SA_PASSWORD | tr -d '\r')
echo "sa_len=${#SA}"
echo "--- sqlcmd deneme ---"
docker exec appointman-db /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$SA" -C -h -1 -W -Q "SELECT 1 AS ok" 2>&1 | tr -d '\r'
echo "--- .env sa satiri (repo) ---"
cd /opt/AppointMan && grep -E '^SA_PASSWORD=' .env | sed 's/=.*/=<var>/'
grep -c . .env
echo "--- backoffice .env ---"
cd /opt/appointman-backoffice && grep -E '^SA_PASSWORD=' .env | sed 's/=.*/=<var>/' 2>/dev/null
