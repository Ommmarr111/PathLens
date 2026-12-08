#!/bin/bash
set -u
ping_all() {
  for pair in "checkout 10.0.6.10" "client 10.0.5.10" "database 10.0.7.10" "dns 10.0.6.10"; do
    set -- $pair
    if docker exec "pathlens-$1" ping -c 2 -W 2 "$2" >/dev/null; then echo "  ok   $1 -> $2"; else echo "  FAIL $1 -> $2"; fi
  done
}
echo "== br_netfilter before: $(lsmod | grep -c br_netfilter) / $(sysctl -n net.bridge.bridge-nf-call-iptables 2>&1)"
sudo modprobe br_netfilter; sudo sysctl -w net.bridge.bridge-nf-call-iptables=1
echo "== With br_netfilter on, rule removed"
sudo iptables -D DOCKER-USER -s 10.0.0.0/21 -d 10.0.0.0/21 -j ACCEPT; sudo iptables -S DOCKER-USER
ping_all
echo "== With br_netfilter on, rule back (lab-firewall again)"
docker compose --env-file .env.example --profile lab up lab-firewall 2>&1 | grep allows
ping_all
