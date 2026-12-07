#!/bin/bash
echo "=== WHOAMI ==="
whoami
echo "=== DOCKER VERSION ==="
docker --version 2>&1 | head -3
echo "=== DOCKER PS -A ==="
docker ps -a 2>&1 | head -30
echo "=== /opt LIST ==="
ls -1 /opt 2>/dev/null | head -30
echo "=== /root LIST ==="
ls -1 /root 2>/dev/null | head -30
echo "=== COMPOSE FILES ==="
find /opt /root /var/www /srv /home -maxdepth 3 -name "docker-compose*.yml" -not -path "*/node_modules/*" 2>/dev/null | head -20
echo "=== GIT REPOS ==="
find /opt /root /var/www /srv /home -maxdepth 3 -name ".git" -type d -not -path "*/node_modules/*" 2>/dev/null | head -20
echo "=== DONE ==="
