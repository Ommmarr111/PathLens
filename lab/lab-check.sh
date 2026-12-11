#!/usr/bin/env bash
# lab-check (NW-6, D-038): checks the RUNNING lab against lab/topology.yaml and prints PASS or FAIL
# for every check, then a summary. Exit code 0 only if everything passes.
#
#   1. every node's container is running
#   2. every interface in topology.yaml exists in its node with the right IP (interface names, IPs)
#   3. both ends of every link are shaped with tbf to the link's capacity_mbps
#   4. every host reaches every other host along the shortest path through the links (traceroute
#      hop by hop: the expected hops are worked out from topology.yaml, not written here)
#   5. iperf3 in both directions of every link measures 85 % to 105 % of capacity_mbps
#
# Run from the repository root while the lab is up (docker compose --profile lab up -d):
#   bash lab/lab-check.sh            all checks (about 1 minute)
#   bash lab/lab-check.sh --quick    without iperf3 (a few seconds)
# Needs bash 4+, docker, awk, grep (Linux, macOS with a newer bash, Git Bash on Windows).
set -u
export MSYS_NO_PATHCONV=1   # Git Bash: do not rewrite /paths in docker exec arguments

TOPOLOGY="${TOPOLOGY:-lab/topology.yaml}"
QUICK=0
[ "${1:-}" = "--quick" ] && QUICK=1
[ -f "$TOPOLOGY" ] || { echo "Run from the repository root: $TOPOLOGY not found." >&2; exit 2; }

passed=0
failed=0
pass() { echo "PASS  $*"; passed=$((passed + 1)); }
fail() { echo "FAIL  $*"; failed=$((failed + 1)); }

# Container of a node: pathlens-<lower-case id> (lab/compose.yaml).
container() { echo "pathlens-$(echo "$1" | tr '[:upper:]' '[:lower:]')"; }
in_node() { local node="$1"; shift; docker exec "$(container "$node")" "$@" 2>/dev/null; }

# ---------- read topology.yaml (one-line flow maps, as its rules require) ----------
declare -A TYPE IP_OF CAP LINK_A LINK_B NEIGHBOURS
NODES=()
LINKS=()
while read -r id type; do
  NODES+=("$id")
  TYPE[$id]=$type
done < <(awk '/^  - id: /{id=$3} /^    type: /{print id, $2}' "$TOPOLOGY")
# Interface "R1:eth0" -> ip; and node|link -> ip.
declare -A IF_IP IF_LINK NODE_LINK_IP
while read -r ifid ip link; do
  IF_IP[$ifid]=$ip
  IF_LINK[$ifid]=$link
  NODE_LINK_IP["${ifid%%:*}|$link"]=$ip
done < <(grep -oE '\{id: "[^"]+", ip: [0-9.]+, link: L[0-9]+\}' "$TOPOLOGY" \
          | sed -E 's/\{id: "([^"]+)", ip: ([0-9.]+), link: (L[0-9]+)\}/\1 \2 \3/')
while read -r id a b cap; do
  LINKS+=("$id")
  LINK_A[$id]=$a
  LINK_B[$id]=$b
  CAP[$id]=$cap
  NEIGHBOURS[${a%%:*}]+=" ${b%%:*}|$id"
  NEIGHBOURS[${b%%:*}]+=" ${a%%:*}|$id"
done < <(grep -oE '\{id: L[0-9]+, a: "[^"]+", +b: "[^"]+", +capacity_mbps: [0-9]+' "$TOPOLOGY" \
          | sed -E 's/\{id: (L[0-9]+), a: "([^"]+)", +b: "([^"]+)", +capacity_mbps: ([0-9]+)/\1 \2 \3 \4/')

echo "== topology: ${#NODES[@]} nodes, ${#LINKS[@]} links, ${#IF_IP[@]} interfaces ($TOPOLOGY)"
[ "${#NODES[@]}" -gt 0 ] && [ "${#LINKS[@]}" -gt 0 ] || { echo "Could not read $TOPOLOGY." >&2; exit 2; }

# ---------- 1. containers ----------
echo "== 1. containers running"
for node in "${NODES[@]}"; do
  if [ "$(docker inspect -f '{{.State.Running}}' "$(container "$node")" 2>/dev/null)" = "true" ]; then
    pass "$node: $(container "$node") is running"
  else
    fail "$node: $(container "$node") is not running"
  fi
done

# ---------- 2. interfaces and IPs ----------
echo "== 2. interface names and IPs"
for ifid in $(printf '%s\n' "${!IF_IP[@]}" | sort); do
  node=${ifid%%:*}
  dev=${ifid#*:}
  ip=${IF_IP[$ifid]}
  if in_node "$node" ip -4 -o addr show dev "$dev" | grep -q "inet $ip/"; then
    pass "$ifid has $ip (${IF_LINK[$ifid]})"
  else
    fail "$ifid: expected $ip, found: $(in_node "$node" ip -4 -o addr show dev "$dev" | awk '{print $4}' | tr '\n' ' ')"
  fi
done

# ---------- 3. shaping ----------
echo "== 3. tbf on both ends = capacity_mbps"
for link in "${LINKS[@]}"; do
  for end in "${LINK_A[$link]}" "${LINK_B[$link]}"; do
    rate=$(in_node "${end%%:*}" tc qdisc show dev "${end#*:}" | grep -oE 'tbf .* rate [0-9]+Mbit' | grep -oE '[0-9]+Mbit$')
    if [ "$rate" = "${CAP[$link]}Mbit" ]; then
      pass "$link $end: tbf $rate"
    else
      fail "$link $end: expected tbf ${CAP[$link]}Mbit, found '${rate:-none}'"
    fi
  done
done

# ---------- 4. paths ----------
# Shortest path by links (breadth-first), as the back-end's path function does on the same graph.
# Prints the expected traceroute hops: the IP of each next node on the link it is reached by.
expected_hops() {
  local src=$1 dst=$2 queue=("$1") head=0 node entry next link
  declare -A seen=(["$1"]=1) via_node via_link
  while [ $head -lt ${#queue[@]} ]; do
    node=${queue[$head]}; head=$((head + 1))
    [ "$node" = "$dst" ] && break
    # Hosts do not forward: only routers (and the source) are crossed.
    [ "$node" != "$src" ] && [ "${TYPE[$node]}" != "router" ] && continue
    for entry in ${NEIGHBOURS[$node]}; do
      next=${entry%%|*}; link=${entry#*|}
      [ -n "${seen[$next]:-}" ] && continue
      seen[$next]=1; via_node[$next]=$node; via_link[$next]=$link
      queue+=("$next")
    done
  done
  [ -n "${seen[$dst]:-}" ] || return 1
  local hops=() n=$dst
  while [ "$n" != "$src" ]; do
    hops=("${NODE_LINK_IP[$n|${via_link[$n]}]}" "${hops[@]}")
    n=${via_node[$n]}
  done
  echo "${hops[*]}"
}

echo "== 4. paths between hosts (traceroute)"
HOSTS=()
for node in "${NODES[@]}"; do [ "${TYPE[$node]}" = "host" ] && HOSTS+=("$node"); done
for src in "${HOSTS[@]}"; do
  for dst in "${HOSTS[@]}"; do
    [ "$src" = "$dst" ] && continue
    want=$(expected_hops "$src" "$dst") || { fail "$src -> $dst: no path in topology.yaml"; continue; }
    dst_ip=${want##* }
    got=$(in_node "$src" traceroute -n -w 1 -q 1 -m 8 "$dst_ip" | awk '$1 ~ /^[0-9]+$/ {print $2}' | tr '\n' ' ' | sed 's/ $//')
    if [ "$got" = "$want" ]; then
      pass "$src -> $dst: $got"
    else
      fail "$src -> $dst: expected '$want', got '$got'"
    fi
  done
done

# ---------- 5. capacity ----------
if [ $QUICK -eq 1 ]; then
  echo "== 5. capacity (iperf3): skipped (--quick)"
else
  echo "== 5. capacity with iperf3, both directions (85 % to 105 % of capacity_mbps)"
  for link in "${LINKS[@]}"; do
    a=${LINK_A[$link]}; b=${LINK_B[$link]}
    server=${b%%:*}; client=${a%%:*}; server_ip=${IF_IP[$b]}
    for direction in "" "-R"; do
      if [ -z "$direction" ]; then label="$a -> $b"; else label="$b -> $a"; fi
      in_node "$server" pkill iperf3 >/dev/null 2>&1
      docker exec -d "$(container "$server")" iperf3 -s -1 -B "$server_ip" >/dev/null 2>&1
      sleep 1
      mbit=$(in_node "$client" iperf3 -c "$server_ip" -t 4 -f m $direction | awk '/receiver/ {for (i = 1; i <= NF; i++) if ($i == "Mbits/sec") print $(i - 1)}' | tail -1)
      if [ -n "$mbit" ] && awk -v m="$mbit" -v c="${CAP[$link]}" 'BEGIN { exit !(m >= 0.85 * c && m <= 1.05 * c) }'; then
        pass "$link $label: $mbit Mbit/s (capacity ${CAP[$link]})"
      else
        fail "$link $label: ${mbit:-no result} Mbit/s, expected 85-105 % of ${CAP[$link]}"
      fi
    done
  done
fi

echo "== $passed passed, $failed failed"
if [ $failed -eq 0 ]; then echo "LAB OK"; else echo "LAB NOT OK"; fi
[ $failed -eq 0 ]
