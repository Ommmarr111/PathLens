#!/usr/bin/env bash
# NW-8b (D-043): how fast the running lab and platform fill the disk, with the 5 req/s demo load.
# Measures every place that grows, twice, WINDOW_S apart, and extrapolates to a day:
#   prometheus   /prometheus in the Prometheus container (no volume: the container's own layer)
#   tempo        the tempo-data volume (traces)
#   demo-db-log  the demo-db-log volume (PostgreSQL JSON log for B, at most 24 hourly files)
#   demo-db      the lab database's data folder (orders grow with every checkout)
#   platform-db  the platform-db-data volume
#   docker-logs  every container's json log under /var/lib/docker/containers
# Linux host with sudo (GitHub runner). Usage: bash disk-growth.sh  (WINDOW_S, default 1200)
set -euo pipefail
WINDOW_S="${WINDOW_S:-1200}"

volume_kb() {   # $1 = volume name suffix, e.g. tempo-data
  local name mount
  name="$(docker volume ls -q --filter label=com.docker.compose.project=pathlens | grep -- "_$1\$" | head -1)"
  mount="$(docker volume inspect -f '{{.Mountpoint}}' "$name")"
  sudo du -sk "$mount" | cut -f1
}

measure() {
  echo "prometheus $(docker exec pathlens-prometheus du -sk /prometheus | cut -f1)"
  echo "tempo $(volume_kb tempo-data)"
  echo "demo-db-log $(volume_kb demo-db-log)"
  echo "demo-db $(docker exec database du -sk /var/lib/postgresql/data | cut -f1)"
  echo "platform-db $(volume_kb platform-db-data)"
  echo "docker-logs $(sudo sh -c 'du -ck /var/lib/docker/containers/*/*-json.log' | tail -1 | cut -f1)"
}

promql() {
  curl -s http://localhost:9090/api/v1/query --data-urlencode "query=$1" | jq -r '.data.result[0].value[1] // "none"'
}

measure > /tmp/t0
echo "t0:"; cat /tmp/t0
sleep "$WINDOW_S"
measure > /tmp/t1
echo "t1 (after $WINDOW_S s):"; cat /tmp/t1

echo
echo "Prometheus samples appended per second: $(promql 'rate(prometheus_tsdb_head_samples_appended_total[5m])')"
echo "Prometheus head series: $(promql 'prometheus_tsdb_head_series')"
echo "Orders in the demo database: $(docker exec database psql -U checkout -d checkout -Atc 'SELECT count(*) FROM orders;')"
echo
{
  echo "| Place | Growth in ${WINDOW_S} s (MB) | Per day (MB, extrapolated) |"
  echo "|---|---|---|"
  join /tmp/t0 /tmp/t1 | awk -v w="$WINDOW_S" '{ d = ($3 - $2) / 1024; printf "| %s | %.1f | %.0f |\n", $1, d, d * 86400 / w; total += d } END { printf "| **total** | %.1f | **%.0f** |\n", total, total * 86400 / w }'
} | tee /tmp/disk-growth.md
[ -n "${GITHUB_STEP_SUMMARY:-}" ] && cat /tmp/disk-growth.md >> "$GITHUB_STEP_SUMMARY"
