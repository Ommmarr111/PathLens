"""Save the incidents of a batch, each with its evidence bundle and rules analysis, from the running back-end (AI-6).

Usage, from the repository root, after the last run of the batch has resolved:
    python3 scripts/evaluation/collect.py <fault_log.json> <folder>

Writes into the folder: fault_log.json (a copy), incidents.json (every incident from the first run to the last, also
those without a fault behind them), and per incident <incident_id>.bundle.json and <incident_id>.rules.json.
Needs AUTH_VIEWER_USERNAME and AUTH_VIEWER_PASSWORD; BACKEND_URL, default http://localhost:8080.
"""
import json
import os
import pathlib
import sys
import urllib.parse
import urllib.request
from datetime import timedelta

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[1]))
import ai_contracts  # noqa: E402

LIMIT = 100


def backend(base):
    """call(path) -> the JSON reply, logged in as the viewer."""
    def request(path, body=None, token=None):
        headers = {"Content-Type": "application/json"} | ({"Authorization": f"Bearer {token}"} if token else {})
        data = json.dumps(body).encode() if body else None
        with urllib.request.urlopen(urllib.request.Request(base + path, data, headers), timeout=30) as reply:
            return json.load(reply)

    token = request("/api/auth/login", {"username": os.environ["AUTH_VIEWER_USERNAME"],
                                        "password": os.environ["AUTH_VIEWER_PASSWORD"]})["access_token"]
    return lambda path: request(path, token=token)


def save(path, document):
    path.write_text(json.dumps(document, indent=1, ensure_ascii=False), encoding="utf-8")


def collect(log, call, folder, grace_s):
    """Returns (incidents, incidents without a bundle)."""
    start = min(ai_contracts.parse_time(r["start"]) for r in log["runs"])
    end = max(ai_contracts.parse_time(r["end"]) for r in log["runs"]) + timedelta(seconds=grace_s)
    query = {name: t.strftime("%Y-%m-%dT%H:%M:%SZ") for name, t in (("start", start), ("end", end + timedelta(seconds=1)))}
    listing = call("/api/incidents?" + urllib.parse.urlencode({**query, "limit": LIMIT}))
    if listing["truncated"]:
        raise SystemExit(f"More than {LIMIT} incidents between {query['start']} and {query['end']}: split the batch")
    without = 0
    for incident in listing["incidents"]:
        path = "/api/incidents/" + urllib.parse.quote(incident["incident_id"], safe="")
        detail = call(path)
        if not detail["evidence_ready"]:
            without += 1
            continue
        save(folder / f"{incident['incident_id']}.bundle.json", call(path + "/evidence"))
        if detail["latest_analyses"]["rules"]:
            save(folder / f"{incident['incident_id']}.rules.json", detail["latest_analyses"]["rules"])
    save(folder / "incidents.json", listing["incidents"])
    save(folder / "fault_log.json", log)
    return len(listing["incidents"]), without


def main(argv):
    if len(argv) != 3:
        print(__doc__.strip(), file=sys.stderr)
        return 2
    log = json.loads(pathlib.Path(argv[1]).read_text(encoding="utf-8"))
    folder = pathlib.Path(argv[2])
    folder.mkdir(parents=True, exist_ok=True)
    grace_s = json.loads(ai_contracts.CATALOGUE_FILE.read_text(encoding="utf-8"))["evaluation"]["match_grace_s"]
    count, without = collect(log, backend(os.environ.get("BACKEND_URL", "http://localhost:8080")), folder, grace_s)
    print(f"{count} incidents saved in {folder}, {without} of them without a bundle")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
