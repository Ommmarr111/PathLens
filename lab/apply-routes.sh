#!/bin/sh
# Static routes of the pilot network, written by pilot/make_network.py: the shortest way by number of links.
set -eu

case "$(hostname)" in
  client)
    ip route replace default via 10.40.23.1
    ;;
  checkout)
    ip route replace default via 10.40.31.1
    ;;
  database)
    ip route replace default via 10.40.28.1
    ;;
  dns)
    ip route replace default via 10.40.24.1
    ;;
  A)
    ip route replace 10.40.22.0/24 via 10.40.25.2
    ip route replace 10.40.23.0/24 via 10.40.30.2
    ip route replace 10.40.24.0/24 via 10.40.25.2
    ip route replace 10.40.26.0/24 via 10.40.21.2
    ip route replace 10.40.27.0/24 via 10.40.25.2
    ip route replace 10.40.29.0/24 via 10.40.30.2
    ip route replace 10.40.31.0/24 via 10.40.21.2
    ip route replace 10.40.32.0/24 via 10.40.21.2
    ip route replace 10.40.33.0/24 via 10.40.21.2
    ip route replace 10.40.34.0/24 via 10.40.30.2
    ;;
  B)
    ip route replace 10.40.21.0/24 via 10.40.32.1
    ip route replace 10.40.22.0/24 via 10.40.32.1
    ip route replace 10.40.23.0/24 via 10.40.26.1
    ip route replace 10.40.24.0/24 via 10.40.32.1
    ip route replace 10.40.25.0/24 via 10.40.32.1
    ip route replace 10.40.27.0/24 via 10.40.32.1
    ip route replace 10.40.28.0/24 via 10.40.32.1
    ip route replace 10.40.29.0/24 via 10.40.26.1
    ip route replace 10.40.30.0/24 via 10.40.32.1
    ip route replace 10.40.31.0/24 via 10.40.33.1
    ip route replace 10.40.34.0/24 via 10.40.26.1
    ;;
  C)
    ip route replace 10.40.21.0/24 via 10.40.33.2
    ip route replace 10.40.22.0/24 via 10.40.33.2
    ip route replace 10.40.23.0/24 via 10.40.33.2
    ip route replace 10.40.24.0/24 via 10.40.33.2
    ip route replace 10.40.25.0/24 via 10.40.33.2
    ip route replace 10.40.26.0/24 via 10.40.33.2
    ip route replace 10.40.27.0/24 via 10.40.33.2
    ip route replace 10.40.28.0/24 via 10.40.33.2
    ip route replace 10.40.29.0/24 via 10.40.33.2
    ip route replace 10.40.30.0/24 via 10.40.33.2
    ip route replace 10.40.32.0/24 via 10.40.33.2
    ip route replace 10.40.34.0/24 via 10.40.33.2
    ;;
  D)
    ip route replace 10.40.21.0/24 via 10.40.25.1
    ip route replace 10.40.23.0/24 via 10.40.25.1
    ip route replace 10.40.26.0/24 via 10.40.22.1
    ip route replace 10.40.28.0/24 via 10.40.25.1
    ip route replace 10.40.29.0/24 via 10.40.27.2
    ip route replace 10.40.30.0/24 via 10.40.25.1
    ip route replace 10.40.31.0/24 via 10.40.22.1
    ip route replace 10.40.32.0/24 via 10.40.22.1
    ip route replace 10.40.33.0/24 via 10.40.22.1
    ip route replace 10.40.34.0/24 via 10.40.25.1
    ;;
  E)
    ip route replace 10.40.23.0/24 via 10.40.21.1
    ip route replace 10.40.24.0/24 via 10.40.22.2
    ip route replace 10.40.25.0/24 via 10.40.21.1
    ip route replace 10.40.26.0/24 via 10.40.32.2
    ip route replace 10.40.27.0/24 via 10.40.22.2
    ip route replace 10.40.28.0/24 via 10.40.21.1
    ip route replace 10.40.29.0/24 via 10.40.32.2
    ip route replace 10.40.30.0/24 via 10.40.21.1
    ip route replace 10.40.31.0/24 via 10.40.32.2
    ip route replace 10.40.33.0/24 via 10.40.32.2
    ip route replace 10.40.34.0/24 via 10.40.21.1
    ;;
  F)
    ip route replace 10.40.21.0/24 via 10.40.30.1
    ip route replace 10.40.22.0/24 via 10.40.30.1
    ip route replace 10.40.24.0/24 via 10.40.30.1
    ip route replace 10.40.25.0/24 via 10.40.30.1
    ip route replace 10.40.26.0/24 via 10.40.34.1
    ip route replace 10.40.27.0/24 via 10.40.30.1
    ip route replace 10.40.28.0/24 via 10.40.30.1
    ip route replace 10.40.29.0/24 via 10.40.34.1
    ip route replace 10.40.31.0/24 via 10.40.34.1
    ip route replace 10.40.32.0/24 via 10.40.34.1
    ip route replace 10.40.33.0/24 via 10.40.34.1
    ;;
  G)
    ip route replace 10.40.21.0/24 via 10.40.34.2
    ip route replace 10.40.22.0/24 via 10.40.29.2
    ip route replace 10.40.23.0/24 via 10.40.34.2
    ip route replace 10.40.24.0/24 via 10.40.29.2
    ip route replace 10.40.25.0/24 via 10.40.34.2
    ip route replace 10.40.27.0/24 via 10.40.29.2
    ip route replace 10.40.28.0/24 via 10.40.34.2
    ip route replace 10.40.30.0/24 via 10.40.34.2
    ip route replace 10.40.31.0/24 via 10.40.26.2
    ip route replace 10.40.32.0/24 via 10.40.26.2
    ip route replace 10.40.33.0/24 via 10.40.26.2
    ;;
  H)
    ip route replace 10.40.21.0/24 via 10.40.27.1
    ip route replace 10.40.22.0/24 via 10.40.27.1
    ip route replace 10.40.23.0/24 via 10.40.29.1
    ip route replace 10.40.24.0/24 via 10.40.27.1
    ip route replace 10.40.25.0/24 via 10.40.27.1
    ip route replace 10.40.26.0/24 via 10.40.29.1
    ip route replace 10.40.28.0/24 via 10.40.27.1
    ip route replace 10.40.30.0/24 via 10.40.27.1
    ip route replace 10.40.31.0/24 via 10.40.29.1
    ip route replace 10.40.32.0/24 via 10.40.29.1
    ip route replace 10.40.33.0/24 via 10.40.29.1
    ip route replace 10.40.34.0/24 via 10.40.29.1
    ;;
  *)
    echo "No routing configuration for $(hostname)"
    exit 1
    ;;
esac

echo "Routing configured on $(hostname)"
