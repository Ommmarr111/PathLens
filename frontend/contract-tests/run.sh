#!/usr/bin/env bash
# FE-8: API contract tests. Schemathesis reads contracts/openapi.yaml, sends generated requests to
# every operation and checks each response against the contract (status code, content type,
# headers, body schema). See frontend/README.md, "Contract tests".
#
#   contract-tests/run.sh mock    [base-url]   part 1: the Prism mock (npm run mock), default http://127.0.0.1:4600
#   contract-tests/run.sh backend [base-url]   part 2: the real back-end on the lab, default http://localhost:8080
#
# Needs `pip install -r contract-tests/requirements.txt`. Extra arguments after the URL go to `st run`.
set -euo pipefail

here="$(cd "$(dirname "$0")" && pwd)"
spec="$here/../../contracts/openapi.yaml"
target="${1:-}"

case "$target" in
  mock)
    url="${2:-http://127.0.0.1:4600}"
    # Prism answers with the contract's own examples, or data generated from its schemas, so this
    # part catches a contract whose examples or responses do not match its schemas.
    # Valid requests only: how Prism treats bad input is Prism's, not ours (it even crashes on a
    # malformed Accept header). The Phase 2 placeholders are left out.
    args=(
      --mode positive
      --checks response_schema_conformance,status_code_conformance,content_type_conformance,response_headers_conformance
      --exclude-tag phase2
    )
    ;;
  backend)
    url="${2:-http://localhost:8080}"
    # Every check, valid and invalid input. Run it on the lab: without the lab, Prometheus is
    # missing and its 504s count as failures.
    # Left out until the back-end implements them (reported, README "Contract tests"): the Phase 2
    # placeholders (the contract says 501; they answer 404) and the optional range endpoint (FE-5).
    # baseline.json lists the other mismatches already reported: they do not fail the run, anything
    # new does. When one is fixed, remove its entry (or run once with --baseline-prune).
    args=(
      --checks all
      --exclude-tag phase2
      --exclude-operation-id getLinkMetricsRange
      --baseline "$here/baseline.json"
      --request-timeout 15
    )
    ;;
  *)
    echo "usage: $0 mock|backend [base-url] [st run options...]" >&2
    exit 2
    ;;
esac
shift
[ $# -gt 0 ] && shift

exec st run "$spec" --url "$url" --max-examples 30 --no-color "${args[@]}" "$@"
