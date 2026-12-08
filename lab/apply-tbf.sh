#!/bin/sh
set -eu

for dev in $TBF_DEVICES; do
    echo "Applying TBF on ${HOSTNAME}:${dev}"

    tc qdisc replace dev "$dev" root tbf \
        rate 10mbit \
        burst 32kbit \
        latency 50ms
done

echo "TBF configuration applied successfully."
