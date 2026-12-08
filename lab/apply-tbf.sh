#!/bin/sh
# tc tbf shaping (NW-4). TBF lists "<ifname>:<Mbit>" pairs, set per node in lab/compose.yaml.
# The rates must equal capacity_mbps in lab/topology.yaml on both ends of every link;
# scripts/tests/test_lab_compose.py checks that in CI.
# burst = rate / 250, at least 32 kbit (40 kbit at 10 Mbit, 400 kbit at 100 Mbit). tc-tbf(8): the bucket must hold
# at least one MTU and rate / HZ; rate / 250 covers kernels with HZ 250 or more. Measured in CI (D-033): every burst
# from 20 kbit up gives 9.5 Mbit/s TCP on a 10 Mbit link and 95.6 Mbit/s on 100 Mbit; 10 kbit (< one MTU) passes
# nothing. A small burst keeps microbursts visible as drops (Fault 8), so it is not raised further.
set -eu

for pair in $TBF; do
  dev="${pair%%:*}"
  mbit="${pair##*:}"
  burst_kbit=$((mbit * 4))
  if [ "$burst_kbit" -lt 32 ]; then burst_kbit=32; fi
  tc qdisc replace dev "$dev" root tbf rate "${mbit}mbit" burst "${burst_kbit}kbit" latency 50ms
  echo "tbf on $(hostname):$dev = ${mbit} Mbit/s"
done
