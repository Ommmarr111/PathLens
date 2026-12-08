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
| Collector and Tempo (DO-4), top-level Compose with the lab included (DO-9) | Done [Confirmed] | `ops/tracing/`, `/compose.yaml` |
| Database JSON log, `pg_stat_statements`, read-only log mount (DO-6, demo database) | Done outside the lab [Confirmed] | `db/demo/README.md`, D-026 |
| `server_ms` spike (BE-3): C (estimate) kept; B re-measured on the lab | Decided [Confirmed] | `docs/be-3-server-ms.md`, D-027 |
| Grafana as code (DO-8a) | Done [Confirmed] | `ops/grafana/`, D-029 |
| Metric catalogue: labels confirmed on the lab (V1, V2), `qdisc_drops` active (V5) | Done [Confirmed] | `backend/config/metric-catalog.json` |
| AI-1 contracts (Raghad), reviewed: node reasons use `HealthReason`, `date-time` checked | Done [Confirmed] | `contracts/ai/` |
| CI: 10 jobs (11 checks with the .NET matrix), including "Lab network" | Done [Confirmed] | `.github/workflows/ci.yml` |

Left for the back-end. No new code is planned; all of it waits for the lab or the front-end:

| Item | Waits for |
|---|---|
| BE-4 "Done when": link metrics and health on L2 and L3 under load | NW-7 (load from `client`) |
| BE-3 re-run on the lab database; T-17b (B) only if all five criteria pass there | NW-7 |
| V14 (JSON log) and V17 (lookback) on the lab | NW-7, Prometheus on the lab |
| Contract tests against the real back-end (FE-8 part 2) | Abdaltwab (§3) |
| End-to-end test and demo script (BE-7, FE-7) | Everything above |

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
| cAdvisor `v0.52.1` (per-container CPU and memory) | NW-8b, V3 | `lab/compose.yaml` |
| Images pinned (`nicolaka/netshoot:v0.17`, `prom/blackbox-exporter:v0.30.0`, ...) | Baseline §4.6 | `test_lab_compose.py` |

### 2.2 To do, in this order

| # | Item | Task, owner | Detail | Gate |
|---|---|---|---|---|
| 1 | Real checkout and PostgreSQL in the lab | NW-7, George | Replace the netshoot stand-ins in `lab/compose.yaml`. **checkout:** built from `./demo/checkout`, IP `10.0.5.10`, also on `management` (spans to `otel-collector:4317`, gRPC), `ConnectionStrings__Demo` with `Host=10.0.6.10`; copy the environment of `checkout-nolab` in `ops/tracing/compose.checkout.yaml`. **database:** `postgres:17-alpine`, IP `10.0.6.10`, init from `./db/demo/001_demo.sql`, the `command` block of `database-nolab` (JSON log on the `demo-db-log` volume, `pg_stat_statements`), **not** on `management`. Both still need `apply-tbf.sh` and `apply-routes.sh` at start, but their images have no `tc` or `ip` [Assumption: either install `iproute2` in the image, or run the scripts from a netshoot sidecar with `network_mode: "service:checkout"` and `NET_ADMIN`; keep the CI "Lab network" job green either way] | Thu Dec 10 |
| 2 | Load from `client` | NW-7, George | About 5 `POST /checkout` per second to `10.0.5.10` (D-028). Above 11 per second, tell Omar | Thu Dec 10 |
| 3 | V6 under load | George | L2, L3 and L6 counters rise under the load (now only checked with ping) | Thu Dec 10 |
| 4 | postgres_exporter on the database host; V7 and V15 on the lab database | DO-6, Ali | V7 and V15 are about `database` (10.0.6.10), not `platform-db` | Thu Dec 17 |
| 5 | lab-check script: interface names, IPs, paths against `topology.yaml` | NW-6, George | CI already checks the Compose file and runs a ping matrix; NW-6 checks the running lab | Thu Dec 17 |
| 6 | Disk growth per day against the 7-day retention | NW-8b, George | Write the number in `docs/verification.md` | Thu Dec 24 |
| 7 | One netem fault run and one congestion run in Grafana | NW-9, George | Screenshots saved | Thu Dec 24 |
| 8 | (S) dnsmasq records; DNS and HTTP probes | NW-5, DO-5b | Only if everything above is on track | — |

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
| Trace records | `server_ms_source` is `estimated` (C, D-027), so `server_ms_status` is `estimated` and `outside_db_ms` is `null` (it is set only when measured). Without probe data `server_ms_status` is `source_unavailable` and `server_ms` is `null` |
| Errors | ProblemDetails with a `code` field (contract enum): 400 `validation_failed`, `invalid_time_range`; 404 `unknown_node`, `unknown_link`, `unknown_trace`; 422 `no_path`; 500 `topology_not_loaded`; 502 `upstream_error`; 503 `upstream_unavailable`, `platform_db_unavailable`; 504 `upstream_timeout` |
| Running the back-end locally | `cp .env.example .env`, set passwords, `docker compose --profile no-lab up -d --build`; back-end on `BACKEND_PORT` (8080 by default) |
| Still open | Confirm `frontend/package.json` with `lint` and `build` scripts and a `package-lock.json`, so the CI front-end job runs them (D-017); contract tests (FE-8) |

## 4. Lab-day checklist

Run in this order when George says the lab is up. Expected result in brackets.

1. `git switch main && git pull`; `docker compose --profile lab up -d --build`
   [all services up, `lab-firewall` exited 0; no `-nolab` service running].
2. `docker compose ps` [R1, R2, R3, client, checkout, database, dns, prometheus, plus the platform].
3. `http://localhost:8080/api/health` (or `BACKEND_PORT`) [`status: ok`: platform_db, prometheus, tempo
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
    `server_ms_source: estimated`, `server_ms_status: estimated` with a number].
11. Grafana `http://localhost:3000`, dashboard "PathLens: links" [4 panels with data].
12. **BE-3 on the lab:** run `.github/scripts/be3-spike.py` with `COMPOSE="docker compose --profile lab"`,
    `DB_SERVICE=database`, `CHECKOUT_URL` = the published checkout address [criterion 2 decides B or C].
13. Record every result in `docs/verification.md`, and fix the catalogue if §2.2 differs.
14. **NW-9:** one netem fault run and one congestion run, screenshots from Grafana.
