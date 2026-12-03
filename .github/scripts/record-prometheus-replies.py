"""Record real Prometheus replies as test fixtures (Guidelines §9.2, D-022).
Usage: python3 -I record-prometheus-replies.py <output folder>   (PROMETHEUS_URL, default http://localhost:9090)
Every reply is saved and printed between markers so it can be read from the job log.
"""
import json
import os
import pathlib
import sys
import urllib.error
import urllib.parse
import urllib.request

BASE = os.environ.get("PROMETHEUS_URL", "http://localhost:9090")
OUT = pathlib.Path(sys.argv[1])
OUT.mkdir(parents=True, exist_ok=True)

CALLS = {
    "ready.txt": "/-/ready",
    "query-up.json": "/api/v1/query?" + urllib.parse.urlencode({"query": "up"}),
    "query-timestamp-up.json": "/api/v1/query?" + urllib.parse.urlencode({"query": "timestamp(up)"}),
    "query-nan.json": "/api/v1/query?" + urllib.parse.urlencode({"query": "vector(0) / 0"}),
    "query-inf.json": "/api/v1/query?" + urllib.parse.urlencode({"query": "vector(1) / 0"}),
    "query-empty.json": "/api/v1/query?" + urllib.parse.urlencode({"query": 'up{job="no-such-job"}'}),
    "query-bad-syntax.json": "/api/v1/query?" + urllib.parse.urlencode({"query": "up{"}),
    "buildinfo.json": "/api/v1/status/buildinfo",
}

for name, path in CALLS.items():
    try:
        with urllib.request.urlopen(BASE + path, timeout=10) as resp:
            status, body = resp.status, resp.read().decode()
    except urllib.error.HTTPError as err:
        status, body = err.code, err.read().decode()
    (OUT / name).write_text(body)
    print(f"===== BEGIN {name} status={status} =====")
    print(body)
    print(f"===== END {name} =====")
