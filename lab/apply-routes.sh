#!/bin/sh
set -eu

case "$(hostname)" in
  R1)
    ip route replace 10.0.6.0/24 via 10.0.3.2
    ip route replace 10.0.5.0/24 via 10.0.2.2
    ;;
  R2)
    ip route replace 10.0.6.0/24 via 10.0.2.1
    ip route replace 10.0.7.0/24 via 10.0.2.1
    ;;
  R3)
    ip route replace 10.0.5.0/24 via 10.0.3.1
    ;;
  client)
    ip route replace 10.0.5.0/24 via 10.0.7.1
    ;;
  checkout)
    ip route replace default via 10.0.5.1
    ;;
  database)
    ip route replace default via 10.0.6.1
    ;;
  *)
    echo "No routing configuration for $(hostname)"
    exit 1
    ;;
esac

echo "Routing configured successfully on $(hostname)"
