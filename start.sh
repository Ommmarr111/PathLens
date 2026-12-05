#!/bin/bash
set -e

cd "$(dirname "$0")"

echo "Starting PathLens..."
docker compose -p topology -f lab/compose.yaml up -d

echo "Configuring Docker Firewall..."
docker run --rm --privileged --network host nicolaka/netshoot:latest sh -c '
iptables -C DOCKER-USER -s 10.0.0.0/21 -d 10.0.0.0/21 -j ACCEPT 2>/dev/null ||
iptables -I DOCKER-USER 1 -s 10.0.0.0/21 -d 10.0.0.0/21 -j ACCEPT
'

echo "Configuring Router Routes..."

docker exec pathlens-r1 ip route replace 10.0.5.0/24 via 10.0.2.2
docker exec pathlens-r1 ip route replace 10.0.6.0/24 via 10.0.3.2

docker exec pathlens-r2 ip route replace 10.0.3.0/24 via 10.0.2.1
docker exec pathlens-r2 ip route replace 10.0.4.0/24 via 10.0.2.1
docker exec pathlens-r2 ip route replace 10.0.6.0/24 via 10.0.2.1
docker exec pathlens-r2 ip route replace 10.0.7.0/24 via 10.0.2.1

docker exec pathlens-r3 ip route replace 10.0.2.0/24 via 10.0.3.1
docker exec pathlens-r3 ip route replace 10.0.4.0/24 via 10.0.3.1
docker exec pathlens-r3 ip route replace 10.0.5.0/24 via 10.0.3.1
docker exec pathlens-r3 ip route replace 10.0.7.0/24 via 10.0.3.1

echo "Configuring Default Gateways..."

docker exec pathlens-client ip route replace default via 10.0.7.1
docker exec pathlens-checkout ip route replace default via 10.0.5.1
docker exec pathlens-database ip route replace default via 10.0.6.1
docker exec pathlens-dns ip route replace default via 10.0.4.1

echo "PathLens started successfully!"
