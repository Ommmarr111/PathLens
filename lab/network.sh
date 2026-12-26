#!/usr/bin/env bash
# Runs the network of any topology file on this computer, measured by Prometheus and shown in PathLens (D-092).
#
#   bash lab/network.sh up my-network.yaml       start it, with the whole platform (stops what is running first)
#   bash lab/network.sh break L7                 cut a link
#   bash lab/network.sh break L7 slow            or make it slow: 200 ms more on every packet
#   bash lab/network.sh break L7 lossy           or let it lose 5 % of the packets
#   bash lab/network.sh repair L7                the link works again
#   bash lab/network.sh down                     stop everything; the stored incidents stay
#
# lab/topology.yaml shows the form of the file, lab/examples has another network. Every router becomes three small
# containers and every host one; the service of `monitoring` is played by the demo checkout app (scripts/network_files.py).
# Needs .env (cp .env.example .env, then set the passwords), docker with Compose v2, bash, tar, awk
# (Linux, macOS, Git Bash on Windows).
set -euo pipefail
export MSYS_NO_PATHCONV=1   # Git Bash: do not rewrite /paths in docker arguments

COMPOSE="${COMPOSE:-docker compose --profile lab}"
HERE=lab/generated
USAGE="Usage: bash lab/network.sh up <topology file> | break <link> [cut|slow|lossy] | repair <link> | down"
die() { echo "$*" >&2; exit 1; }

# The same Compose model as always, with the lab files of the network in $HERE.
network() { LAB_COMPOSE=./$HERE/compose.yaml TOPOLOGY_FILE=./$HERE/topology.yaml $COMPOSE "$@"; }

stop_all() {
  # --remove-orphans: also the containers of the other network, or of the lab.
  if [ -f "$HERE/compose.yaml" ]; then network down --remove-orphans; fi
  $COMPOSE --profile no-lab down --remove-orphans
}

# Lines of "{labels} => value @[time]".
ask_prometheus() { network exec -T prometheus promtool query instant http://localhost:9090 "$1" 2>/dev/null | tr -d '\r'; }

platform_sql() { network exec -T platform-db psql -U platform -d platform -v ON_ERROR_STOP=1 "$@" | tr -d '\r'; }

up() {
  [ -f "$1" ] || die "There is no file $1."
  [ -f "$ROOT/.env" ] || [ -n "${PLATFORM_DB_PASSWORD:-}" ] || die "First: cp .env.example .env, and set the passwords in it."
  local new="$ROOT/lab/generated.new"
  rm -rf "$new" && mkdir -p "$new"
  # Read before the folder changes, and before anything stops: with a wrong file the running network stays.
  (cd "$ROOT" && $COMPOSE build -q network-files < /dev/null)
  (cd "$ROOT" && COMPOSE_IGNORE_ORPHANS=true $COMPOSE --progress quiet run --rm -T network-files) < "$1" > "$new/files.tar" || { rm -rf "$new"; exit 1; }
  tar -x -f "$new/files.tar" -C "$new"
  rm "$new/files.tar"
  # The back-end loads a file only when it changed, and a network from the UI may have replaced this one since.
  printf '\n# Started by lab/network.sh, %s\n' "$(date -u +%Y-%m-%dT%H:%M:%SZ)" >> "$new/topology.yaml"
  cd "$ROOT"
  echo "== Stopping what is running"
  stop_all
  rm -rf "$HERE" && mv "$new" "$HERE"
  echo "== Starting the network of $1"
  network up -d --build
  # A database from before D-091 has no place for the network's roles (db/platform/README.md).
  if [ "$(platform_sql -Atc "SELECT to_regclass('monitoring') IS NULL")" = t ]; then
    echo "== Bringing the platform database up to date"
    platform_sql -q -f /docker-entrypoint-initdb.d/upgrades/any-network.sql
    network restart backend
  fi
  wait_until_measured
  wait_until_quiet
  echo
  echo "The network runs: http://$(network port frontend 80 | tr -d '\r' | sed 's/.*:/localhost:/')/topology"
  echo "Cut a link and watch it: bash lab/network.sh break $(awk 'NR == 1 { print $1 }' "$HERE/links.txt")"
}

wait_until_measured() {
  local wanted healthy i
  wanted="$(grep -c ' dst: ' "$HERE/prometheus.yml")"
  echo "== Waiting until all $wanted probes answer (up to 3 minutes)"
  for i in $(seq 1 36); do
    # 20 s: longer than the 15 s in which a failed probe can still open an incident (wait_until_quiet).
    healthy="$(ask_prometheus 'count(min_over_time(probe_success[20s]) == 1 and count_over_time(probe_success[20s]) >= 18)' | sed -n 's/.*=> \([0-9]*\) .*/\1/p' || true)"
    echo "   ${healthy:-0} of $wanted"
    [ "$healthy" = "$wanted" ] && return 0
    sleep 5
  done
  echo "These do not answer:"
  ask_prometheus 'up{job=~"blackbox-icmp|uptime_checkout|dns_lookup"} unless min_over_time(probe_success[20s]) == 1' | sed 's/ => .*//'
  die "The network runs, but not everything in it. docker ps -a shows the containers."
}

# While everything starts, the service does not answer yet, and that can open an incident. A link broken before it closes
# would end up in that old incident.
wait_until_quiet() {
  local i
  for i in $(seq 1 30); do
    [ "$(platform_sql -Atc "SELECT count(*) FROM incident WHERE status = 'open'")" = 0 ] && return 0
    [ "$i" = 1 ] && echo "== Waiting until the incident of the start closes (about a minute)"
    sleep 5
  done
  echo "An incident is still open: see the Incidents page."
}

# Sets A and B, the ends of a link like farm:p5.
find_link() {
  [ -f "$HERE/links.txt" ] || die "No network runs yet: bash lab/network.sh up <topology file>"
  local found
  found="$(awk -v link="$1" '$1 == link { print $2, $3 }' "$HERE/links.txt")"
  [ -n "$found" ] || die "There is no link $1. The links: $(awk '{ printf "%s ", $1 }' "$HERE/links.txt")"
  read -r A B <<< "$found"
}

# in_node <end> <command>: runs it in the container of the end's node (scripts/network_files.py names them).
in_node() { local node="${1%%:*}"; shift; docker exec "pathlens-node.$(echo "$node" | tr '[:upper:]' '[:lower:]')" "$@"; }

repair() {
  in_node "$A" ip link set "${A#*:}" up
  # apply-tbf.sh puts the speed limit back in the place of the delay or the loss, apply-routes.sh what the cut took away.
  for end in "$A" "$B"; do
    in_node "$end" sh -c 'sh /lab/apply-tbf.sh && sh /lab/apply-routes.sh' > /dev/null
  done
}

# The commands and values of contracts/ai/scenario-catalogue.json.
break_link() {
  repair
  case "$1" in
    cut) in_node "$A" ip link set "${A#*:}" down ;;
    slow) netem delay 200ms ;;
    lossy) netem loss 5% ;;
    *) die "$USAGE" ;;
  esac
}

netem() {
  in_node "$A" tc qdisc replace dev "${A#*:}" root netem "$@" ||
    die "The Linux kernel under this Docker cannot do that (it has no sch_netem). Cutting a link always works."
}

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
case "${1:-}:$#" in
  up:2) up "$2" ;;
  break:2 | break:3)
    cd "$ROOT"
    find_link "$2"
    break_link "${3:-cut}"
    echo "$2 is broken (${3:-cut}): $A to $B. To end it: bash lab/network.sh repair $2" ;;
  repair:2)
    cd "$ROOT"
    find_link "$2"
    repair
    echo "$2 works again. The incident closes after about a minute." ;;
  down:1)
    cd "$ROOT"
    stop_all ;;
  *) die "$USAGE" ;;
esac
