#!/bin/sh
# Lets routed traffic between lab subnets (10.40.0.0/18) cross the Docker bridges.
# Docker's DOCKER-INTERNAL rules drop traffic on an internal network unless the address is in that
# network's subnet, but routed lab traffic (e.g. 10.0.5.10 -> 10.0.6.10 over L2) is not. These rules
# only see bridged traffic when br_netfilter is on (net.bridge.bridge-nf-call-iptables = 1). Measured
# on Docker 29.4 (D-033): br_netfilter on and no rule, every host pair fails; with the rule, all pass;
# br_netfilter off, all pass either way. DOCKER-USER is the chain Docker leaves to the user.
# Runs once from the lab-firewall service (host network); idempotent, harmless where not needed.
set -eu

iptables -C DOCKER-USER -s 10.40.0.0/18 -d 10.40.0.0/18 -j ACCEPT 2>/dev/null ||
  iptables -I DOCKER-USER 1 -s 10.40.0.0/18 -d 10.40.0.0/18 -j ACCEPT

echo "DOCKER-USER allows 10.40.0.0/18 <-> 10.40.0.0/18"
