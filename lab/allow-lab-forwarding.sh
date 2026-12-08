#!/bin/sh
# Lets routed traffic between lab subnets (10.0.0.0/21) cross the Docker bridges.
# Docker drops traffic on an internal network unless both addresses are in that network's subnet,
# but routed lab traffic (e.g. 10.0.5.10 -> 10.0.6.10 over L2) is not. DOCKER-USER is the chain
# Docker leaves to the user. Runs once from the lab-firewall service (host network); idempotent.
set -eu

iptables -C DOCKER-USER -s 10.0.0.0/21 -d 10.0.0.0/21 -j ACCEPT 2>/dev/null ||
  iptables -I DOCKER-USER 1 -s 10.0.0.0/21 -d 10.0.0.0/21 -j ACCEPT

echo "DOCKER-USER allows 10.0.0.0/21 <-> 10.0.0.0/21"
