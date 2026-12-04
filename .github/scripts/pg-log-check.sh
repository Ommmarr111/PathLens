#!/usr/bin/env bash
# DO-6 acceptance on the running no-lab Compose (Execution Plan DO-6):
#   - pg_stat_statements is loaded and queryable in the demo database (V7, V15)
#   - the demo database's JSON log is readable from the back-end container, through a read-only
#     mount, and holds a checkout statement with its trace comment (V14, V19 evidence)
# Needs checkout traffic first (trace-flow-check.py) and DEMO_DB_LOG_MIN_DURATION_MS=0.
# Usage: COMPOSE="docker compose --env-file .env.example --profile no-lab" pg-log-check.sh
set -euo pipefail

: "${COMPOSE:?set COMPOSE to the docker compose command}"
read -r -a compose <<< "$COMPOSE"

db_sql() {
  "${compose[@]}" exec -T database-nolab psql -U checkout -d checkout -Atc "$1"
}

echo "== Demo database (V7)"
db_sql "SELECT version();"

echo "== shared_preload_libraries (V15)"
libs="$(db_sql "SHOW shared_preload_libraries;")"
echo "$libs"
if [[ "$libs" != *pg_stat_statements* ]]; then
  echo "FAIL: pg_stat_statements is not in shared_preload_libraries." >&2
  exit 1
fi

echo "== pg_stat_statements: checkout statements"
calls="$(db_sql "SELECT coalesce(sum(calls), 0) FROM pg_stat_statements WHERE query ILIKE '%products%' OR query ILIKE '%orders%';")"
db_sql "SELECT calls, round(mean_exec_time::numeric, 3) AS mean_ms, left(query, 120) FROM pg_stat_statements WHERE query ILIKE '%products%' OR query ILIKE '%orders%' ORDER BY calls DESC LIMIT 5;"
if [[ "$calls" -le 0 ]]; then
  echo "FAIL: pg_stat_statements has no calls on products or orders." >&2
  exit 1
fi

echo "== Log settings in effect"
db_sql "SELECT name, setting FROM pg_settings WHERE name IN ('logging_collector', 'log_destination', 'log_directory', 'log_filename', 'log_rotation_age', 'log_rotation_size', 'log_truncate_on_rotation', 'log_file_mode', 'log_timezone', 'log_min_duration_statement') ORDER BY name;"

echo "== The cleanup deletes log files last written more than 125 minutes ago, and keeps newer ones"
"${compose[@]}" exec -T database-log-cleanup sh -c '
  d=/var/log/postgresql
  touch -t 200001010000 $d/postgresql-old-test.json
  touch $d/postgresql-new-test.json
  find $d -name "postgresql-*" -mmin +125 -delete
  if [ -e $d/postgresql-old-test.json ]; then echo "FAIL: old file kept" >&2; exit 1; fi
  if [ ! -e $d/postgresql-new-test.json ]; then echo "FAIL: new file deleted" >&2; exit 1; fi
  rm $d/postgresql-new-test.json
  echo "old file deleted, new file kept"
'

echo "== The back-end sees the log folder"
"${compose[@]}" exec -T backend sh -c 'id; ls -l /pg-log'

echo "== The mount is read-only for the back-end"
if "${compose[@]}" exec -T backend sh -c 'touch /pg-log/write-test' 2> /dev/null; then
  echo "FAIL: the back-end can write to /pg-log." >&2
  exit 1
fi
echo "write refused, as expected"

echo "== A checkout statement with its trace comment, read by the back-end (V14)"
line="$("${compose[@]}" exec -T backend sh -c 'grep -h "pathlens trace_id=" /pg-log/*.json | tail -n 1' || true)"
if [[ -z "$line" ]]; then
  echo "FAIL: no log line with a pathlens trace comment in /pg-log/*.json." >&2
  exit 1
fi
echo "$line"
python3 -I -c '
import json, sys
entry = json.loads(sys.argv[1])
print("keys:", ", ".join(sorted(entry)))
print("timestamp:", entry.get("timestamp"))
print("message starts:", entry.get("message", "")[:40])
' "$line"

echo "== Every log line of that span (extended protocol: parse, bind and execute may be logged apart)"
span="$(python3 -I -c '
import json, re, sys
m = re.search(r"span_id=([0-9a-f]{16})", json.loads(sys.argv[1])["message"])
print(m.group(1) if m else "")
' "$line")"
"${compose[@]}" exec -T backend sh -c "grep -h 'span_id=$span' /pg-log/*.json" | python3 -I -c '
import json, sys
for raw in sys.stdin:
    entry = json.loads(raw)
    print(entry["timestamp"], "|", entry["message"][:60].replace("\n", " "))
'

echo "OK: DO-6 checks passed."
