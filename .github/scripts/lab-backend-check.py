"""The back-end on the running lab (Execution Plan §1, items 4, 5 and 6), with load from client.

Run after the whole Compose is up with --profile lab and client sends POST /checkout. Checks
/api/health, /api/paths, /api/links/metrics, /api/topology/health and /api/trace-records against
real lab data (Prometheus, Tempo, platform database). Prints every reply.
Usage: python3 -I lab-backend-check.py   (BACKEND_URL, default http://localhost:8080)
"""
import json
import os
import sys
import time
import urllib.error
import urllib.request

BACKEND = os.environ.get("BACKEND_URL", "http://localhost:8080")
LINKS = {"L2", "L3", "L4", "L5", "L6", "L7"}
SHAPED = {"L2", "L3"}
problems = []


def get(path):
    try:
        with urllib.request.urlopen(BACKEND + path, timeout=30) as resp:
            return resp.status, json.loads(resp.read().decode() or "null")
    except urllib.error.HTTPError as err:
        return err.code, json.loads(err.read().decode() or "null")


def show(path):
    status, body = get(path)
    print(f"===== GET {path}: {status} =====")
    print(json.dumps(body, indent=2))
    if status != 200:
        problems.append(f"{path} returned {status}")
    return body if status == 200 else None


def check(ok, message):
    if not ok:
        problems.append(message)


# Health: every source up. Waits, because Prometheus needs a few scrapes first.
for _ in range(60):
    try:
        status, body = get("/api/health")
        if status == 200 and body["status"] == "ok":
            break
    except (urllib.error.URLError, ConnectionError, json.JSONDecodeError):
        pass
    time.sleep(2)
health = show("/api/health")
if health:
    for name in ("platform_db", "prometheus", "tempo"):
        check(health["components"][name] == "ok", f"health: {name} is {health['components'][name]}")

# Path (item 5).
path = show("/api/paths?from=checkout&to=database")
if path:
    check(path["links"] == ["L5", "L2", "L3", "L6"], f"path links {path['links']}")
    check(path["routers"] == ["R2", "R1", "R3"], f"path routers {path['routers']}")

# Link metrics (item 6): every link, both directions and every probe with real values.
metrics = show("/api/links/metrics")
if metrics:
    seen = {link["link_id"] for link in metrics["links"]}
    check(seen == LINKS, f"links {sorted(seen)}")
    for link in metrics["links"]:
        lid = link["link_id"]
        for d in link["directions"]:
            check(d["status"] == "ok" and d["util_pct"] is not None,
                  f"{lid} {d['from_node']}->{d['to_node']}: util {d['util_pct']} ({d['status']})")
        check(len(link["probes"]) >= 1, f"{lid}: no probe")
        for p in link["probes"]:
            check(p["status"] == "ok" and p["latency_ms"] is not None and p["loss_pct"] is not None,
                  f"{lid} probe {p['src_if']}->{p['dst']}: {p['status']}")
        check(link["qdisc_status"] == "ok", f"{lid}: qdisc_status {link['qdisc_status']}")
        if lid in SHAPED:
            check((link["util_pct_max"] or 0) > 0, f"{lid}: no utilisation under load")

# Topology health: colours from evidence, nothing unknown, every node reachable.
topo = show("/api/topology/health")
if topo:
    for link in topo["links"]:
        check(link["status"] != "unknown", f"health {link['link_id']}: unknown {link['reasons']}")
    for node in topo["nodes"]:
        check(node["status"] == "reachable", f"health {node['node_id']}: {node['status']} {node['reasons']}")

# Trace records (item 4): checkout -> database calls from the lab, server_ms estimated by C.
traces = show("/api/trace-records?limit=100")
if traces:
    records = traces["records"]
    check(len(records) > 0, "no trace records")
    check(traces["skipped"] == {"invalid_span": 0, "unresolved_peer": 0}, f"skipped {traces['skipped']}")
    for r in records:
        check((r["from"], r["to"]) == ("checkout", "database"), f"{r['span_id']}: {r['from']} -> {r['to']}")
        check(r["server_ms_source"] == "estimated", f"{r['span_id']}: source {r['server_ms_source']}")
    estimated = [r for r in records if r["server_ms_status"] == "estimated" and r["server_ms"] is not None]
    print(f"{len(estimated)} of {len(records)} records have an estimated server_ms")
    check(len(estimated) > 0, "no record has an estimated server_ms (C needs the hop probes)")

for p in problems:
    print(f"::error::{p}")
if problems:
    sys.exit(1)
print("The back-end returns real lab data for health, paths, link metrics, topology health and trace records.")
