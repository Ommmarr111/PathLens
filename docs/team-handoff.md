# Phase 1: where the back-end is, and what it needs from the network and front-end teams

Status on 2026-12-04. Owner: Omar. Every point says where it comes from: [Confirmed] = in the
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
| Collector and Tempo (DO-4), top-level Compose (DO-9, step by step) | Done [Confirmed] | `ops/tracing/`, `/compose.yaml` |
| Database JSON log, `pg_stat_statements`, read-only log mount (DO-6) | Done [Confirmed] | `db/demo/README.md`, D-026 |
| `server_ms` spike (BE-3): C (estimate) kept; B re-measured on the lab | Decided [Confirmed] | `docs/be-3-server-ms.md`, D-027 |
| Grafana as code (DO-8a) | Done [Confirmed] | `ops/grafana/`, D-029 |
| Front-end refresh: HTTP polling every 5 s | Decided [Confirmed] | D-030 |
| CI: 9 jobs (10 checks with the .NET matrix), no skipped tests; BE-3 spike workflow | Done [Confirmed] | `.github/workflows/` |

Left for the back-end, all blocked on others:

| Item | Waits for |
|---|---|
| Lab checks V1, V2, V5, V6; fix the metric catalogue if a label differs | George, Ali (§2) |
| BE-3 re-run on the lab; T-17b (B) only if all five criteria pass there | George (§2) |
| postgres_exporter (end of DO-6) | Prometheus on the lab |
| Contract tests against the real back-end (FE-8 part 2) | Abdaltwab (§3) |
| End-to-end test and demo script (BE-7, FE-7) | Everything above |
| Branch protection on `main` (PR, 0 approvals, the CI checks) | Omar, in GitHub settings |

## 2. What we need from the network team (George, Ali)

### 2.1 The lab Compose (NW-3), and how it joins ours (D-031)

The Execution Plan asks for one `docker compose up` that starts the lab and the platform (goal 1,
DO-9) [Confirmed]. So the lab joins `/compose.yaml`; it is not a separate project.

1. **File:** `lab/compose.yaml`, added to the `include` list in `/compose.yaml` (the comment there marks
   the place). It becomes part of one merged model, so it uses the `management` network and the
   `demo-db-log` volume without declaring them again.
2. **Paths** inside it are relative to the repository root and start with `./` (`./lab/prometheus.yml`,
   not `./prometheus.yml`), because the merged model's project directory is the root. Without the
   leading `./`, Compose reads a bind mount source as a volume name.
3. **Profile:** every lab service has `profiles: [lab]`. The demo runs
   `docker compose --profile lab up -d --build`; without the lab we run `--profile no-lab`. Never both.
   (The plan says "one `docker compose up`"; one command with `--profile lab` is our reading of it
   [Assumption].)
4. **Service names = node IDs** from `topology.yaml`: `R1`, `R2`, `R3`, `client`, `checkout`,
   `database`, `dns`. Our stand-ins were renamed `checkout-nolab` and `database-nolab` to free these
   names.
5. **Management network:** Prometheus, every exporter and probe, and `checkout` join `management`
   (Baseline §4.5: monitoring is on a separate network, not in the topology graph).
   `database` does **not** join it: checkout must reach the database only through R2, R1 and R3.
6. **Prometheus:** service name `prometheus`, port 9090 inside, on `management`. Then
   `PROMETHEUS_URL=http://prometheus:9090` (already the default in `.env.example`) works for the
   back-end and Grafana with no change.
7. **checkout in the lab:** image built from `demo/checkout`, IP `10.0.5.10`,
   `ConnectionStrings__Demo` with `Host=10.0.6.10` (not a name), and
   `OTEL_EXPORTER_OTLP_ENDPOINT=http://otel-collector:4317`, `OTEL_EXPORTER_OTLP_PROTOCOL=grpc`, as in
   `ops/tracing/compose.checkout.yaml`.
8. **database in the lab:** `postgres:17-alpine`, IP `10.0.6.10`, init from `db/demo/001_demo.sql`, and
   the server settings in `db/demo/README.md` (`pg_stat_statements`, JSON log on the `demo-db-log`
   volume, statement logging off). Copy the `command` block of `database-nolab`.

### 2.2 Prometheus labels and metrics (Metrics.md R2, R3)

The back-end and Grafana are built on these names [Assumption until checked]:

| Series | Labels | Check |
|---|---|---|
| `node_network_transmit_bytes_total`, `node_network_receive_bytes_total` | `node` (= R1, R2, R3), `device` (= eth0 ...) | V1 (George) |
| `node_qdisc_drops_total` | `node`, `device` | V5 (George): name not confirmed yet |
| `probe_success`, `probe_icmp_duration_seconds{phase="rtt"}` | `src`, `src_if` (= `R1:eth0`), `dst` (= node ID) | V2 (Ali) |

The 8 hop probes: the a-end of every link, plus the reverse probe when the b end is a router (L2, L3):
`R1:eth0→R2`, `R2:eth0→R1`, `R1:eth1→R3`, `R3:eth0→R1`, `R1:eth2→dns`, `R1:eth3→client`,
`R2:eth1→checkout`, `R3:eth1→database`. Scrape every 1 s for these (V4). Probe timeout under 1 s (DO-5a).

If a name or label differs: tell Omar. The fix is one edit in `backend/config/metric-catalog.json`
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

1. `git switch omar && git pull`; `docker compose --profile lab up -d --build`
   [all services up; no `-nolab` service running].
2. `docker compose ps` [R1, R2, R3, client, checkout, database, dns, prometheus, plus the platform].
3. `http://localhost:8080/api/health` (or `BACKEND_PORT`) [`status: ok`: platform_db, prometheus, tempo
   all `ok`; `server_time_source` `ok`].
4. **V1, V5:** in Prometheus (`http://localhost:9090`, if George publishes the port) run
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
