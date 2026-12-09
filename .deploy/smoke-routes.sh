#!/bin/bash
B=b1000001-0000-0000-0000-000000000001
code() { curl -s -o /dev/null -w "%{http_code}" --max-time 10 "$1"; }

echo "=== BACKOFFICE (nginx :8081) ==="
echo "owner employees        : $(code http://127.0.0.1:8081/api/v1/owner/businesses/$B/employees)"
echo "owner timeoffs         : $(code http://127.0.0.1:8081/api/v1/owner/businesses/$B/time-offs)"
echo "owner special hours    : $(code http://127.0.0.1:8081/api/v1/owner/businesses/$B/special-working-hours)"
echo "olmayan route (404)    : $(code http://127.0.0.1:8081/api/v1/owner/businesses/$B/olmayan-route)"

echo "=== MOBIL API (:8080) ==="
echo "employee permissions   : $(code http://127.0.0.1:8080/api/employees/permissions)"
echo "employee special hours : $(code http://127.0.0.1:8080/api/employees/special-working-hours)"
echo "olmayan route (404)    : $(code http://127.0.0.1:8080/api/employees/olmayan-route)"
echo "health                 : $(code http://127.0.0.1:8080/health)"
