#!/bin/bash
SAP='#$06BahcaDuvarindanAstim06$#'

echo "########## 1) CONTAINERS ##########"
docker ps -a --format "{{.Names}} | {{.Status}}" | head -10

echo "########## 2) HEALTH (retry) ##########"
for i in 1 2 3 4 5 6; do
  CODE=$(curl -s -o /dev/null -w "%{http_code}" --max-time 10 http://127.0.0.1:8080/health)
  echo "attempt=$i code=$CODE"
  if [ "$CODE" = "200" ]; then break; fi
  sleep 10
done

echo "########## 3) MOBIL API LOG TAIL ##########"
docker logs --tail 60 appointman-api 2>&1 | tail -60

echo "########## 4) BACKOFFICE API LOG TAIL ##########"
docker logs --tail 25 appointman-backoffice-api-1 2>&1 | tail -25

echo "########## 5) DONE ##########"
