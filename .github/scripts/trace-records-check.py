"""The back-end's trace records on a real Tempo (T-17a "Done when"). Run after trace-flow-check.py,
which sent 5 checkout requests = 7 DB calls. Without Prometheus, C gives source_unavailable.
Usage: python3 -I trace-records-check.py   (BACKEND_URL, default http://localhost:8080)
"""
import json
import os
import sys
import time
import urllib.error
import urllib.request

BACKEND = os.environ.get("BACKEND_URL", "http://localhost:8080")
EXPECTED = 7


def parse(text):
    try:
        return json.loads(text)
    except json.JSONDecodeError:
        return text  # /healthz answers plain text


def get(path):
    try:
        with urllib.request.urlopen(BACKEND + path, timeout=30) as resp:
            return resp.status, parse(resp.read().decode())
    except urllib.error.HTTPError as err:
        return err.code, parse(err.read().decode())


def show(name, status, body):
    print(f"===== {name}: {status} =====")
    print(json.dumps(body, indent=2))


for _ in range(90):
    try:
        if get("/healthz")[0] == 200:
            break
    except (urllib.error.URLError, ConnectionError):
        pass
    time.sleep(2)
else:
    sys.exit("The back-end did not start.")

show("GET /api/health", *get("/api/health"))
status, body = get("/api/trace-records?limit=100")
show("GET /api/trace-records?limit=100", status, body)
problems = []
if status != 200:
    sys.exit(f"/api/trace-records returned {status}")
records = body["records"]
if len(records) != EXPECTED:
    problems.append(f"{len(records)} records, expected {EXPECTED}")
if body["skipped"] != {"invalid_span": 0, "unresolved_peer": 0}:
    problems.append(f"skipped is {body['skipped']}")
for r in records:
    if (r["from"], r["to"]) != ("checkout", "database"):
        problems.append(f"{r['span_id']}: {r['from']} -> {r['to']}")
    if not r["client_ms"] > 0:
        problems.append(f"{r['span_id']}: client_ms {r['client_ms']}")
    if (r["server_ms_source"], r["server_ms_status"], r["server_ms"], r["outside_db_ms"]) != ("estimated", "source_unavailable", None, None):
        problems.append(f"{r['span_id']}: server_ms fields {r['server_ms_source']}, {r['server_ms_status']}, {r['server_ms']}")

if records:
    trace_id = records[0]["trace_id"]
    status, body = get(f"/api/trace-records/{trace_id}")
    show(f"GET /api/trace-records/{trace_id}", status, body)
    if status != 200 or not body["records"] or any(r["trace_id"] != trace_id for r in body["records"]):
        problems.append("trace-by-ID did not return its records")

status, body = get("/api/trace-records/00000000000000000000000000000001")
show("GET unknown trace", status, body)
if (status, body and body.get("code")) != (404, "unknown_trace"):
    problems.append(f"unknown trace gave {status}")

status, body = get("/api/trace-records/not-a-trace")
show("GET malformed trace ID", status, body)
if (status, body and body.get("code")) != (400, "validation_failed"):
    problems.append(f"malformed trace ID gave {status}")

for p in problems:
    print(f"::error::{p}")
if problems:
    sys.exit(1)
print("Trace records OK on real Tempo.")
