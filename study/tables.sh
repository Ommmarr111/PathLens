#!/usr/bin/env bash
# Builds levels.json.gz, results.json and results.md of a results folder from its batches:  bash study/tables.sh study/results/<name>
set -euo pipefail
RESULTS=$(realpath "$1")
HERE=$(dirname "$(realpath "$0")")
WORK=$(mktemp -d)
trap 'rm -rf "$WORK"' EXIT
for file in "$RESULTS"/*-round-*.tar.xz; do
  folder="$WORK/$(basename "$file" .tar.xz)"
  mkdir "$folder"
  tar -xJf "$file" -C "$folder"
done
python3 "$HERE/levels.py" "$WORK/levels.json" "$WORK"/*-round-*
python3 "$HERE/score.py" "$RESULTS" "$WORK/levels.json" "$WORK"/*-round-* > /dev/null
gzip -nc "$WORK/levels.json" > "$RESULTS/levels.json.gz"
echo "Written: $RESULTS/results.md"
