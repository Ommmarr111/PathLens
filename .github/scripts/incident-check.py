"""BE-12 "Done when": each fault of a fault log opened exactly one incident, which closed after the undo.

Compares the runs of a fault log (scripts/faults/fault_runner.py) with GET /api/incidents:
  one incident per run, opened while the fault was on and resolved after its end; none without a run;
  link_delay reads as slow and link_down as unavailable; the evidence bundle and a valid rules analysis exist
Prints the seconds to open and to resolve, and the rule engine's top suspect next to the injected target (printed only:
how often it is right is the evaluation's question). Exit code 0 only if everything passes.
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
KINDS = {"link_delay": "slow", "link_down": "unavailable"}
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
check(len(incidents) == len(runs), f"{len(incidents)} incidents for {len(runs)} faults")
for run in runs:
    name, start, end = run["scenario_id"], unix(run["start"]), unix(run["end"])
    mine = [i for i in incidents if start - 5 <= unix(i["opened_at"]) <= end + 15]
    check(len(mine) == 1, f"{name}: {len(mine)} incident opened during the fault")
    if len(mine) != 1:
        continue
    incident = mine[0]
    check(incident["status"] == "resolved", f"{name}: the incident is {incident['status']}")
    if incident["status"] == "resolved":
        print(f"      opened {unix(incident['opened_at']) - start:.0f} s after the fault started, "
              f"resolved_at {unix(incident['resolved_at']) - end:.0f} s after it ended")
        check(unix(incident["resolved_at"]) >= end - 5, f"{name}: it did not close while the fault was on")
    expected = KINDS.get(run["fault_type"])
    if expected:
        check(incident["symptom"]["kind"] == expected, f"{name}: the symptom is {incident['symptom']['kind']}, expected {expected}")
    detail = call(f"/api/incidents/{urllib.parse.quote(incident['incident_id'])}", token=token)
    rules = detail["latest_analyses"]["rules"]
    check(detail["evidence_ready"] and rules is not None and rules["valid"], f"{name}: evidence bundle and rules analysis stored")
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
    print(f"      injected on {run['target']} ({run['target_link'] or 'no link'}); top suspect "
          + (f"{top['kind']} {top['id']}, confidence {top['confidence']}" if top else "none"))

print(f"\n{len(failed)} failed" if failed else "\nAll checks passed.")
sys.exit(1 if failed else 0)
