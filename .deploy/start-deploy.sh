#!/bin/bash
sed -i 's/\r$//' /tmp/sequential-deploy.sh
chmod +x /tmp/sequential-deploy.sh
rm -f /tmp/sequential-deploy.log
cd /tmp
nohup bash /tmp/sequential-deploy.sh > /tmp/sequential-deploy.log 2>&1 &
echo "started pid=$!"
sleep 3
echo "--- ilk satirlar ---"
head -5 /tmp/sequential-deploy.log
