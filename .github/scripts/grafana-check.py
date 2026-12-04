"""DO-8a check: Grafana starts with the Prometheus data source and the links dashboard provisioned,
and every dashboard query returns exactly one series from a real Prometheus (fed by
fake-lab-exporter.py with the Metrics.md names and labels).

Env: GRAFANA_URL (default http://localhost:3000), GRAFANA_ADMIN_PASSWORD, PROMETHEUS_URL_HOST
(default http://localhost:9090).
"""
import base64
import json
import math
import os
import pathlib
import sys
import time
import urllib.error
import urllib.parse
import urllib.request

GRAFANA = os.environ.get("GRAFANA_URL", "http://localhost:3000")
PROMETHEUS = os.environ.get("PROMETHEUS_URL_HOST", "http://localhost:9090")
AUTH = "Basic " + base64.b64encode(f"admin:{os.environ['GRAFANA_ADMIN_PASSWORD']}".encode()).decode()
DASHBOARD = json.loads(pathlib.Path("ops/grafana/dashboards/pathlens-links.json").read_text())


def get(url, auth=False, body=None):
    req = urllib.request.Request(url, data=json.dumps(body).encode() if body else None,
                                 method="POST" if body else "GET")
    req.add_header("Accept", "application/json")
    if body:
        req.add_header("Content-Type", "application/json")
    if auth:
        req.add_header("Authorization", AUTH)
    try:
        with urllib.request.urlopen(req, timeout=15) as resp:
            return resp.status, json.loads(resp.read().decode() or "null")
    except urllib.error.HTTPError as err:
        return err.code, err.read().decode()
    except (urllib.error.URLError, ConnectionError, TimeoutError) as err:
        return 0, str(err)


def wait(what, check, timeout_s=120):
    deadline = time.time() + timeout_s
    while time.time() < deadline:
        if check():
            print(f"{what}: ok")
            return
        time.sleep(2)
    sys.exit(f"{what}: not ready after {timeout_s}s")


def main():
    wait("Grafana /api/health", lambda: get(f"{GRAFANA}/api/health")[0] == 200)
    wait("Prometheus has the fake lab series", lambda: (lambda s, b: s == 200 and len(b["data"]["result"]) > 0)(
        *get(f"{PROMETHEUS}/api/v1/query?" + urllib.parse.urlencode(
            {"query": 'rate(node_network_transmit_bytes_total{node="R1",device="eth0"}[5s])'}))))

    status, health = get(f"{GRAFANA}/api/datasources/uid/prometheus/health", auth=True)
    print("data source health:", status, health)
    if status != 200 or health.get("status") != "OK":
        sys.exit("FAIL: the provisioned Prometheus data source is not healthy")

    status, dash = get(f"{GRAFANA}/api/dashboards/uid/pathlens-links", auth=True)
    if status != 200:
        sys.exit(f"FAIL: dashboard pathlens-links not found ({status}): {dash}")
    meta, model = dash["meta"], dash["dashboard"]
    print("dashboard:", model["title"], "| folder:", meta.get("folderTitle"), "| provisioned:", meta.get("provisioned"),
          "| panels:", len(model["panels"]))
    if not meta.get("provisioned") or meta.get("folderTitle") != "PathLens" or len(model["panels"]) != 4:
        sys.exit("FAIL: dashboard not provisioned as expected")

    failures = 0
    for panel in DASHBOARD["panels"]:
        for t in panel["targets"]:
            status, reply = get(f"{PROMETHEUS}/api/v1/query?" + urllib.parse.urlencode({"query": t["expr"]}))
            result = reply["data"]["result"] if status == 200 else []
            values = [float(r["value"][1]) for r in result]
            ok = len(result) == 1 and all(math.isfinite(v) for v in values)
            failures += not ok
            print(f"{'ok  ' if ok else 'FAIL'} {panel['title']} | {t['legendFormat']} = {values}")
    if failures:
        sys.exit(f"FAIL: {failures} dashboard queries did not return exactly one finite series")

    # One query through Grafana's own data source proxy, as a panel runs it.
    first = DASHBOARD["panels"][0]["targets"][0]
    status, reply = get(f"{GRAFANA}/api/ds/query", auth=True, body={
        "from": "now-5m", "to": "now",
        "queries": [{"refId": "A", "datasource": {"uid": "prometheus"}, "expr": first["expr"],
                     "instant": True, "range": False}]})
    frames = reply.get("results", {}).get("A", {}).get("frames", []) if status == 200 else []
    print("through Grafana:", status, "frames:", len(frames))
    if not frames:
        sys.exit(f"FAIL: Grafana could not run a dashboard query: {reply}")
    print("OK: Grafana as code works.")


if __name__ == "__main__":
    main()
