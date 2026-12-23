"""NW-9 (Execution Plan, Phase 1 item 9): one congestion run and one netem fault run on the running
lab, visible in Grafana, plus V17 (how long a stopped exporter's last value keeps being returned).

Needs the whole lab up (--profile lab) with the demo load (client-load) and Grafana open to anonymous
viewers (the workflow adds that for this run only). Timeline, every phase written to
<out>/runs.json as ground truth (what was done, where, from when to when):

  baseline    60 s  demo load only
  congestion  60 s  iperf3 R1 -> R2 on L2 (10 Mbit), TCP at full speed
  recovery    60 s
  fault       90 s  netem loss LOSS_PCT % on R1 eth1 (L3, towards R3), then L3's tbf is put back
  recovery    60 s

During each phase the back-end's /api/topology/health is read every 10 s. Checks:
  - congestion: L2 is critical with reason `utilisation` at least once
  - fault:      L3 is critical with reason `loss` at least once
  - at the end: neither L2 nor L3 is critical
Then Grafana's "PathLens: links" dashboard is captured for the whole run and for each phase with
headless Chrome (<out>/grafana-*.png). Then V17: node-exporter-r2 is stopped and the seconds until
Prometheus stops returning R2's counter, and until the back-end stops reporting L5 (measured at its
a-end, R2:eth1) as ok, are measured; the exporter is started again.

Usage: python3 -I lab-runs.py <out folder>   (AUTH_VIEWER_USERNAME, AUTH_VIEWER_PASSWORD; BACKEND_URL, GRAFANA_URL, PROMETHEUS_URL_HOST)
"""
import json
import os
import pathlib
import shutil
import subprocess
import sys
import time
import urllib.parse
import urllib.request
from datetime import datetime, timezone

BACKEND = os.environ.get("BACKEND_URL", "http://localhost:8080")
GRAFANA = os.environ.get("GRAFANA_URL", "http://localhost:3000")
PROMETHEUS = os.environ.get("PROMETHEUS_URL_HOST", "http://localhost:9090")
LOSS_PCT = int(os.environ.get("LOSS_PCT", "10"))
OUT = pathlib.Path(sys.argv[1])
OUT.mkdir(parents=True, exist_ok=True)

problems = []
phases = []


def now():
    return datetime.now(timezone.utc)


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


def get_json(url, timeout=30):
    headers = AUTH if url.startswith(BACKEND) else {}
    with urllib.request.urlopen(urllib.request.Request(url, headers=headers), timeout=timeout) as resp:
        return json.loads(resp.read().decode())


AUTH = {"Authorization": f"Bearer {login()}"}


def docker(*args, check=True):
    return subprocess.run(["docker", *args], check=check, capture_output=True, text=True)


def link_health():
    health = get_json(f"{BACKEND}/api/topology/health")
    return {link["link_id"]: (link["status"], link["reasons"]) for link in health["links"]}


def watch(name, seconds, what):
    """Reads topology health every 10 s for `seconds`; returns the readings of the given links."""
    readings = []
    end = time.time() + seconds
    while time.time() < end:
        time.sleep(min(10, max(0, end - time.time())))
        try:
            links = link_health()
        except OSError as err:
            print(f"  {name}: health read failed: {err}")
            continue
        reading = {link: links.get(link) for link in what}
        readings.append({"at": now().isoformat(), **{k: list(v) if v else None for k, v in reading.items()}})
        print(f"  {name} {now():%H:%M:%S}: " + ", ".join(f"{k} {v[0]} {v[1]}" for k, v in reading.items() if v))
    return readings


def phase(name, seconds, what, action=None, undo=None, where=None):
    print(f"== {name} ({seconds} s)" + (f": {where}" if where else ""))
    start = now()
    try:
        if action:
            action()
        readings = watch(name, seconds, what)
    finally:
        if undo:
            undo()
    phases.append({"phase": name, "where": where, "start": start.isoformat(), "end": now().isoformat(),
                   "health": readings})
    return readings


def wait_ready():
    for _ in range(90):
        try:
            if get_json(f"{BACKEND}/api/health")["status"] == "ok":
                return
        except OSError:
            pass
        time.sleep(2)
    sys.exit("The back-end did not report status ok.")


def seen(readings, link, status, reason):
    return any(r.get(link) and r[link][0] == status and reason in r[link][1] for r in readings)


# ---------- NW-9 ----------
wait_ready()
WATCH = ["L2", "L3"]
phase("baseline", 60, WATCH)

docker("exec", "-d", "pathlens-r2", "iperf3", "-s", "-1")
time.sleep(1)
congestion = phase(
    "congestion", 60, WATCH, where="L2, iperf3 R1 -> R2 (10.0.2.2)",
    action=lambda: docker("exec", "-d", "pathlens-r1", "iperf3", "-c", "10.0.2.2", "-t", "60"))
if not seen(congestion, "L2", "critical", "utilisation"):
    problems.append("congestion: L2 never critical with reason utilisation")

phase("recovery", 60, WATCH)

fault = phase(
    "fault", 90, WATCH, where=f"L3, netem loss {LOSS_PCT}% on R1 eth1",
    action=lambda: docker("exec", "pathlens-r1", "tc", "qdisc", "replace", "dev", "eth1", "root",
                          "netem", "loss", f"{LOSS_PCT}%"),
    undo=lambda: docker("exec", "pathlens-r1", "sh", "/lab/apply-tbf.sh"))
if not seen(fault, "L3", "critical", "loss"):
    problems.append(f"fault: L3 never critical with reason loss ({LOSS_PCT}% netem loss)")

after = phase("recovery", 60, WATCH)
last = after[-1] if after else {}
for link in WATCH:
    if last.get(link) and last[link][0] == "critical":
        problems.append(f"recovery: {link} still critical at the end: {last[link]}")

# ---------- Grafana screenshots ----------
chrome = next((c for c in ("google-chrome", "chromium-browser", "chromium") if shutil.which(c)), None)


def screenshot(name, start, end):
    t0 = int(datetime.fromisoformat(start).timestamp() * 1000) - 30_000
    t1 = int(datetime.fromisoformat(end).timestamp() * 1000) + 30_000
    url = f"{GRAFANA}/d/pathlens-links/?orgId=1&from={t0}&to={t1}&kiosk"
    path = OUT / f"grafana-{name}.png"
    if not chrome:
        problems.append("no Chrome on this runner: no Grafana screenshots")
        return
    subprocess.run([chrome, "--headless=new", "--no-sandbox", "--disable-gpu", "--hide-scrollbars",
                    "--window-size=1600,1400", "--virtual-time-budget=20000", f"--screenshot={path}", url],
                   capture_output=True, text=True, timeout=120)
    size = path.stat().st_size if path.exists() else 0
    print(f"screenshot {path.name}: {size} bytes ({url})")
    if size < 20_000:
        problems.append(f"screenshot {path.name} is missing or nearly empty ({size} bytes)")


screenshot("whole-run", phases[0]["start"], phases[-1]["end"])
for p in phases:
    if p["phase"] in ("congestion", "fault"):
        screenshot(p["phase"], p["start"], p["end"])

# ---------- V17 ----------
print("== V17: stop node-exporter-r2")
query = urllib.parse.urlencode({"query": 'node_network_transmit_bytes_total{node="R2",device="eth1"}'})
stopped = time.time()
docker("stop", "pathlens-node-exporter-r2")
prometheus_gone = backend_not_ok = None
try:
    while time.time() - stopped < 120 and (prometheus_gone is None or backend_not_ok is None):
        if prometheus_gone is None and not get_json(f"{PROMETHEUS}/api/v1/query?{query}")["data"]["result"]:
            prometheus_gone = round(time.time() - stopped, 1)
        if backend_not_ok is None:
            metrics = get_json(f"{BACKEND}/api/links/metrics")
            l5 = next(link for link in metrics["links"] if link["link_id"] == "L5")
            statuses = {d["status"] for d in l5["directions"]}
            if statuses != {"ok"}:
                backend_not_ok = (round(time.time() - stopped, 1), sorted(statuses))
        time.sleep(0.5)
finally:
    docker("start", "pathlens-node-exporter-r2")
v17 = {"prometheus_series_gone_after_s": prometheus_gone, "backend_l5_not_ok_after": backend_not_ok}
print(f"V17: {v17}")
if prometheus_gone is None:
    problems.append("V17: Prometheus still returned R2's counter 120 s after its exporter stopped")
if backend_not_ok is None:
    problems.append("V17: the back-end still reported L5 ok 120 s after R2's exporter stopped")

(OUT / "runs.json").write_text(json.dumps({"loss_pct": LOSS_PCT, "phases": phases, "v17": v17}, indent=2))
for p in problems:
    print(f"::error::{p}")
if problems:
    sys.exit(1)
print("NW-9 congestion and fault runs, Grafana screenshots and V17 done.")
