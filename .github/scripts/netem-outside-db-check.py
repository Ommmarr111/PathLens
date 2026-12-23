"""T-17b "Done when" (Technical Baseline §10): netem on L3 raises outside_db_ms, server_ms stays flat.

Run on the full lab while client sends about 5 POST /checkout per second. Reads 20 s of trace records,
then delays every packet that R1 sends on L3 (eth1, towards R3 and the database) by DELAY_MS with
netem, reads 20 s again, and puts L3's tbf shaping back (apply-tbf.sh). Each DB call is one round trip
through R1 eth1, so the median outside_db_ms must rise by most of DELAY_MS while the median server_ms
(time inside PostgreSQL, from its log, B) stays within SERVER_TOLERANCE_MS.
Usage: python3 -I netem-outside-db-check.py   (AUTH_VIEWER_USERNAME, AUTH_VIEWER_PASSWORD; BACKEND_URL, default http://localhost:8080)
"""
import json
import os
import statistics
import subprocess
import sys
import time
import urllib.parse
import urllib.request
from datetime import datetime, timedelta, timezone

BACKEND = os.environ.get("BACKEND_URL", "http://localhost:8080")
DELAY_MS = 5
MIN_RISE_MS = 0.8 * DELAY_MS
SERVER_TOLERANCE_MS = 0.5
WINDOW_S = 20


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


def iso(t):
    return t.strftime("%Y-%m-%dT%H:%M:%S.%f")[:-3] + "Z"


def records(start, end):
    query = urllib.parse.urlencode({"start": iso(start), "end": iso(end), "limit": 100})
    with urllib.request.urlopen(
            urllib.request.Request(f"{BACKEND}/api/trace-records?{query}", headers=AUTH), timeout=60) as resp:
        body = json.loads(resp.read().decode())
    return [r for r in body["records"] if r["server_ms_status"] == "measured"], len(body["records"])


def medians(name, start, end):
    measured, total = records(start, end)
    print(f"{name}: {len(measured)} of {total} records measured")
    if len(measured) < 30:
        sys.exit(f"{name}: only {len(measured)} measured records, need 30 (is the load from client running?)")
    result = (statistics.median(r["client_ms"] for r in measured),
              statistics.median(r["server_ms"] for r in measured),
              statistics.median(r["outside_db_ms"] for r in measured))
    print(f"{name}: median client_ms {result[0]:.3f}, server_ms {result[1]:.3f}, outside_db_ms {result[2]:.3f}")
    return result


AUTH = {"Authorization": f"Bearer {login()}"}


def r1(*command):
    subprocess.run(["docker", "exec", "pathlens-r1", *command], check=True)


now = datetime.now(timezone.utc)
before = medians("before", now - timedelta(seconds=WINDOW_S + 5), now - timedelta(seconds=5))

print(f"netem: R1 eth1 (L3) delay {DELAY_MS}ms")
r1("tc", "qdisc", "replace", "dev", "eth1", "root", "netem", "delay", f"{DELAY_MS}ms")
try:
    applied = datetime.now(timezone.utc)
    time.sleep(WINDOW_S + 10)
    after = medians("with netem", applied + timedelta(seconds=3), applied + timedelta(seconds=WINDOW_S + 3))
finally:
    r1("sh", "/lab/apply-tbf.sh")
    subprocess.run(["docker", "exec", "pathlens-r1", "tc", "qdisc", "show", "dev", "eth1"], check=False)

rise = after[2] - before[2]
server_change = after[1] - before[1]
print(f"outside_db_ms rose by {rise:.3f} ms (need >= {MIN_RISE_MS}); server_ms changed by {server_change:.3f} ms "
      f"(allowed +-{SERVER_TOLERANCE_MS})")
problems = []
if rise < MIN_RISE_MS:
    problems.append(f"outside_db_ms rose by only {rise:.3f} ms with {DELAY_MS} ms netem on L3")
if abs(server_change) > SERVER_TOLERANCE_MS:
    problems.append(f"server_ms moved by {server_change:.3f} ms; it should stay flat")
for p in problems:
    print(f"::error::{p}")
if problems:
    sys.exit(1)
print("netem on L3 shows up in outside_db_ms, not in server_ms (T-17b).")
