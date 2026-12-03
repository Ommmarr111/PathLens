#!/usr/bin/env bash
# Start an image and wait until its Docker HEALTHCHECK reports "healthy" (Guidelines §13).
# Usage: smoke-test-image.sh <image> [extra docker run arguments, e.g. -e KEY=value ...]
# Fails, and prints the container logs, if the container stops or is not healthy in time.
set -euo pipefail

image="$1"
shift
name="smoke-$(echo "$image" | tr -c 'a-zA-Z0-9' '-')"
timeout_s=120

docker run -d --name "$name" "$@" "$image" > /dev/null
trap 'docker rm -f "$name" > /dev/null 2>&1 || true' EXIT

for ((i = 0; i < timeout_s; i += 2)); do
  state=$(docker inspect --format '{{.State.Status}} {{if .State.Health}}{{.State.Health.Status}}{{else}}no-healthcheck{{end}}' "$name")
  case "$state" in
    "running healthy")
      echo "$image is healthy after about ${i}s."
      exit 0
      ;;
    running\ starting)
      sleep 2
      ;;
    *)
      echo "::error::$image is '$state'."
      docker logs "$name" || true
      exit 1
      ;;
  esac
done

echo "::error::$image was not healthy after ${timeout_s}s."
docker logs "$name" || true
exit 1
