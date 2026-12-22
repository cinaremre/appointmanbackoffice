#!/bin/bash
# SiralÄ± deploy: API'leri durdur -> DB'yi sil -> mobil API'yi kaldir ->
# migration/seed bitince backoffice'i kaldir. Bu sira migration yarisini onler.
set -uo pipefail

log() { echo; echo "########## $* ##########"; }
fail() { echo "DEPLOY_FAILED: $*" >&2; exit 1; }

log "1) KODU GUNCELLE"
cd /opt/AppointMan || fail "AppointMan repo bulunamadi"
git fetch origin main || fail "AppointMan fetch"
git pull --ff-only origin main || fail "AppointMan pull"
git log --oneline -1

cd /opt/appointman-backoffice || fail "Backoffice repo bulunamadi"
git fetch origin main || fail "Backoffice fetch"
git pull --ff-only origin main || fail "Backoffice pull"
git log --oneline -1

log "2) API'LERI DURDUR (migration yarisi olmasin)"
cd /opt/AppointMan || fail "AppointMan repo bulunamadi"
docker compose -f docker-compose.mobil.yml stop appointman.api || fail "Mobil API stop"

cd /opt/appointman-backoffice || fail "Backoffice repo bulunamadi"
docker compose stop api frontend || fail "Backoffice stop"

log "3) MOBIL API IMAGE BUILD"
cd /opt/AppointMan || fail "AppointMan repo bulunamadi"
docker compose -f docker-compose.mobil.yml build appointman.api || fail "Mobil API build"
docker image inspect appointman-appointman.api --format 'mobil_api_image={{.Created}}' 2>&1 | head -1

log "4) VERITABANINI SIL"
SA=$(docker exec appointman-db printenv SA_PASSWORD | tr -d '\r') || fail "SA parolasi okunamadi"
[ -n "$SA" ] || fail "SA parolasi bos"

DBLIST=$(docker exec appointman-db /opt/mssql-tools18/bin/sqlcmd \
  -S localhost -U sa -P "$SA" -C -h -1 -W \
  -Q "SET NOCOUNT ON; SELECT name FROM sys.databases WHERE database_id > 4" 2>&1 \
  | tr -d '\r' | grep -v -E '^$|^rows|^affected|Sqlcmd|Error' || true)

echo "silinecek_dbler: ${DBLIST:-<yok>}"
for DB in $DBLIST; do
  echo "dropping [$DB]"
  docker exec appointman-db /opt/mssql-tools18/bin/sqlcmd \
    -S localhost -U sa -P "$SA" -C \
    -Q "ALTER DATABASE [$DB] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$DB];" \
    2>&1 | tail -4
  [ "${PIPESTATUS[0]}" -eq 0 ] || fail "DB drop [$DB]"
done

LEFT=$(docker exec appointman-db /opt/mssql-tools18/bin/sqlcmd \
  -S localhost -U sa -P "$SA" -C -h -1 -W \
  -Q "SET NOCOUNT ON; SELECT COUNT(*) FROM sys.databases WHERE database_id > 4" 2>&1 \
  | tr -d '\r' | grep -E '^[0-9]+$' | tail -1)
echo "kalan_user_db_sayisi: ${LEFT:-bilinmiyor}"
[ "${LEFT:-1}" = "0" ] || fail "DB silme dogrulanamadi"

log "5) MOBIL API'YI KALDIR"
cd /opt/AppointMan || fail "AppointMan repo bulunamadi"
docker compose -f docker-compose.mobil.yml up -d appointman.api || fail "Mobil API start"

log "6) MOBIL API HEALTH + MIGRATION/SEED BEKLE"
MOBIL_OK=0
for i in $(seq 1 60); do
  CODE=$(curl -s -o /dev/null -w "%{http_code}" --max-time 10 http://127.0.0.1:8080/health || true)
  EMPLOYEES=$(docker exec appointman-db /opt/mssql-tools18/bin/sqlcmd \
    -S localhost -U sa -P "$SA" -C -h -1 -W \
    -Q "SET NOCOUNT ON; SELECT COUNT(*) FROM AppointManDb.dbo.Employees" 2>/dev/null \
    | tr -d '\r' | grep -E '^[0-9]+$' | tail -1 || true)
  echo "attempt=$i health=$CODE employees=${EMPLOYEES:-?}"
  if [ "$CODE" = "200" ] && [ -n "${EMPLOYEES:-}" ] && [ "$EMPLOYEES" -gt 0 ]; then
    MOBIL_OK=1
    break
  fi
  sleep 10
done
[ "$MOBIL_OK" = "1" ] || {
  docker logs --tail 100 appointman-api 2>&1 | tail -100
  fail "Mobil API health/migration/seed tamamlanmadi"
}

log "7) SEED DOGRULAMA"
docker exec appointman-db /opt/mssql-tools18/bin/sqlcmd \
  -S localhost -U sa -P "$SA" -C -h -1 -W \
  -Q "SET NOCOUNT ON; SELECT 'Employees=' + CAST(COUNT(*) AS varchar) FROM AppointManDb.dbo.Employees; SELECT 'TimeOffs=' + CAST(COUNT(*) AS varchar) FROM AppointManDb.dbo.EmployeeTimeOffs; SELECT 'SpecialHours=' + CAST(COUNT(*) AS varchar) FROM AppointManDb.dbo.EmployeeSpecialWorkingHours; SELECT TOP 1 'Migration=' + MigrationId FROM AppointManDb.dbo.__EFMigrationsHistory ORDER BY MigrationId DESC" \
  2>&1 | tr -d '\r'

log "8) BACKOFFICE BUILD + START"
cd /opt/appointman-backoffice || fail "Backoffice repo bulunamadi"
docker compose build api frontend || fail "Backoffice build"
docker compose up -d api frontend || fail "Backoffice start"

log "9) KONTEYNER DURUMU"
docker ps -a --format "{{.Names}} | {{.Image}} | {{.Status}}" | head -15

log "10) BACKOFFICE HEALTH"
BO_API_CID=$(docker compose ps -q api 2>/dev/null | head -1)
BO_API_STATUS=$(docker inspect --format '{{.State.Status}}' "$BO_API_CID" 2>/dev/null || true)
FRONT_CODE=$(curl -s -o /dev/null -w "%{http_code}" --max-time 15 http://127.0.0.1:8081/ || true)
echo "backoffice_api_status=${BO_API_STATUS:-?} frontend_http=${FRONT_CODE:-?}"

if [ "$BO_API_STATUS" != "running" ] || [ "$FRONT_CODE" != "200" ]; then
  docker ps -a --format "{{.Names}} | {{.Status}}" | head -15
  docker compose logs --tail 80 api 2>&1 | tail -80
  fail "Backoffice API/frontend saglikli degil"
fi

# API'nin gercekten ayaga kalktigini logdan dogrula (API host portu disari acik degil).
# grep -q erken cikar ve pipefail altinda docker logs'u SIGPIPE ile hatali gosterir; tam okunur.
if ! docker compose logs --tail 150 api 2>&1 | grep -i "Application started" > /dev/null; then
  docker compose logs --tail 100 api 2>&1 | tail -100
  fail "Backoffice API startup logu bulunamadi"
fi

log "DONE"
