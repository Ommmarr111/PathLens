"""The back-end's trace records on a real Tempo (T-17a, T-17b "Done when"). Run after
trace-flow-check.py, which sent 5 checkout requests = 7 DB calls. server_ms comes from B, the demo
database's JSON log (D-036), so it needs no Prometheus: records are measured, and outside_db_ms is
client_ms - server_ms.
Usage: python3 -I trace-records-check.py   (AUTH_VIEWER_USERNAME, AUTH_VIEWER_PASSWORD; BACKEND_URL, default http://localhost:8080)
"""
import json
import os
import sys
import time
import urllib.error
import urllib.request

BACKEND = os.environ.get("BACKEND_URL", "http://localhost:8080")
EXPECTED = 7


def login():
    """A viewer's token (D-079). Waits until the back-end is up and has created its users."""
    body = json.dumps({"username": os.environ["AUTH_VIEWER_USERNAME"], "password": os.environ["AUTH_VIEWER_PASSWORD"]}).encode()
    for _ in range(90):
        try:
            request = urllib.request.Request(f"{BACKEND}/api/auth/login", data=body, headers={"Content-Type": "application/json"})
            with urllib.request.urlopen(request, timeout=30) as resp:
                return json.load(resp)["access_token"]
        except OSError as err:  # refused, reset or an HTTP error
            last = err
        time.sleep(2)
    sys.exit(f"No login on {BACKEND}: {last}")


def get(path):
    try:
        with urllib.request.urlopen(urllib.request.Request(BACKEND + path, headers=AUTH), timeout=30) as resp:
            return resp.status, json.load(resp)
    except urllib.error.HTTPError as err:
        return err.code, json.load(err)


def show(name, status, body):
    print(f"===== {name}: {status} =====")
    print(json.dumps(body, indent=2))


AUTH = {"Authorization": f"Bearer {login()}"}
status, health = get("/api/health")
show("GET /api/health", status, health)
problems = []
if health.get("components", {}).get("server_time_source") != {"active": "pg_log", "status": "ok"}:
    problems.append(f"server_time_source is {health.get('components', {}).get('server_time_source')}, expected pg_log ok")
status, body = get("/api/trace-records?limit=100")
show("GET /api/trace-records?limit=100", status, body)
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
    if r["server_ms_source"] != "pg_log":
        problems.append(f"{r['span_id']}: server_ms_source {r['server_ms_source']}")
    if r["server_ms_status"] == "measured":
        if not (r["server_ms"] and 0 < r["server_ms"] <= r["client_ms"]):
            problems.append(f"{r['span_id']}: measured server_ms {r['server_ms']} with client_ms {r['client_ms']}")
        elif r["outside_db_ms"] is None or abs(r["outside_db_ms"] - (r["client_ms"] - r["server_ms"])) > 0.0015:
            problems.append(f"{r['span_id']}: outside_db_ms {r['outside_db_ms']} is not client_ms - server_ms")
    elif r["server_ms"] is not None or r["outside_db_ms"] is not None:
        problems.append(f"{r['span_id']}: {r['server_ms_status']} with server_ms {r['server_ms']}, outside_db_ms {r['outside_db_ms']}")
measured = sum(r["server_ms_status"] == "measured" for r in records)
print(f"{measured} of {len(records)} records measured")
# Spike criterion 1 is >= 95 % over 600 spans; on 7 calls right after start, allow one miss.
if measured < len(records) - 1:
    problems.append(f"only {measured} of {len(records)} records are measured")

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
