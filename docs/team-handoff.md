# Phase 1: where the back-end is, and what it needs from the network and front-end teams

Status on 2026-12-09. Owner: Omar. Every point says where it comes from: [Confirmed] = in the
repository or the Execution Plan, [Assumption] = our working choice until checked, [Pending] = waits
for someone.

## 1. Back-end and DevOps: done

Everything that does not need the lab or the front-end is built and checked in CI on real
PostgreSQL 17, Tempo 2.10.1 and Prometheus 3.13.5.

| Area | State | Where |
|---|---|---|
| All Phase 1 contract endpoints: topology, paths, link metrics, topology health, trace records, health | Done [Confirmed] | `contracts/openapi.yaml`, `backend/` |
| Platform database: schema, seed generated from `topology.yaml`, path function | Done [Confirmed] | `db/platform/`, `scripts/platform_seed.py` |
| checkout demo app with tracing (V10, V13, V18, V20 passed outside the lab) | Done [Confirmed] | `demo/checkout/` |
| Collector and Tempo (DO-4), top-level Compose with the lab and the front-end included (DO-9) | Done [Confirmed] | `ops/tracing/`, `/compose.yaml`, D-035 |
| Database JSON log, `pg_stat_statements`, read-only log mount (DO-6, demo database) | Done outside the lab [Confirmed] | `db/demo/README.md`, D-026 |
| `server_ms` spike (BE-3), re-run on the lab: **B is used** (`pg_log`) as a documented deviation: the logging-overhead criterion is not met reliably (0.04–0.34 ms), so `outside_db_ms` carries about that much logging cost (D-036) | Decided [Confirmed] | `docs/be-3-server-ms.md`, D-027, D-036 |
| B in the back-end (T-17b): `server_ms` from the demo database's JSON log, `outside_db_ms` reported; CI: netem on L3 raises `outside_db_ms`, `server_ms` flat | Done [Confirmed], CI run 48583103608: 100 of 100 lab records `measured`; 5 ms netem on L3 raised median `outside_db_ms` 0.539 → 5.650 ms while `server_ms` moved 0.295 → 0.362 ms | `PgLogServerTimeSource`, D-036 |
| Grafana as code (DO-8a) | Done [Confirmed] | `ops/grafana/`, D-029 |
| Metric catalogue: labels confirmed on the lab (V1, V2), `qdisc_drops` active (V5) | Done [Confirmed] | `backend/config/metric-catalog.json` |
| AI-1 contracts (Raghad), reviewed: node reasons use `HealthReason`, `date-time` checked | Done [Confirmed] | `contracts/ai/` |
| CI: 11 jobs (12 checks with the .NET matrix), including "Lab network" and "Full stack on the lab" | Done [Confirmed] | `.github/workflows/ci.yml` |
| The back-end on the running lab: `--profile lab up`, ~5 req/s from `client`; `/api/health` all ok, `/api/paths` L5, L2, L3, L6, `/api/links/metrics` every link and probe `ok` with numbers, `/api/topology/health` no `unknown`, every node reachable, trace records checkout → database | Done in CI [Confirmed], run 48193333992 | `.github/scripts/lab-backend-check.py` |

Left for the back-end:

| Item | Waits for |
|---|---|
| BE-4 "Done when" on a lab host: L2 and L3 under the real load | George: run `bash scripts/e2e/e2e.sh` once on a lab host (it checks L2 and L3 under the 5 req/s load). First lab-host run, 2026-12-12 (Abdaltwab's laptop, Windows 11, Docker Desktop 29.10.1, 3.6 GB for Docker): `E2E OK`, all four steps, 100 of 100 trace records `measured` |
| ~~V14 (JSON log) and V17 (lookback) on the lab~~ **Done** | V14 passed (T-17b), V17 passed in 0.7 s (D-038), see `docs/verification.md` |
| ~~Contract tests against the real back-end (FE-8 part 2)~~ **Done** | Schemathesis in CI, parts 1 and 2 (D-041) |
| End-to-end test and demo script (BE-7, FE-7): **built** (D-039), `scripts/e2e/e2e.sh` and `docs/demo-script.md`; run in CI by "Full stack on the lab" | **Done 2026-12-12 (Omar):** clean-machine run (`--fresh`) on the demo laptop (T-19). The `--fresh` run on 2026-12-12 did not pass on its own: `down -v` with `--profile lab` leaves containers of the `no-lab` profile, which then fail step 1 (remove them with `docker compose --profile no-lab down -v` first; since 2026-12-12 `--fresh` does this itself); a Docker Hub timeout stopped step 4. Re-run without `--fresh`: `E2E OK` |

## 2. Network and lab (George, Ali)

### 2.1 Done

From PRs #17 (George), #20 and #21 (Ali), then fixed and measured in CI (D-032, D-033) [Confirmed]:

| Item | Task | How it is checked |
|---|---|---|
| Lab Compose in `/compose.yaml` (`include`), profile `lab`, one start command: `docker compose --profile lab up -d --build` | NW-3, DO-9 | CI "docker compose config" |
| R1 to R3, client, checkout, database, dns on L2 to L7 with the interface names and IPs of `topology.yaml` | NW-3 | `scripts/tests/test_lab_compose.py` |
| Static routes at container start; every host reaches every other host; paths as in `topology.yaml` | NW-3 | CI "Lab network": 12 pings, 2 traceroutes |
| `lab-firewall`: one-shot DOCKER-USER rule, needed when br_netfilter is on (`start.sh` removed) | NW-3 | CI "Lab network" runs with br_netfilter on |
| tbf on both ends of every link (10 Mbit L2, L3; 100 Mbit the rest), burst rate / 250 | NW-4 | test against `capacity_mbps`; iperf3 in CI: L2 9.36, L3 9.41 Mbit/s |
| Prometheus `v3.13.5`: 1 s for interface counters, qdisc drops, cAdvisor CPU and memory, probes; 15 s for the rest; 7-day retention | NW-8a, V4, V12 | `lab/prometheus.yml` |
| node_exporter on R1 to R3 with `--collector.qdisc` (`node_qdisc_drops_total`) | NW-8a, NW-8b | CI "Lab network" |
| 8 blackbox ICMP hop probes with `src`, `src_if`, `dst`; timeout 800 ms | DO-5a, V2 | `lab/blackbox.yml`, `lab/prometheus.yml` |
| cAdvisor `v0.55.1` (per-container CPU and memory; v0.52.1 lost the container names on Docker with the containerd image store, D-039) | NW-8b, V3 | `lab/compose.yaml` |
| Images pinned (`nicolaka/netshoot:v0.17`, `prom/blackbox-exporter:v0.30.0`, ...) | Baseline §4.6 | `test_lab_compose.py` |
| Real checkout and PostgreSQL in the lab (`checkout-app`, `database-app` in the nodes' namespaces), spans to Tempo with `server.address` `10.0.6.10`; L2, L3, L6 counters rise under requests from `client` | BE-2, NW-7 (part 1), V6, V10 | CI "Lab network" (D-034) |

### 2.2 To do, in this order

| # | Item | Task, owner | Detail |
|---|---|---|---|
| 1 | ~~Load from `client`~~ **Done 2026-12-11** | NW-7 part 2 | Service `client-load` starts with the lab: a new `POST /checkout` every 0.2 s (5 per second, D-028, D-038). CI checks the rate |
| 2 | V6 with the real load | George | CI already shows L2, L3, L6 counters rise for 100 requests (D-034); confirm with the 5 req/s load on the lab host |
| 3 | ~~postgres_exporter; V7 and V15 on the lab database~~ **Done 2026-12-11** | DO-6, Ali | V7, V15 passed on `database-app` (Ali, PR #29). The exporter runs in R3's namespace (D-037), not the database's: the database is not on management, so Prometheus could not reach it there (the earlier advice in this row was wrong). CI checks both on the lab |
| 4 | ~~lab-check script~~ **Done 2026-12-11** | NW-6 | `bash lab/lab-check.sh` on the running lab: interfaces, IPs, tbf, paths, iperf3 both ways on every link; `LAB OK` at the end (55 checks passed in CI, D-038). George: run it once on a lab host. 55 of 55 on Abdaltwab's laptop, 2026-12-12; one earlier run right after the build read 5.44 Mbit/s on L2 R1 → R2 (limit 8.5), then passed twice |
| 5 | ~~Disk growth per day against the 7-day retention~~ **Measured 2026-12-12** | NW-8b | About 3.2 GB per day under the demo load, in CI (D-043, `docs/verification.md`). Capped since D-044 (Docker logs 10 MB × 3 per container, Tempo 24 h): the total stops at about 5.4 GB |
| 6 | ~~One netem fault run and one congestion run in Grafana~~ **Done in CI 2026-12-11** | NW-9 | Workflow "Lab runs" (run 48862109290): L2 critical (`utilisation`) under iperf3, L3 critical (`loss`) under 10 % netem loss, both back to ok; Grafana screenshots in its artifact `lab-runs`. For the demo, repeat once on a lab host and keep the screenshots (D-038) |
| 7 | (S) dnsmasq records; DNS and HTTP probes | NW-5, DO-5b | Only if everything above is on track | — |

Rules for every change to the lab [Confirmed]:

- Paths in `lab/compose.yaml` start with `./` from the repository root, and every service has
  `profiles: ["lab"]` (D-031).
- Do not declare the `management` network in `lab/compose.yaml`; it comes from `ops/tracing/compose.yaml`.
- Pin every image to a version tag, never `latest`.
- Python is for helper scripts only, never a runtime service (Execution Plan §3); metrics come from
  standard exporters (Metrics.md R2).
- Run `python3 -m unittest discover -s scripts/tests` before a PR; open a PR, do not push to `main`.

Prometheus labels the back-end and Grafana use [Confirmed on the lab, V1, V2, V5]:

| Series | Labels |
|---|---|
| `node_network_transmit_bytes_total`, `node_network_receive_bytes_total` | `node` (= R1, R2, R3), `device` (= eth0 ...) |
| `node_qdisc_drops_total` | `node`, `device`, `kind` (root qdisc, `tbf`) |
| `probe_success`, `probe_icmp_duration_seconds{phase="rtt"}` | `src`, `src_if` (= `R1:eth0`), `dst` (= node ID) |

If a name or label changes: tell Omar. The fix is one edit in `backend/config/metric-catalog.json`
and regenerating the Grafana dashboard; no code change.

### 2.3 Load

The `client` sends about 5 `POST /checkout` per second (D-028, confirmed by George). Above 11 per
second, tell Omar: BE-3 criterion 4 would need a new check.

## 3. What we need from the front-end (Abdaltwab)

| Item | Detail |
|---|---|
| API client and mock | Generated from `contracts/openapi.yaml` (FE-1, FE-2). The back-end follows it exactly; any mismatch is a bug to report |
| Refresh | Poll `/api/topology/health` and `/api/links/metrics` every 5 s (D-030). No WebSockets |
| Map colours | Take `status` from `/api/topology/health`; do not recompute from numbers (D-015) |
| Values that are `null` | A metric whose status is not `ok` (`stale`, `no_data`, `upstream_error`, `not_available`) comes back as `null` with its status (D-023). Show it as missing, not as 0 |
| Trace records | `server_ms_source` is `pg_log` (B, D-036): most records are `measured`, with `server_ms` and `outside_db_ms` (= `client_ms − server_ms`, time outside PostgreSQL, not pure network time; it includes about 0.04–0.34 ms of logging cost, D-036). `unmatched`, `ambiguous`, `out_of_bounds` and `source_unavailable` come with `server_ms` and `outside_db_ms` `null` |
| Errors | ProblemDetails with a `code` field (contract enum): 400 `validation_failed`, `invalid_time_range`; 404 `unknown_node`, `unknown_link`, `unknown_trace`; 422 `no_path`; 500 `topology_not_loaded`; 502 `upstream_error`; 503 `upstream_unavailable`, `platform_db_unavailable`; 504 `upstream_timeout` |
| Running the back-end locally | `cp .env.example .env`, set passwords, `docker compose --profile no-lab up -d --build`; back-end on `BACKEND_PORT` (8080 by default). A `.env` made before D-036 still has `DEMO_DB_LOG_MIN_DURATION_MS=-1`: set it to `0`, or every trace record is `unmatched` (B needs every statement in the log) |
| Done (2026-12-10) [Confirmed] | Pages on the real back-end through the generated client, 5 s polling (FE-6); map with health colours and the checkout → database path (FE-4); real login stub; Prism mock `npm run mock` (FE-2); demo mode `?demo=1` and tour (FE-7) |
| In Docker Compose (D-035) | `frontend/Dockerfile` (Vite build, served by nginx); nginx forwards `/api` to the back-end, so the UI and API share one origin. UI on `http://localhost:4173` (`FRONTEND_PORT`). CI checks the UI and `/api` through it on the running lab |
| Done (2026-12-12) [Confirmed] | Contract tests in CI (FE-8, D-041): part 1 Schemathesis against the Prism mock (job "Contract tests against the mock"), part 2 against the real back-end (step in "Full stack on the lab") |
| UI on a lab host (2026-12-12) | `e2e.sh` step 4 passed on Abdaltwab's laptop: the UI pages and `/api` through nginx on `http://localhost:4173`, the login stub |
| Still open | A look by eye at every page on the lab host |

## 4. Lab-day checklist

Run in this order when George says the lab is up. Expected result in brackets.

1. `git switch main && git pull`; `docker compose --profile lab up -d --build`
   [all services up, `lab-firewall` exited 0; no `-nolab` service running].
2. `docker compose ps` [R1, R2, R3, client, checkout, checkout-app, database, database-app, dns, prometheus, plus the platform].
3. `GET /api/health`: sign in to the UI (`http://localhost:4173`) and read the status pills at the top; without a login it answers 401 (D-079) [`status: ok`: platform_db, prometheus, tempo
   all `ok`; `server_time_source` `ok`].
4. **V1, V5:** in Prometheus (`http://localhost:9090`) run
   `node_network_transmit_bytes_total{node="R1",device="eth0"}` and `node_qdisc_drops_total`
   [one series each, labels as in §2.2].
5. **V2:** `probe_success{src_if="R1:eth0",dst="R2"}` [one series, value 1].
6. **V4:** `count by (job) (scrape_duration_seconds)` and the scrape interval in the targets page [1 s].
7. `/api/links/metrics` [all 6 links, `status: ok`, numbers, not `null`].
8. **V6:** start the load; L2, L3 and L6 utilisation in Grafana and `/api/links/metrics` rise
   [L5, L2, L3, L6 carry checkout traffic].
9. `/api/topology/health` [colours; L2 and L3 turn warning under the 10 Mbit shaping].
10. `/api/trace-records` [`from: checkout`, `to: database` (resolved from `10.0.6.10`),
    `server_ms_source: pg_log`, most records `server_ms_status: measured` with `server_ms` and `outside_db_ms`].
11. Grafana `http://localhost:3000`, dashboard "PathLens: links" [4 panels with data].
12. **BE-3 on the lab:** done in CI (D-036, `docs/be-3-server-ms.md`). To repeat it on a lab host, run
    `.github/scripts/be3-spike.py` with `COMPOSE="docker compose --profile lab"`, `DB_SERVICE=database-app`,
    `CHECKOUT_URL=http://localhost:8081` [compare with the four CI runs in `docs/be-3-server-ms.md`].
13. Record every result in `docs/verification.md`, and fix the catalogue if §2.2 differs.
14. **NW-9:** done in CI (workflow "Lab runs"); to repeat on the lab host, the steps are in `.github/scripts/lab-runs.py` (iperf3 R1 → R2 for 60 s; `tc qdisc replace dev eth1 root netem loss 10%` on R1 for 90 s, then `sh /lab/apply-tbf.sh`), with screenshots from Grafana.
