#!/usr/bin/env bash
# BE-7 / FE-7 end-to-end test (Execution Plan §1 and §4, D-039): starts the lab and the platform with
# the demo command, then checks every Phase 1 item that can be checked on a running machine and prints
# PASS or FAIL for each step. Exit code 0 and "E2E OK" only if everything passes.
#
#   step 1  item 1     docker compose --profile lab up -d --build; every service running (or a
#                      one-shot service finished with exit code 0), nothing unhealthy
#   step 2  item 2     bash lab/lab-check.sh (interfaces, IPs, tbf, paths, iperf3)
#   step 3  item 4     the demo load: about 5 POST /checkout per second from client (D-028, D-038)
#   step 4  items 3-7, 9  the e2e-check container (compose.yaml, profile "e2e"): the back-end on real lab
#                      data (.github/scripts/lab-backend-check.py), then scripts/e2e/phase1_check.py
# Items 8 (repo protection, CI on main) and 10 (AI contracts) are not about the running machine: see
# docs/demo-script.md.
#
# Run from the repository root, with .env in place (cp .env.example .env, then set the passwords):
#   bash scripts/e2e/e2e.sh            starts what is not running yet, then checks (about 5 minutes)
#   bash scripts/e2e/e2e.sh --fresh    first docker compose down -v: the clean-machine run (T-19)
#   bash scripts/e2e/e2e.sh --quick    lab-check without iperf3
# Needs bash 4+, docker with Compose v2, awk (Linux, macOS with a newer bash, Git Bash on Windows).
set -u
export MSYS_NO_PATHCONV=1   # Git Bash: do not rewrite /paths in docker arguments

COMPOSE="${COMPOSE:-docker compose --profile lab}"
FRESH=0
QUICK=""
for arg in "$@"; do
  case "$arg" in
    --fresh) FRESH=1 ;;
    --quick) QUICK=--quick ;;
    *) echo "Unknown option $arg. Options: --fresh, --quick" >&2; exit 2 ;;
  esac
done
[ -f compose.yaml ] && [ -f lab/lab-check.sh ] || { echo "Run from the repository root." >&2; exit 2; }

results=()
step() {
  local name="$1"
  shift
  echo
  echo "===== $name"
  if "$@"; then results+=("PASS  $name"); else results+=("FAIL  $name"); fi
}

services_up() {
  $COMPOSE up -d --build || return 1
  # Wait until nothing is starting any more (Tempo needs 1 to 2 minutes, team-handoff §2).
  local i states bad
  for i in $(seq 1 90); do
    states="$($COMPOSE ps -a --format '{{.Service}}|{{.State}}|{{.Health}}|{{.ExitCode}}')"
    bad="$(echo "$states" | awk -F'|' '!(($2 == "running" && $3 != "starting" && $3 != "unhealthy") || ($2 == "exited" && $4 == "0"))')"
    [ -z "$bad" ] && break
    sleep 2
  done
  echo "$states"
  [ -z "$bad" ] || { echo "Not running, still starting, unhealthy or failed:"; echo "$bad"; return 1; }
}

orders() {
  $COMPOSE exec -T database-app psql -U checkout -d checkout -Atc 'SELECT count(*) FROM orders;' | tr -d '\r'
}

demo_load() {
  local before after rate
  before="$(orders)" || return 1
  sleep 30
  after="$(orders)" || return 1
  rate="$(awk -v a="$before" -v b="$after" 'BEGIN { printf "%.1f", (b - a) / 30 }')"
  echo "orders: $before -> $after in 30 s = $rate per second (expected about 5)"
  awk -v r="$rate" 'BEGIN { exit !(r >= 4.5 && r <= 5.5) }'
}

if [ "$FRESH" = 1 ]; then
  echo "===== --fresh: removing every container and volume of this project first"
  # Also the no-lab profile: its containers survive a `down` with --profile lab only, and then fail
  # step 1 (found on the first lab-host run, docs/team-handoff.md).
  $COMPOSE --profile no-lab down -v
fi
step "1. Lab and platform start with one command (item 1)" services_up
step "2. lab-check: interfaces, IPs, tbf, paths$([ -z "$QUICK" ] && echo ', iperf3') (item 2)" bash lab/lab-check.sh $QUICK
step "3. Demo load from client, about 5 requests per second (item 4)" demo_load
step "4. Back-end, Prometheus, UI, login stub and Grafana on real lab data (items 3 to 7, 9)" \
  $COMPOSE --profile e2e run --rm e2e-check

echo
echo "===== Summary"
printf '%s\n' "${results[@]}"
echo "Not checked here: item 8 (repo protection, CI green on main) and item 10 (AI contracts), see docs/demo-script.md."
if printf '%s\n' "${results[@]}" | grep -q '^FAIL'; then
  echo "E2E NOT OK"
  exit 1
fi
echo "E2E OK"
