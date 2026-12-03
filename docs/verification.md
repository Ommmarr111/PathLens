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
| V7 | PostgreSQL version >= 15 and pg_stat_statements | Ali | Not run | | |
| V8 | Tempo version and search | Ali | Not run | | |
| V9 | OTel Collector endpoint (protocol, port) | Ali | Not run | | |
| V10 | Real span attributes from checkout | Omar | Not run | | |
| V11 | .NET 10 LTS and base image tags | Omar | Passed | .NET 10 is LTS, end of support Nov 14, 2028; latest patch 10.0.15 (official .NET support policy, checked Dec 3). `sdk:10.0.404-alpine3.24` and `aspnet:10.0.15-alpine3.24` pull, build and run in CI (run 47173929058) | 2026-12-03 |
| V12 | Prometheus retention (7 days) | George | Not run | | |
| V13 | Current span at the EF Core interceptor | Omar | Not run | | |
| V14 | PostgreSQL jsonlog settings and fields | Omar, Ali | Not run | | |
| V15 | pg_stat_statements available for the spike | Ali | Not run | | |
| V16 | Tempo response for an unknown trace ID | Omar | Not run | | |
| V17 | Prometheus lookback and `timestamp()` behaviour | Omar | Not run | | |
| V18 | What the DB CLIENT span covers | Omar | Not run | | |
| V19 | Single host clock; jsonlog timestamp meaning and precision | Omar, Ali | Not run | | |
| V20 | One SQL statement per command in checkout | Omar | Not run | | |
