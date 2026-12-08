#!/bin/sh
# tc tbf shaping (NW-4). TBF lists "<ifname>:<Mbit>" pairs, set per node in lab/compose.yaml.
# The rates must equal capacity_mbps in lab/topology.yaml on both ends of every link;
# scripts/tests/test_lab_compose.py checks that in CI.
# burst = rate / 250 (the minimum tc-tbf(8) gives is rate / HZ; 250 is a common HZ) [to confirm with iperf3, NW-4].
set -eu

for pair in $TBF; do
  dev="${pair%%:*}"
  mbit="${pair##*:}"
  burst_kbit=$((mbit * 4))
  if [ "$burst_kbit" -lt 32 ]; then burst_kbit=32; fi
  tc qdisc replace dev "$dev" root tbf rate "${mbit}mbit" burst "${burst_kbit}kbit" latency 50ms
  echo "tbf on $(hostname):$dev = ${mbit} Mbit/s"
done
