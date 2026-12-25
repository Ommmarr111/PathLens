#!/usr/bin/env bash
# Can the engine see the answer? Run after the faults, while everything is still up:  bash study/independence.sh <network> <batch folder>
# 1. The back-end is the code of the branch engine-0.3, the AI service that of main, and that code never names the fault list or the fault log.
# 2. No container can open the fault list, the fault log, the plan or the witness's notes.
# 3. No evidence bundle contains a fault command, a scenario name or a run number.
set -u
NETWORK="$1"
BATCH="$2"
bad=0
ok() { echo "PASS  $*"; }
no() { echo "FAIL  $*"; bad=1; }

if git diff --quiet origin/engine-0.3 -- backend && git diff --quiet origin/main -- ai-service db/platform/001_schema.sql db/platform/003_topology_path.sql; then
  ok "back-end and rules are those of engine-0.3 ($(git rev-parse --short origin/engine-0.3)), the rest is that of main ($(git rev-parse --short origin/main))"
else
  no "back-end, rules, AI service or path search are not the ones to test"
fi
if grep -rnE 'fault_log|scenario-catalogue|scenario_id|fault_type|plan\.json|witness' backend/src backend/config ai-service/pathlens_ai ai-service/prompts; then
  no "the code names the ground truth"
else
  ok "the code never names the fault list or the fault log"
fi

mounts=$(docker ps -q | xargs docker inspect -f '{{$n := .Name}}{{range .Mounts}}{{if eq .Type "bind"}}{{$n}} {{.Source}}{{"\n"}}{{end}}{{end}}' | sort -u)
seen=$(echo "$mounts" | grep -E "contracts|scripts|/study|$BATCH" || true)
if [ -z "$seen" ]; then ok "no container has a folder with the ground truth ($(echo "$mounts" | grep -c .) mounted files checked)"; else no "mounted: $seen"; fi
found=$(for name in backend ai-service prometheus tempo; do
  id=$(docker ps -q --filter "label=com.docker.compose.service=$name"); [ -n "$id" ] || continue
  docker export "$id" | tar -t 2>/dev/null | grep -E 'fault_log|scenario-catalogue\.json|plan\.json|witness\.jsonl' | sed "s/^/$name: /"
done)
if [ -z "$found" ]; then ok "no such file inside back-end, AI service, Prometheus or Tempo"; else no "files: $found"; fi

words=$(python3 -c 'import json; print("|".join(e["scenario"]["scenario_id"] for e in json.load(open("study/networks/'"$NETWORK"'/plan.json"))["runs"]))')
if hits=$(grep -lEi "netem|iperf|tc qdisc|docker|run-0[0-9]{3}|$words" "$BATCH"/*.bundle.json); then
  no "bundles that contain a fault command, scenario or run: $hits"
else
  ok "no fault command, scenario or run number in $(ls "$BATCH"/*.bundle.json | wc -l) bundles"
fi
exit $bad
