"""BE-7 / FE-7: the Phase 1 items that the back-end check does not cover (Execution Plan §1).

Runs in the e2e-check container on the management network (compose.yaml, profile "e2e"), after
lab-backend-check.py has checked items 4, 5 and 6. Checks:
  item 3  Prometheus: every target up; interface counters, qdisc drops, cAdvisor CPU and memory,
          the 8 hop probes, the HTTP uptime and DNS probes arrive every second (counted samples, not
          the config file); the uptime probe gets 200 from checkout
  item 7  the UI is served, reaches the back-end through nginx, login accepts the admin user
          and rejects a wrong password;
          every endpoint except login and logout needs a token (D-079)
  item 9  Grafana is up with the Prometheus data source and the links dashboard
Prints PASS or FAIL for each check. Exit code 0 only if everything passes.
"""
import base64
import json
import os
import sys
import time
import urllib.error
import urllib.parse
import urllib.request
from datetime import datetime, timedelta, timezone

UI = os.environ.get("UI_URL", "http://frontend")
PROMETHEUS = os.environ.get("PROMETHEUS_URL", "http://prometheus:9090")
GRAFANA = os.environ.get("GRAFANA_URL", "http://grafana:3000")
failed = []


def request(url, data=None, headers=None):
    """`url` is a URL or a urllib Request."""
    req = url if isinstance(url, urllib.request.Request) else urllib.request.Request(url, data=data, headers=headers or {})
    try:
        with urllib.request.urlopen(req, timeout=30) as resp:
            return resp.status, resp.read().decode()
    except urllib.error.HTTPError as err:
        return err.code, err.read().decode()


def check(ok, message):
    print(("PASS  " if ok else "FAIL  ") + message)
    if not ok:
        failed.append(message)


def promql(query):
    status, body = request(f"{PROMETHEUS}/api/v1/query?" + urllib.parse.urlencode({"query": query}))
    result = json.loads(body)["data"]["result"] if status == 200 else []
    return float(result[0]["value"][1]) if result else None


# ----- item 3: Prometheus, one-second metrics
for _ in range(30):
    _, body = request(f"{PROMETHEUS}/api/v1/targets")
    targets = json.loads(body)["data"]["activeTargets"]
    if targets and all(t["health"] == "up" for t in targets):
        break
    time.sleep(2)
down = [f"{t['labels']['job']} {t['scrapeUrl']}" for t in targets if t["health"] != "up"]
check(targets and not down, f"item 3: {len(targets)} Prometheus targets, down: {down or 'none'}")

# 20 s window: a series scraped every second has about 20 samples, one scraped every 15 s has 1 or 2.
ONE_SECOND = {
    "interface counters": 'node_network_transmit_bytes_total{job="node-exporter-fast"}',
    "qdisc drops": 'node_qdisc_drops_total{job="node-exporter-fast"}',
    "cAdvisor CPU": 'container_cpu_usage_seconds_total{job="cadvisor-fast", name=~"pathlens-r[123]"}',
    "cAdvisor memory": 'container_memory_working_set_bytes{job="cadvisor-fast", name=~"pathlens-r[123]"}',
    "hop probes": 'probe_success{job="blackbox-icmp"}',
    "HTTP uptime probe (NW-10)": 'probe_success{job="uptime_checkout"}',
    "DNS probe (NW-11)": 'probe_success{job="dns_lookup"}',
}
for name, series in ONE_SECOND.items():
    samples = promql(f"min(count_over_time({series}[20s]))")
    check(samples is not None and samples >= 16, f"item 3: {name} every second ({samples} samples in 20 s, at least 16)")
if any(m.startswith("item 3: cAdvisor") for m in failed):
    # V3: which container names cAdvisor reports on this machine.
    _, body = request(f"{PROMETHEUS}/api/v1/query?" + urllib.parse.urlencode(
        {"query": 'count by (name, id) (container_cpu_usage_seconds_total{job="cadvisor-fast"})'}))
    for series in json.loads(body)["data"]["result"][:15]:
        print("      cAdvisor series:", series["metric"])
    for query in ('scrape_duration_seconds{job="cadvisor-fast"}', 'avg_over_time(up{job="cadvisor-fast"}[1m])',
                  'scrape_samples_scraped{job="cadvisor-fast"}'):
        print(f"      {query} = {promql(query)}")
probes = promql('count(probe_success{job="blackbox-icmp"})')
check(probes == 8, f"item 3: {probes} hop probes, expected 8")
http_status = promql('probe_http_status_code{job="uptime_checkout", src="client", dst="checkout"}')
check(http_status == 200, f"Phase 2: the HTTP uptime probe from client gets {http_status} from checkout, expected 200 (V21)")

# ----- item 7: the UI on the real back-end and the login
for page in ("/", "/overview", "/topology", "/traces"):
    status, body = request(UI + page)
    check(status == 200 and '<div id="root"' in body, f"item 7: UI page {page} ({status})")
login_request = lambda password: urllib.request.Request(
    UI + "/api/auth/login",
    json.dumps({"username": os.environ["AUTH_ADMIN_USERNAME"], "password": password}).encode(),
    {"Content-Type": "application/json"},
)
login = lambda password: request(login_request(password))
status, body = login(os.environ["AUTH_ADMIN_PASSWORD"])
token = json.loads(body).get("access_token") if status == 200 else ""
check(status == 200 and json.loads(body)["token_type"] == "bearer", f"item 7: login accepts the admin user and returns a JWT ({status}, BE-14)")
bearer = {"Authorization": f"Bearer {token}"}
status, body = request(UI + "/api/health", headers=bearer)
check(status == 200 and json.loads(body)["status"] == "ok", f"item 7: /api/health through the UI origin ({status})")
status, _ = login(os.environ["AUTH_ADMIN_PASSWORD"] + "-wrong")
check(status == 401, f"item 7: login rejects a wrong password ({status})")

status, body = request(UI + "/api/analysis", b"{}", {"Content-Type": "application/json"})
check(status == 401 and json.loads(body).get("code") == "unauthorized",
      f"Phase 2: POST /api/analysis needs an admin token ({status}, BE-17)")

for path in ("/api/health", "/api/topology", "/api/topology/health", "/api/paths", "/api/links/metrics", "/api/trace-records",
             "/api/incidents", "/api/uptime", "/api/mttr", "/api/sla/reports", "/api/sla/reports/export"):
    status, _ = request(UI + path)
    check(status == 401, f"Phase 2: GET {path} needs a token ({status}, D-079)")
with urllib.request.urlopen(login_request(os.environ["AUTH_ADMIN_PASSWORD"]), timeout=30) as resp:
    cookie, *attributes = (resp.headers["Set-Cookie"] or "").split("; ")
check(cookie.startswith("pathlens_token=") and "httponly" in [a.lower() for a in attributes],
      f"Phase 2: login sets the token as an HttpOnly cookie through the UI origin ({attributes}, D-078)")
status, _ = request(UI + "/api/incidents", headers={"Cookie": cookie})
check(status == 200, f"Phase 2: GET /api/incidents answers with that cookie alone ({status}, D-078)")
status, body = request(UI + "/api/incidents", headers=bearer)
check(status == 200 and isinstance(json.loads(body).get("incidents"), list),
      f"Phase 2: GET /api/incidents answers with a token ({status}, BE-12)")
status, body = request(UI + "/api/uptime", headers=bearer)
check(status == 200 and json.loads(body)["status"] == "ok" and json.loads(body)["probe_samples"] > 0,
      f"Phase 2: GET /api/uptime reads the HTTP uptime probe ({status}, BE-13): {body}")
status, body = request(UI + "/api/mttr", headers=bearer)
check(status == 200 and json.loads(body)["incident_count"] >= 0, f"Phase 2: GET /api/mttr answers ({status}, BE-13): {body}")
# Three days that ended before today: the daily job fills them within a minute or two of a start, without data on a new lab.
today = datetime.now(timezone.utc).date()
days = f"from_day={today - timedelta(days=4)}&to_day={today - timedelta(days=2)}"
for _ in range(12):
    status, body = request(f"{UI}/api/sla/reports?{days}", headers=bearer)
    if status != 200 or len(json.loads(body)["days"]) == 3:
        break
    time.sleep(10)
check(status == 200 and len(json.loads(body)["days"]) == 3, f"Phase 2: GET /api/sla/reports has the three days ({status}, BE-19): {body}")
status, body = request(f"{UI}/api/sla/reports/export?{days}", headers=bearer)
check(status == 200 and body.startswith("day,service,uptime_pct,") and len(body.splitlines()) == 4,
      f"Phase 2: the SLA export is a CSV with a header and three days ({status}, BE-19)")

# ----- item 9: Grafana with the links dashboard (the fault and congestion runs are watched here)
auth = {"Authorization": "Basic " + base64.b64encode(f"admin:{os.environ['GRAFANA_ADMIN_PASSWORD']}".encode()).decode()}
status, body = request(f"{GRAFANA}/api/health")
check(status == 200 and json.loads(body).get("database") == "ok", f"item 9: Grafana is up ({status})")
status, body = request(f"{GRAFANA}/api/datasources/uid/prometheus", headers=auth)
check(status == 200 and json.loads(body).get("type") == "prometheus", f"item 9: Grafana data source prometheus ({status})")
# DO-10: checkout's traces through Grafana's Tempo data source, as Explore reads them.
search = urllib.parse.urlencode({"q": '{ resource.service.name = "checkout" }', "limit": 5})
status, body = request(f"{GRAFANA}/api/datasources/proxy/uid/tempo/api/search?{search}", headers=auth)
traces = json.loads(body).get("traces", []) if status == 200 else []
check(traces, f"Phase 2: Grafana's Tempo data source finds checkout traces ({status}, {len(traces)} traces, DO-10)")
status, body = request(f"{GRAFANA}/api/dashboards/uid/pathlens-links", headers=auth)
check(status == 200, f"item 9: Grafana dashboard pathlens-links ({status})")

print(f"\n{len(failed)} failed" if failed else "\nAll checks passed.")
sys.exit(1 if failed else 0)
