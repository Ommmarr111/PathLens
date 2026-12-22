"""BE-12 "Done when": each fault of a fault log opened exactly one incident, which closed after the undo.

Compares the runs of a fault log (scripts/faults/fault_runner.py) with GET /api/incidents:
  one incident per run, opened while the fault was on and resolved after its end; none without a run;
  the symptom fits the fault (KINDS); the evidence bundle and exactly one rules analysis exist, and it is valid
  the rule engine's first suspect is the injected target (BE-18)
Prints the seconds to open and to resolve, every suspect with its evidence, and the values that the layer rules read.
UNDETECTED lists a scenario that is known to open no incident: it is reported, not failed. Exit code 0 only if everything passes.
Usage: python3 -I incident-check.py fault_log.json [folder]   (folder: keep each bundle and rules result there; needs AUTH_VIEWER_PASSWORD, AUTH_VIEWER_USERNAME; BACKEND_URL,
default http://localhost:8080). Run it at least 90 s after the last fault: an incident closes after 60 s without a symptom.
"""
import json
import os
import sys
import urllib.parse
import urllib.request
from datetime import datetime

BACKEND = os.environ.get("BACKEND_URL", "http://localhost:8080")
# 200 ms on L2 makes a request take about 0.8 s, next to the probe's 900 ms limit, so some probes fail: slow or errors.
KINDS = {"link_delay": ("slow", "errors"), "link_down": ("unavailable",)}
# 5 % loss hits a request only now and then: the service can be healthy for 60 s while the fault is on.
INTERMITTENT = ("link_loss",)
# Bursts of 2 s on L3 barely slow /products (highest 15 s mean about 8 ms, SlowMs is 15): Phase 2 Baseline V29.
UNDETECTED = ("f8-microburst-l3",)
failed = []


def call(path, body=None, token=None):
    headers = {"Content-Type": "application/json"} | ({"Authorization": f"Bearer {token}"} if token else {})
    request = urllib.request.Request(BACKEND + path, data=json.dumps(body).encode() if body else None, headers=headers)
    with urllib.request.urlopen(request, timeout=30) as resp:
        return json.load(resp)


def check(ok, message):
    print(("PASS  " if ok else "FAIL  ") + message)
    if not ok:
        failed.append(message)


def show(result, bundle):
    """The suspects with their evidence, and the values behind the layer rules: what calibration needs."""
    for s in result["suspects"]:
        print(f"      {s['rank']}. {s['kind']} {s['id']} ({s['confidence']})")
        for e in s["evidence"]:
            print(f"           {e['observation']}")
    for name in ("client_ms", "server_ms", "outside_db_ms"):
        before, now = bundle["db_calls"][name]["baseline"], bundle["db_calls"][name]["current"]
        print(f"      {name}: p95 {before['p95']} -> {now['p95']} ms, p50 {before['p50']} -> {now['p50']} ms, calls {before['count']} -> {now['count']}")
    for name in ("success_pct", "lookup_ms"):
        dns = bundle["service_probes"]["dns"][name]
        print(f"      dns {name}: {dns['baseline']} -> {dns['current']} (max {dns['max']})")
    for node in bundle["nodes"]:
        if node["cpu_pct"]["status"] == "ok":
            print(f"      cpu {node['node_id']}: {node['cpu_pct']['baseline']} -> {node['cpu_pct']['current']} %")


def unix(text):
    return datetime.fromisoformat(text.replace("Z", "+00:00")).timestamp()


runs = [r for r in json.load(open(sys.argv[1]))["runs"] if r["status"] == "completed"]
token = call("/api/auth/login", {"username": os.environ["AUTH_VIEWER_USERNAME"], "password": os.environ["AUTH_VIEWER_PASSWORD"]})["access_token"]
everything = call("/api/incidents?limit=100", token=token)["incidents"]
print(f"{len(everything)} incidents in the last 24 h (those before the first run come from the start-up of the lab):")
for i in reversed(everything):
    print(f"  {i['incident_id']} {i['symptom']['kind']:11} {i['status']:8} {i['duration_s']} s: {i['symptom']['description']}")

first = min(unix(r["start"]) for r in runs)
incidents = [i for i in everything if unix(i["opened_at"]) >= first - 15]
expected_runs = [r for r in runs if r["scenario_id"] not in UNDETECTED]
check(len(expected_runs) <= len(incidents) <= len(runs), f"{len(incidents)} incidents for {len(runs)} faults")
scored = correct = 0
for run in runs:
    name, start, end = run["scenario_id"], unix(run["start"]), unix(run["end"])
    mine = [i for i in incidents if start - 5 <= unix(i["opened_at"]) <= end + 15]
    if not mine and name in UNDETECTED:
        print(f"KNOWN {name}: no incident, as documented")
        continue
    check(len(mine) == 1, f"{name}: {len(mine)} incident opened during the fault")
    if len(mine) != 1:
        continue
    incident = mine[0]
    check(incident["status"] == "resolved", f"{name}: the incident is {incident['status']}")
    if incident["status"] == "resolved":
        print(f"      opened {unix(incident['opened_at']) - start:.0f} s after the fault started, "
              f"resolved_at {unix(incident['resolved_at']) - end:.0f} s after it ended")
        if run["fault_type"] not in INTERMITTENT:
            check(unix(incident["resolved_at"]) >= end - 5, f"{name}: it did not close while the fault was on")
    expected = KINDS.get(run["fault_type"])
    if expected:
        check(incident["symptom"]["kind"] in expected, f"{name}: the symptom is {incident['symptom']['kind']}, expected {' or '.join(expected)}")
    detail = call(f"/api/incidents/{urllib.parse.quote(incident['incident_id'])}", token=token)
    rules = detail["latest_analyses"]["rules"]
    check(detail["evidence_ready"] and rules is not None and rules["valid"], f"{name}: evidence bundle and rules analysis stored")
    analyses = call(f"/api/incidents/{urllib.parse.quote(incident['incident_id'])}/analyses", token=token)["analyses"]
    count = sum(a["analyzer_kind"] == "rules" for a in analyses)
    check(count == 1, f"{name}: {count} rules analysis")
    if detail["evidence_ready"]:
        bundle = call(f"/api/incidents/{urllib.parse.quote(incident['incident_id'])}/evidence", token=token)
        if len(sys.argv) > 2:
            for kind, body in (("bundle", bundle), ("result", rules["result"] if rules else None)):
                with open(os.path.join(sys.argv[2], f"{run['run_id']}.{name}.{kind}.json"), "w") as f:
                    json.dump(body, f, indent=1)
        uptime = bundle["service_probes"]["http_uptime"]
        check(uptime["duration_ms"]["status"] == "ok" and bundle["service_probes"]["dns"]["lookup_ms"]["status"] == "ok",
              f"{name}: the bundle has the HTTP and DNS probes (uptime probe {uptime['duration_ms']['baseline']} -> {uptime['duration_ms']['current']} ms)")
        print(f"      missing signals: {', '.join(bundle['data_quality']['missing']) or 'none'}")
    top = incident["top_suspect"]
    target = run["target_link"] or run["target"]
    right = top is not None and top["id"] == target
    scored, correct = scored + 1, correct + right
    check(right, f"{name}: the first suspect is {top['id'] if top else 'none'}, injected on {target}")
    if detail["evidence_ready"] and rules is not None and rules["result"] is not None:
        show(rules["result"], bundle)

print(f"\nFirst suspect right: {correct} of {scored} detected faults.")
print(f"\n{len(failed)} failed" if failed else "\nAll checks passed.")
sys.exit(1 if failed else 0)
