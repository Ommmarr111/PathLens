# PathLens — Phase 1 Technical Baseline

**Version 1.2 · Dec 1, 2026**

This is the technical reference for Phase 1. It says how the system is built and why.

- The **API contract** is `/contracts/openapi.yaml`.
- **Tasks and owners** are in the Execution Plan.
- **Implementation rules** for the back-end are in the Backend Implementation Guidelines.

Some decisions depend on a value that must be checked on the lab, such as a metric name or a version. Those checks are listed in §9. If a check gives a different result, we change configuration, not the design.

To change a decision, open an issue. The back-end lead decides and records the result in `/docs/decisions.md`.

---

## 1. Sources of truth

| What | Where |
|---|---|
| Lab topology (fixed, matches the built lab, never edited) | `/lab/topology.yaml` |
| API contract (v1.0) | `/contracts/openapi.yaml` |
| Technical decisions | this document |
| Scope, plan, network answers | `/docs/PathLens Proposal.md`, `/docs/PathLens Phase 1 Execution Plan.md`, `/docs/Metrics.md` |
| Code | the Git repository |

If any document conflicts with `topology.yaml`, the other document is wrong.

---

## 2. Phase 1 in one page

**Goal.** By Jan 1, 2027 the platform runs with one `docker compose up`. It shows the real topology, network metrics and application traces in the UI.

**What the demo shows**
1. `docker compose up`. The UI opens on the real topology (7 nodes, 6 links).
2. The client sends load. The UI lists trace records. For each database call it shows:
   - `client_ms` (measured)
   - `server_ms` (time inside PostgreSQL)
   - `outside_db_ms` (time outside PostgreSQL)
3. We add `tc netem` delay on L3. Three things happen together:
   - `outside_db_ms` rises.
   - `server_ms` stays the same.
   - The measured latency of L3 rises and the link turns red on the map.
4. We saturate L2 with iperf3. Utilisation reaches about 95% and the link turns red.
5. The same events are visible in Grafana.

**Architecture**

```
LAB NETWORK (topology.yaml)                       MANAGEMENT NETWORK
client ─L7─ R1 ─L2─ R2 ─L5─ checkout ──spans──►   OTel Collector ──► Tempo ──────┐
            R1 ─L3─ R3 ─L6─ database (10.0.6.10)                                │
            R1 ─L4─ dns          │ PostgreSQL log (read-only volume)             │
                                 └───────────────────────────────────────┐       │
                                                  Prometheus ◄── exporters        │
                                                  Grafana                ▼       ▼
                                                  PathLens back-end (ASP.NET Core)
                                                      │
                                                  Platform PostgreSQL (topology)
                                                      ▲
                                                  React UI ── REST (/contracts/openapi.yaml)
```

**Principles**
1. The back-end reads, combines and serves data. In Phase 1 it writes nothing except the topology seed.
2. Metrics stay in Prometheus and traces stay in Tempo. Nothing is copied into SQL.
3. The topology database maps every outside name (label, IP, container name, peer address) to a node, using the alias table.
4. Outside names (metric names, labels, span attributes) live in configuration, not in code.
5. Missing data is `null` with a status. It is never 0, and a link is never shown green without evidence.
6. Measured, derived and estimated values are always labelled as such.
7. There is no Phase 2 code in Phase 1.

---

## 3. Topology

**Nodes**

| Node | Type | IP(s) | Notes |
|---|---|---|---|
| R1 | router | eth0 10.0.2.1 (L2), eth1 10.0.3.1 (L3), eth2 10.0.4.1 (L4), eth3 10.0.7.1 (L7) | |
| R2 | router | eth0 10.0.2.2 (L2), eth1 10.0.5.1 (L5) | |
| R3 | router | eth0 10.0.3.2 (L3), eth1 10.0.6.1 (L6) | |
| checkout | host | 10.0.5.10 | service `checkout` |
| database | host | 10.0.6.10 | service `database` |
| client | host | 10.0.7.10 | load generator, not traced |
| dns | host | 10.0.4.10 | alias `dnsmasq` |

**Links**

| Link | a end | b end | Capacity |
|---|---|---|---|
| L2 | R1:eth0 | R2:eth0 | 10 Mbit |
| L3 | R1:eth1 | R3:eth0 | 10 Mbit |
| L4 | R1:eth2 | dns:eth0 | 100 Mbit |
| L5 | R2:eth1 | checkout:eth0 | 100 Mbit |
| L6 | R3:eth1 | database:eth0 | 100 Mbit |
| L7 | R1:eth3 | client:eth0 | 100 Mbit |

**Paths**
- client → checkout: L7, L2, L5 (through R1, R2)
- checkout → database: L5, L2, L3, L6 (through R2, R1, R3). This is the only traced path.
- checkout → dns: L5, L2, L4. Monitored only.

**Rules that matter for the code**
- The `a` end of every link is a router interface. We measure each link from its `a` end.
- Aliases include container names, which can differ from the node ID (`r1` for R1, `dnsmasq` for dns).
- Monitoring components run on a separate management network that is not in the graph.

---

## 4. Decisions

### 4.1 Topology and database
- The platform database is seeded from `topology.yaml`. No node, interface or link name is written in code.
- **Tables:** `node`, `interface`, `link`, `service`, `alias`, `topology_meta` (§6). There is no `devices` table.
- **`users` and `incidents` are added in Phase 2.** Nothing in Phase 1 uses them.
- **Alias lookup** is exact and case-sensitive. It is the only way to turn an outside name into a node ID.
- **Path function** `topology_path(src_node, dst_node)`:
  - returns ordered hops: `hop_no, link_id, from_node, egress_interface, ingress_interface, to_node, capacity_mbps`
  - only routers can be transit nodes
  - returns the shortest path and protects against loops
- **The seed script fails on any of these:**
  - duplicate ID, IP or alias
  - interface ID not equal to `node:ifname`
  - IP outside its link subnet
  - `interfaces[].link` not matching `links[].a/b`
  - an interface used by two links
- **The schema** is a set of numbered plain-SQL scripts in `/db/platform`.
  - Compose runs them in this order: schema, then seed, then the path function.
  - There are no EF migrations.

### 4.2 Traces and database time
- The back-end reads traces from the **Tempo HTTP API**. There is no trace-ingest endpoint and no spans table. Jaeger is the fallback.
- Only **checkout** is instrumented. The client is not traced.
- **One trace record per database call:** one record for each DB CLIENT span from checkout to database, keyed by `trace_id + span_id`.

**Trace record fields**

| Field | Meaning |
|---|---|
| `client_ms` | Duration of the DB CLIENT span. Measured |
| `server_ms` | Time inside PostgreSQL. Measured if the source is `pg_log`, estimated if the source is `estimated` |
| `server_ms_source` | `pg_log` or `estimated` |
| `server_ms_status` | Why `server_ms` has a value or is null (§7.3) |
| `outside_db_ms` | `client_ms − server_ms`. Only when `server_ms_status = measured`. It is time outside PostgreSQL (network + driver + protocol), **not pure network time** |

**Where `server_ms` comes from**
- **B (`pg_log`):**
  - checkout puts `trace_id` and `span_id` in a SQL comment
  - PostgreSQL writes a JSON log
  - the back-end reads the log from a read-only volume
  - used only if it passes the spike in §7.3
- **C (`estimated`):** `client_ms` minus the sum of the latest hop round-trip times on the path. This is the fallback.
- **`pg_stat_statements`** only gives averages. It is used to check B during the spike, never as a value for one call.
- **The back-end never connects to the demo database.**

**Record rules**
- An invalid span (end before start, duration ≤ 0) is skipped and counted in `skipped.invalid_span`.
- A peer that cannot be resolved is skipped and counted in `skipped.unresolved_peer`.
- There is no silent fallback for a single record.
- Durations are rounded to 3 decimals.

### 4.3 Metrics
- **Scrape intervals:**
  - every 1 s: router interface counters, qdisc drops, per-container CPU and memory (cAdvisor), ICMP hop probes
  - every 15 s: everything else
- **Retention:** 7 days.
- **Metric catalogue:** a config file (`config/metric-catalog.json`) holds metric names, labels, PromQL templates and windows. The defaults come from `Metrics.md` R2.
- **Utilisation:**
  - measured at the link's `a`-end interface: tx = a→b, rx = b→a
  - `util_pct = bps ÷ (capacity_mbps × 1,000,000) × 100` for each direction
  - `util_pct_max` is the higher of the two
  - values are not capped at 100
- **Loss and latency:**
  - taken from the probe whose `src_if` is the link's `a` end; L2 and L3 also report the reverse probe
  - loss uses a 30 s window
  - latency is the latest RTT
- **qdisc drops:** the field is `null` until the metric name is confirmed on the lab.
- **CPU and memory:** from cAdvisor. No Phase 1 endpoint uses them.
- **Data status values:**
  - `no_data`: empty result, NaN, or a negative computed value
  - `stale`: the newest sample is older than 5 × the scrape interval
  - `upstream_error`: Prometheus returned an error
  - `not_available`: the metric is not configured yet
- **HTTP clients:**
  - timeout: Prometheus 5 s, Tempo 10 s
  - one retry on connection failure only
  - no cache

**Map colours (display only, not detection)**
- Link `critical` if any fresh signal shows:
  - loss ≥ 5%, or
  - `util_pct_max` ≥ 95%, or
  - a probe that failed for the whole window.
- Link `warning` if any fresh signal shows loss > 0 or `util_pct_max` ≥ 80%.
- Link `ok` only if all required signals (both directions of utilisation and the `a`-end probe) are present, fresh and below warning.
- Otherwise the link is `unknown`.
- Node `reachable` if a fresh probe to it succeeded, `unreachable` if all fresh probes to it failed, and `unknown` otherwise.
- Thresholds live in config.

### 4.4 API
- **Format:**
  - JSON fields in snake_case
  - timestamps in ISO-8601 UTC
  - durations as numbers ending in `_ms`
  - all paths under `/api/`
- **Errors** use ProblemDetails with a fixed `code` (§5).
- **When an endpoint fails:** it returns an error only when its main data source fails:
  - Prometheus for metrics and map colours
  - Tempo for trace records
  - the platform database for topology and paths

  If a secondary source fails, the endpoint returns 200 with `null` values.
- **Phase 2 endpoints** appear in the contract as placeholders (`x-phase2`, return 501). The back-end does not implement them.
- **Login** is a stub in Phase 1:
  - one user, with username, password and role set by environment variables
  - other endpoints do not require a token
  - the response has the same shape it will have in Phase 2
- **Limits** (configurable):
  - trace records: default last 15 minutes, max 60 minutes; `limit` default 20, max 100
  - metric range: max 60 minutes, step ≥ 1 s
- **CORS** allows only the configured front-end origin.
- **`GET /healthz`** is a liveness check for Docker. It is not part of the API contract. `/api/health` reports the dependencies.
- **To change the contract after v1.0:**
  - open a PR with the `contract-change` label
  - the back-end lead approves it (Execution Plan §6)
  - CI regenerates the client and reruns the contract tests

### 4.5 Lab
- **checkout connects to the database at `10.0.6.10`**, not by hostname. This makes sure database traffic crosses R2, R1 and R3.
  - NW-7 is done only when traffic counters on L2, L3 and L6 rise under load.
- **DNS** is not on the request path in Phase 1, and there is no `dns_ms`. DNS faults are a Phase 2 topic.
- **Management network:** the back-end, platform database, Prometheus, Grafana, Collector and Tempo run on it. Lab containers join it only when they need to (exporters, sending spans).

### 4.6 Engineering
- **.NET 10 (LTS):** SDK and images pinned.
- **Back-end projects:** Api, Application, Domain, Infrastructure, plus tests. The checkout demo app is a separate single project.
- **EF Core** is used database-first and read-only. Entities are scaffolded from the schema.
- **Tests:**
  - xUnit
  - real PostgreSQL in tests (Testcontainers)
  - recorded responses for Prometheus, Tempo and the PostgreSQL log
- **Configuration and secrets** come from environment variables. `.env.example` is in the repo; no secrets are committed.
- **PostgreSQL:** both instances on the same major version, 15 or later.

### 4.7 Phase 2 contracts prepared in Phase 1
- **Fault ground truth** (`fault_log.json`) records: start time, fault type, layer, target, target link (for network faults), end time.
  - target = interface ID for network faults, node ID otherwise
- **Layers:** application, database, dns, network. CPU saturation on checkout counts as application.
- **Definitions:**
  - uptime = HTTP probe success from the client
  - MTTR = average of `resolved_at − opened_at`
  - both are calculated in Phase 2

---

## 5. API summary

The full contract is `/contracts/openapi.yaml`.

| Method | Path | Purpose | Phase 1 |
|---|---|---|---|
| GET | `/api/health` | Back-end and dependency status | Required |
| GET | `/api/topology` | Topology graph | Required |
| GET | `/api/topology/health` | Map colours for links and nodes | Required |
| GET | `/api/paths?from=&to=` | Directional path | Required |
| GET | `/api/links/metrics?link_ids=` | Current link metrics | Required |
| GET | `/api/links/{link_id}/metrics/range` | Utilisation over time (FE-5) | Optional |
| GET | `/api/trace-records?start=&end=&limit=` | Trace records in a time range | Required |
| GET | `/api/trace-records/{trace_id}` | Trace records of one trace | Required |
| POST | `/api/auth/login` | Login stub | Required |

**Error codes**

| HTTP | `code` |
|---|---|
| 400 | `validation_failed`, `invalid_time_range` |
| 401 | `invalid_credentials` |
| 404 | `unknown_node`, `unknown_link`, `unknown_trace` |
| 422 | `no_path` |
| 500 | `topology_not_loaded`, `internal_error` |
| 502 | `upstream_error` |
| 503 | `upstream_unavailable`, `platform_db_unavailable` |
| 504 | `upstream_timeout` |

**Edge cases**

| # | Case | Response |
|---|---|---|
| 1 | Topology not seeded | 500 `topology_not_loaded` |
| 2 | Platform database down | 503 `platform_db_unavailable` |
| 3 | Prometheus unreachable / timeout (metrics, map colours) | 503 / 504 |
| 4 | A series is missing | 200, value `null`, status `no_data` |
| 5 | A series is old | 200, status `stale` |
| 6 | Probe data missing for a link or node | 200, `unknown` unless another signal shows a problem |
| 7 | Computed metric is negative or NaN | `no_data` |
| 8 | Tempo unreachable / timeout / error | 503 / 504 / 502 |
| 9 | Malformed `trace_id` | 400 `validation_failed` |
| 10 | Trace not found | 404 `unknown_trace` (a very new trace may need a few seconds) |
| 11 | Trace found but has no database spans | 200, `records: []` |
| 12 | Span with invalid duration | Record skipped, counted in `skipped.invalid_span` |
| 13 | Peer cannot be resolved | Record skipped, counted in `skipped.unresolved_peer` |
| 14 | No log match, unclear match, or source down | `server_ms = null`, status `unmatched` / `ambiguous` / `source_unavailable` |
| 15 | `server_ms > client_ms`, or server time outside the span | `server_ms = null`, status `out_of_bounds` |
| 16 | Source is estimated (C) | `outside_db_ms` is always `null` |
| 17 | Invalid or too-long time range | 400 `invalid_time_range` |

---

## 6. Platform database

| Table | Columns | Constraints |
|---|---|---|
| `node` | `id`, `type` | PK `id`; `type` in (router, host) |
| `interface` | `id`, `node_id`, `ifname`, `ip` | PK `id`; FK node; unique `ip`; unique (`node_id`, `ifname`); `id` = `node_id:ifname` |
| `link` | `id`, `a_interface_id`, `b_interface_id`, `capacity_mbps`, `subnet` | PK `id`; FKs to interface; each end unique; a ≠ b; capacity > 0 |
| `service` | `name`, `node_id` | PK `name`; FK node |
| `alias` | `alias`, `node_id` | PK `alias`; FK node |
| `topology_meta` | `version_label`, `source_hash`, `loaded_at` | One row per seed |

**Demo database** (separate instance):
- tables `products` and `orders`
- `pg_stat_statements` enabled
- script in `/db/demo`
- no EF migrations

---

## 7. How the back-end reads data

### 7.1 Prometheus
1. Load the needed links and interfaces from the platform database.
2. Build one query per metric for all needed interfaces, from the catalogue templates. Label values come only from the database.
3. Turn labels back into node IDs through the alias table. Ignore interfaces that are not in the topology (for example `lo`).
4. Mark old samples as `stale`.

### 7.2 Tempo
1. Search for `checkout` traces in the time range.
2. Fetch each trace.
3. Keep the DB CLIENT spans and apply the record rules (§4.2).
4. Resolve the peer (`to`) through the alias table.
5. Get `server_ms` from the configured source.
6. Run the timing checks (§7.3) and fill `server_ms_status` and `outside_db_ms`.

### 7.3 Database time (`server_ms`)

**Spike (BE-3, by Dec 10).** It never blocks other work: trace records first ship with C.

| Step | What | Measures |
|---|---|---|
| S1 | 100 calls with PostgreSQL logging off | baseline `client_ms` |
| S2 | the same 100 calls with logging on | logging overhead |
| S3 | match every DB span to its log entry and run the timing checks | match rate |
| S4 | log bytes per statement × demo load | log volume per hour |
| S5 | read 60 minutes of log | read time |
| S6 | compare the mean of B with the `pg_stat_statements` mean for the same run | agreement |

**B is used only if all of these pass:**
1. ≥ 95% of DB spans end up `measured`.
2. Logging adds ≤ 10% to median `client_ms`. *Not met reliably on the lab (7.8 % to 35.7 %, 0.04 to 0.34 ms, seven runs); B is used anyway as a documented deviation, D-036, `/docs/be-3-server-ms.md`.*
3. Log rotation keeps ≥ 60 minutes within the disk budget.
4. Reading 60 minutes of log takes ≤ 1 s.
5. The mean of B is within 20% of the `pg_stat_statements` mean. If `pg_stat_statements` is not available, this step is recorded as not done.

Otherwise C stays. The result and the numbers go into `/docs/be-3-server-ms.md`.

**Timing checks.** `server_ms` counts as `measured` only if all four pass:
1. **Same call:** the log entries match the span by `trace_id + span_id`.
2. **One statement:** the span has exactly one SQL statement. checkout sends one statement per command.
3. **Inside the span:** the server time falls inside the span's start and end. The only tolerance allowed is the log timestamp precision.
4. **Size:** `0 < server_ms ≤ client_ms`.

**`server_ms_status` values**

| Status | Meaning | `server_ms` | `outside_db_ms` |
|---|---|---|---|
| `measured` | B passed all four checks | value | `client_ms − server_ms` |
| `estimated` | C produced a value | value | `null` |
| `unmatched` | No log entry for the span | `null` | `null` |
| `ambiguous` | More than one statement, or the match is unclear | `null` | `null` |
| `out_of_bounds` | Check 3 or 4 failed, or the C estimate ≤ 0 | `null` | `null` |
| `source_unavailable` | Log not reachable (B), or probe data missing (C) | `null` | `null` |

---

## 8. Optional (only if all required work is on track)
- `GET /api/links/{link_id}/metrics/range` and the L2/L3 trend chart (FE-5).

---

## 9. Lab and setup checks

Results go in `/docs/verification.md`. A different result changes configuration only.

| ID | Check | Owner | How |
|---|---|---|---|
| V1 | Interface labels | George | PromQL `count by (node, device) (node_network_transmit_bytes_total)` |
| V2 | Probe labels | Ali | `count by (src, src_if, dst) (probe_success)`, expect 8 series |
| V3 | cAdvisor container names | George | `count by (name) (container_cpu_usage_seconds_total)` |
| V4 | Scrape intervals | George | Prometheus UI → Status → Targets |
| V5 | qdisc metric name | George | node_exporter `/metrics` page on a router, search "qdisc" |
| V6 | DB traffic crosses the routers | George | under load, `rate(node_network_transmit_bytes_total{node="R1",device="eth1"}[5s]) * 8` rises |
| V7 | PostgreSQL version and extension | Ali | `SELECT version();` and `SHOW shared_preload_libraries;` |
| V8 | Tempo version and search | Ali | image tag; search a test span |
| V9 | Collector endpoint | Ali | protocol and port in `.env.example` |
| V10 | Span attributes | Omar | open a real checkout trace in Tempo |
| V11 | .NET 10 LTS | Omar | official .NET support policy |
| V12 | Retention 7 days | George | Prometheus start flag |
| V13 | Which span is current when the SQL comment is added | Omar | during the spike |
| V14 | PostgreSQL JSON log settings and fields | Omar, Ali | real log lines during the spike |
| V15 | `pg_stat_statements` available | Ali | `SHOW shared_preload_libraries;` |
| V16 | Tempo answer for an unknown trace ID | Omar | request a random ID |
| V17 | Prometheus keeps old values for a while | Omar | stop an exporter and watch |
| V18 | What the DB CLIENT span covers | Omar | compare span times with log times |
| V19 | One host clock; log timestamp precision | Omar, Ali | compose setup and real log lines |
| V20 | One SQL statement per command | Omar | checkout settings and the log |

---

## 10. Phase 1 task order

| Task | What | Owner | Gate | Done when |
|---|---|---|---|---|
| T-01 | Share the repo and docs with the team | Omar | Dec 3 | Team has access; tasks on the board |
| T-02 | Lab checks (§9) | George, Ali | Dec 3–17 | Results in `/docs/verification.md` |
| T-03 | Back-end skeleton (BE-1) | Omar | Dec 3 | Builds in CI and runs in a container |
| T-04 | API contract v1.0 (BE-A2) | Omar | Dec 3 | `/contracts/openapi.yaml` v1.0 in the repo |
| T-05 | Shared setup: config, errors, JSON, CORS, logging | Omar | Dec 5 | Every error returns ProblemDetails with `code` |
| T-06 | Demo database script | Omar | Dec 5 | Runs on an empty database |
| T-07 | Checkout v0, no tracing (BE-2) | Omar | Dec 6 | Image handed to George; V6 passes |
| T-08 | Checkout tracing + SQL comment + `span-attributes.md` (BE-2) | Omar | Dec 10 | Spans visible in Tempo |
| T-09 | Database time spike (BE-3) | Omar, Ali | Dec 10 | `/docs/be-3-server-ms.md` merged; B or C chosen |
| T-10 | Tempo reader (BE-5 part 1) | Omar | Dec 10 | Back-end prints a trace record |
| T-11 | Platform database access (scaffold, repositories, aliases) | Omar | Dec 15 | Tests: 7 nodes, 12 interfaces, 6 links |
| T-12 | `/api/topology` + `/api/health` (BE-8 part 1) | Omar | Dec 17 | UI map reads the real topology |
| T-13 | Login stub | Omar | Dec 17 | UI logs in against the back-end |
| T-14 | Prometheus reader (BE-4) | Omar | Dec 19 | Queries work on the lab |
| T-15 | Link metrics + map colours (BE-4) | Omar | Dec 24 | L2/L3 utilisation correct under iperf3; map colours change |
| T-16 | `/api/paths` (BE-8 part 2) | Omar | Dec 24 | checkout→database = L5, L2, L3, L6 via R2, R1, R3 |
| T-17a | Trace records with C (BE-5 part 2) | Omar | Dec 23 | Endpoints work on real Tempo; edge cases tested |
| T-17b | Switch to B if the spike passed | Omar | Dec 24 | netem on L3 raises `outside_db_ms`, `server_ms` stays flat |
| T-18 | Contract tests against the real back-end (BE-A6, FE-8) | Omar, Abdaltwab | Dec 24 | CI green |
| T-19 | End-to-end test and demo script (BE-7, FE-7) | Omar, Abdaltwab | Dec 26–30 | Demo runs on a clean machine |
