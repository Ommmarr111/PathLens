# Verification results

Each item is defined in Technical Baseline §9 (how to check, expected result, what changes if different).
Update the row when the check is done. A different result changes configuration, not code; report it to the architect.

| ID | Check | Owner | Status | Result | Date |
|---|---|---|---|---|---|
| V1 | Interface labels (`node`, `device`) | George | Not run | | |
| V2 | Probe labels (`src`, `src_if`, `dst`) | Ali | Not run | | |
| V3 | cAdvisor container names | George | Not run | | |
| V4 | Scrape intervals (1 s filtered set / 15 s) | George | Not run | | |
| V5 | qdisc metric name and labels | George | Not run | | |
| V6 | DB traffic crosses R2, R1, R3 (counters on L2, L3, L6 rise under load) | George | Not run | | |
| V7 | PostgreSQL version >= 15 and pg_stat_statements | Ali | Partly done | No-lab demo database: `postgres:17-alpine` is PostgreSQL 17.12; `pg_stat_statements` preloaded and created (CI run 47386392661, D-026). Still to check on the lab database | 2026-12-04 |
| V8 | Tempo version and search | Omar (D-014) | Passed | `grafana/tempo:2.10.1`. TraceQL search `{ resource.service.name = "checkout" }` with `start`/`end`/`limit` returns real checkout traces (CI job "Trace flow", run 47177185619). Note: search results drop leading zeros of `traceID` | 2026-12-03 |
| V9 | OTel Collector endpoint (protocol, port) | Omar (D-014) | Passed | OTLP gRPC on `otel-collector:4317` (OTLP HTTP on 4318 also open). checkout: `OTEL_EXPORTER_OTLP_ENDPOINT=http://otel-collector:4317`, `OTEL_EXPORTER_OTLP_PROTOCOL=grpc` (`ops/tracing`). Goes into `.env.example` with DO-9 | 2026-12-03 |
| V10 | Real span attributes from checkout | Omar | Passed (outside the lab) | Every name in `/contracts/span-attributes.md` is present on the real DB CLIENT spans in Tempo: `db.system.name=postgresql`, `db.namespace`, `db.operation.name`, `db.query.text`, `server.address`, `server.port` (int). Parent = the HTTP SERVER span. In CI `server.address` is `demo-db`; recheck the value `10.0.6.10` on the lab | 2026-12-03 |
| V11 | .NET 10 LTS and base image tags | Omar | Passed | .NET 10 is LTS, end of support Nov 14, 2028; latest patch 10.0.15 (official .NET support policy, checked Dec 3). `sdk:10.0.404-alpine3.24` and `aspnet:10.0.15-alpine3.24` pull, build and run in CI (run 47173929058) | 2026-12-03 |
| V12 | Prometheus retention (7 days) | George | Not run | | |
| V13 | Current span at the EF Core interceptor | Omar | Passed (outside the lab) | The SQL comment carries the DB CLIENT span's own `span_id`: 600 of 600 spans matched their log lines (BE-3 run 47389584471, `docs/be-3-server-ms.md`) | 2026-12-04 |
| V14 | PostgreSQL jsonlog settings and fields | Omar, Ali | Partly done | Settings in `db/demo/README.md` (D-026), checked on `postgres:17-alpine` (PostgreSQL 17.12) in CI run 47386392661: file `postgresql-<hour>.json`, one JSON object per line; duration and SQL are both in `message`: `duration: 0.178 ms  execute <unnamed>: /* pathlens trace_id=… span_id=… */ INSERT …` (Npgsql extended protocol), parameters in `detail`, `query_id` filled. Each statement is logged as three lines, `parse`, `bind` and `execute`, each with its own duration and the same trace comment (CI run 47387015027); which one(s) B counts is open for BE-3. Still to check: the lab database | 2026-12-04 |
| V15 | pg_stat_statements available for the spike | Ali | Partly done | `SHOW shared_preload_libraries` = `pg_stat_statements`; it counts checkout's statements (CI run 47386392661). Still to check on the lab database | 2026-12-04 |
| V16 | Tempo response for an unknown trace ID | Omar | Passed | `/api/v2/traces/<id>`: 200 with `{"trace":{},"metrics":{}}`. `/api/traces/<id>` (v1): 404 with an empty body. The back-end treats an empty trace or a 404 as `unknown_trace` (D-019) | 2026-12-03 |
| V17 | Prometheus lookback and `timestamp()` behaviour | Omar | Partly done | On Prometheus 3.13.5 (CI): an instant query returns the evaluation time, not the sample time; `timestamp(up)` returns the real scrape time (D-022). Still to check on the lab: how long a stopped exporter's last value keeps being returned | 2026-12-03 |
| V18 | What the DB CLIENT span covers | Omar | Passed (outside the lab) | All three log lines (`parse`, `bind`, `execute`) of every statement fall inside its DB CLIENT span, 1 ms tolerance (BE-3 run 47389584471) | 2026-12-04 |
| V19 | Single host clock; jsonlog timestamp meaning and precision | Omar, Ali | Partly done | `timestamp` has millisecond precision and is written when each step (`parse`, `bind`, `execute`) ends; no-lab Compose is one host, one clock (BE-3 run 47389584471). Still to check: one clock on the lab host | 2026-12-04 |
| V20 | One SQL statement per command in checkout | Omar | Passed (outside the lab) | 600 of 600 DB spans have exactly one `execute` log line (BE-3 run 47389584471) | 2026-12-04 |
