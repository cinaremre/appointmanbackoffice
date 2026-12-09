#!/bin/bash
B=b1000001-0000-0000-0000-000000000001
E=c1000001-0000-0000-0000-000000000001
code() { curl -s -o /dev/null -w "%{http_code}" --max-time 10 "$1"; }
echo "=== MOBIL API yeni uclar (401 = mevcut, 404 = yok) ==="
echo "GET  employees/{id}/permissions              : $(code http://127.0.0.1:8080/api/employees/$E/permissions)"
echo "GET  employees/{id}/special-working-hours    : $(code http://127.0.0.1:8080/api/employees/$E/special-working-hours)"
echo "GET  businesses/{id}/special-working-hours   : $(code http://127.0.0.1:8080/api/businesses/$B/special-working-hours)"
echo "GET  employees/{id}/leaves                   : $(code http://127.0.0.1:8080/api/employees/$E/leaves)"
echo "GET  employees/{id}/schedule-overrides       : $(code http://127.0.0.1:8080/api/employees/$E/schedule-overrides)"
echo "PUT  businesses/{b}/employees/{e}/permissions: $(curl -s -o /dev/null -w '%{http_code}' --max-time 10 -X PUT -H 'Content-Type: application/json' -d '{}' http://127.0.0.1:8080/api/businesses/$B/employees/$E/permissions)"
