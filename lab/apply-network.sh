#!/bin/sh
# Addresses and routes of one node of a network that lab/network.sh runs (D-092). Both come from the node's variables in
# lab/generated/compose.yaml:
#   LINKS   "<port>/<own IP>/<IP of the other end>" for every port
#   ROUTES  "<IP>/<next hop>" for every other IP of the network
# Docker gives every port an address of its own (198.18.0.0/15); the addresses of the topology file replace it. So the file
# can use any range, also one that this computer or another Docker network uses.
# Safe to run again: lab/network.sh does that after a cut link, because a cut takes the routes away.
set -eu

# Docker's way out through the management network. Traffic of the lab must never take it.
ip route del default 2>/dev/null || true

for link in $LINKS; do
  dev="${link%%/*}"
  ips="${link#*/}"
  ip addr flush dev "$dev" to 198.18.0.0/15
  ip addr replace "${ips%/*}" peer "${ips#*/}" dev "$dev"
done

for route in $ROUTES; do
  # While another link of this node is cut, the way over it does not exist. Its repair runs this script again.
  ip route replace "${route%/*}" via "${route#*/}" 2>/dev/null || echo "No way to ${route%/*}: the link to ${route#*/} is down"
done

echo "Routing configured on $(hostname)"
