#!/bin/sh
# Static routes for the lab (NW-3). Runs at container start (lab/compose.yaml), chosen by hostname.
# Paths (lab/topology.yaml header):
#   client   -> checkout : L7, L2, L5      (R1, R2)
#   checkout -> database : L5, L2, L3, L6  (R2, R1, R3)
# Every host reaches every other host: routers know every subnet, hosts send everything to their router.
set -eu

case "$(hostname)" in
  R1)
    ip route replace 10.0.5.0/24 via 10.0.2.2
    ip route replace 10.0.6.0/24 via 10.0.3.2
    ;;
  R2)
    for subnet in 10.0.3.0/24 10.0.4.0/24 10.0.6.0/24 10.0.7.0/24; do
      ip route replace "$subnet" via 10.0.2.1
    done
    ;;
  R3)
    for subnet in 10.0.2.0/24 10.0.4.0/24 10.0.5.0/24 10.0.7.0/24; do
      ip route replace "$subnet" via 10.0.3.1
    done
    ;;
  client)   ip route replace default via 10.0.7.1 ;;
  checkout) ip route replace default via 10.0.5.1 ;;
  database) ip route replace default via 10.0.6.1 ;;
  dns)      ip route replace default via 10.0.4.1 ;;
  *)
    echo "No routing configuration for $(hostname)"
    exit 1
    ;;
esac

echo "Routing configured on $(hostname)"
