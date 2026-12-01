# PathLens: Phase 1 Execution Plan

**Version 1.1, updated Dec 1, 2026 (synchronized with the Phase 1 Technical Baseline v1.1)**

**Team:** Omar (Back-end lead, integrator) · Raghad (Data, contracts, AI prep) · Abdaltwab (Front-end) · George (Network, lab) · Ali (Network, DevOps)

**Deadline:** Phase 1 done by Jan 1, 2027

## 1. What Phase 1 delivers

Contracts, the network lab, one demo application, and metrics and traces flowing into the back-end and UI. Phase 1 is done when all of these are true:

1. One `docker compose up` starts the lab and the platform (back-end, front-end, databases, Prometheus, Grafana, OTel Collector, Tempo).
2. lab-check validates interface names, IPs and paths against topology.yaml (topology v6, fixed) and prints pass or fail. Link capacities are verified by iperf3.
3. Prometheus scrapes every second: router interface counters, qdisc drops, per-container CPU and memory (cAdvisor), ping probes per hop; everything else every 15 seconds.
4. The checkout demo app (with PostgreSQL) sends spans to the OTel Collector, which forwards them to Tempo. The back-end returns one trace record per checkout-to-database call with client_ms, server_ms, server_ms_source, server_ms_status and outside_db_ms (derived, reported only when server_ms is measured).
5. The path query checkout to database returns links L5, L2, L3, L6, routers R2, R1, R3 and ordered hops with egress and ingress interfaces.
6. The back-end returns per-direction utilisation, loss and latency for every link (L2 and L3 verified under load) and the topology health status (/api/topology/health).
7. OpenAPI v1.0 (Phase 1 subset) is frozen. The UI runs on the real back-end for health, topology, topology health colours, path, link metrics and trace records. Login is a fixed-user stub.
8. The repo is protected and CI is green on main.
9. One manual netem fault run and one congestion run are visible in Grafana.
10. Phase 2 AI contracts are merged: evidence-bundle and output JSON schemas (AI-1), and scenario catalogue with ground-truth format (AI-3).

**Nice to have (only if everything above is on track):** DNS records (NW-5), DNS/HTTP probes (DO-5b), extra Grafana panels (DO-8b), L2/L3 trend chart (FE-5), AI model shortlist and prompt (AI-2).

**Not in Phase 1:** incident lifecycle, rule engine, automated fault runner, SLA reports, real JWT login, the AI Analysis Service. Their endpoints exist only as unfrozen stubs tagged x-phase2. The Uptime/MTTR/SLA pages are empty placeholders.

## 2. Who owns what

|Person|Owns|
|---|---|
|Omar|All C# (back-end, demo app, API endpoints). Approves contract changes. Integration of everything.|
|Raghad|OpenAPI review for schema and data consistency (the architect authors the contract), definitions (service, uptime, MTTR, SLA), PostgreSQL schema, recursive SQL path function, Python helper scripts (span generator, topology seed), Phase 2 AI prep. No C# by default.|
|Abdaltwab|React app, Cytoscape topology map, Prism mock server, API contract tests in CI.|
|George|Shared Python YAML loader for the fixed topology.yaml, lab Compose, traffic shaping, lab-check, `prometheus.yml`, node_exporter, qdisc metrics, cAdvisor, manual fault runs.|
|Ali|Repo, branch protection, CI, OTel Collector and Tempo, metric catalogue, Blackbox and postgres_exporter, Grafana as code, and the single top-level Compose (includes the lab and runs DB init: schema, then seed, then path function).|

**Backups:** George and Ali cover each other. Ali also covers Abdaltwab's builds. If Omar's capacity drops, the BE-8 endpoints can go to Raghad with Omar pairing on the first one. This is the only C# exception.

## 3. Decisions (locked)

|Topic|Decision|
|---|---|
|Database|PostgreSQL for both the platform and the demo app (two instances, same major version, 15 or later). No SQL Server. The platform schema is a set of numbered plain-SQL scripts; users and incidents are added in Phase 2.|
|Metrics|Stay in Prometheus; the back-end queries on demand. No copy into SQL, no TimescaleDB. 1 s scrape only for the filtered set, 15 s for the rest. Retention is 7 days; NW-8b measures disk growth and may adjust it.|
|Traces|OTel Collector and Grafana Tempo. The back-end reads Tempo's HTTP API on demand (Jaeger is the fallback). No trace-ingest endpoint and no spans table.|
|server_ms|Decided in BE-3 (timeboxed spike, Dec 10). B (trace_id and span_id in a SQL comment plus PostgreSQL jsonlog, read from a read-only volume) is used if it meets the five spike criteria in the Technical Baseline §7.4; otherwise C (client_ms minus summed per-hop probe RTT). pg_stat_statements is aggregate-only: it validates B (mean against mean over 100 calls) and is never a per-call value. Every record carries server_ms_source (pg_log or estimated) and server_ms_status. The back-end never connects to the demo database.|
|Topology and path|Plain SQL schema and a recursive SQL function, seeded from topology.yaml by a Python script.|
|Python|Helper scripts only (span generator, seed, lab scripts). Never a runtime service.|

## 4. Timeline

Every gate is a Thursday demo of what actually runs, not slides.

|Stage|Gate|What must be true|
|---|---|---|
|0. Kickoff|Thu Nov 26|Repo protected. Lab host verified (kernel, netem, RAM). Everyone sent availability and exam weeks. Plan sent to the supervisor.|
|1. Contracts and foundations|Thu Dec 3|OpenAPI v1.0 frozen. topology.yaml loader merged (topology.yaml v6 is fixed). Back-end and React skeletons build in CI. Collector and Tempo running standalone.|
|2. Check 1: traces flow|Thu Dec 10|Synthetic spans reach Tempo and the back-end prints a trace record. Lab Compose up with shaping. Checkout runs in the lab and sends spans. Schema and seed loaded in PostgreSQL. server_ms decision merged.|
|3. Check 2: real topology in UI|Thu Dec 17|UI map reads the real topology from the back-end. Prometheus scrapes router interfaces at 1 s. Ping probes and postgres_exporter up. Path function passes SQL tests.|
|4. All Must items|Thu Dec 24|Paths endpoint, link metrics and topology health, trace records with server_ms_source and server_ms_status, UI on real data, full Compose, fault and congestion runs, AI schemas merged.|
|5. Freeze and demo|Sat Dec 26 to Wed Dec 30|Fixes only. Clean-machine `docker compose up`, integration test, demo script. Dec 31 to Jan 1 is buffer.|

## 5. Tasks per person

"Done by" is the stage gate. Work in the order listed. (S) means nice to have.

### Omar

|Done by|ID|Task|Done when|
|---|---|---|---|
|0|L-1|Send the plan to the team and supervisor|Sent; reply tracked (does not block Stage 1)|
|1|BE-1|Back-end skeleton (ASP.NET Core, Clean Architecture, per the Backend Implementation Guidelines), health endpoint, Dockerfile|Builds in CI and runs in a container|
|2|BE-2|Checkout demo app (EF Core and Npgsql, product and checkout endpoints). Image v0 without tracing first, then OpenTelemetry spans|Runs in the lab; spans visible in Tempo|
|2|BE-3|Spike (timeboxed to Dec 10): B against the five criteria, with pg_stat_statements as validation over 100 calls|Decision note with measured results merged; B enabled or C kept|
|2|BE-5 (part 1)|Tempo trace reader, tested on Raghad's synthetic spans|Back-end prints a trace record|
|3|BE-8 (part 1)|Scaffold entities from the SQL schema (dotnet ef dbcontext scaffold); GET /api/health and GET /api/topology|UI map reads real topology|
|3-4|BE-4|Prometheus reader using the metric catalogue|Link metrics and topology health returned for all links; L2 and L3 verified under load|
|4|BE-8 (part 2)|GET /api/paths calling the SQL path function|checkout to database returns links L5, L2, L3, L6, routers R2, R1, R3 and ordered hops|
|4|BE-5 (part 2)|Trace-records endpoints with C first, then B if enabled by BE-3|Record has client_ms, server_ms, server_ms_source, server_ms_status and outside_db_ms|
|Ongoing|BE-6|Reviews for /contracts and /backend, OpenAPI approvals, Thursday gate check|Every gate passes|
|5|BE-7|End-to-end integration test and demo script (with FE-7)|Script passes cleanly|

### Raghad

|Done by|ID|Task|Done when|
|---|---|---|---|
|1|BE-A1|Review the architect's OpenAPI v1.0 candidate (/contracts/openapi.yaml): Phase 1 endpoints, x-phase2 stubs, trace schema with server_ms_status, edge-case matrix (Technical Baseline §5.10). Raise issues to the architect.|Review completed; raised issues decided by the architect|
|1|DEF|Definitions of service, uptime, MTTR, SLA|Merged; Omar approves|
|1|BE-A2|Review with Omar and Abdaltwab, freeze v1.0|v1.0 frozen|
|2|BE-A3|Numbered plain-SQL scripts: node, interface, link, service, alias, topology_meta (users and incidents are added in Phase 2)|Applies cleanly on an empty DB|
|2|BE-A5|Python synthetic span generator (OTLP to the Collector, switch to inflate latency)|Synthetic spans visible in Tempo|
|2|BE-A4a|Python seed script: topology.yaml into PostgreSQL (uses George's loader)|Seeded DB matches the yaml|
|3|BE-A4b|Recursive SQL path function with SQL tests on a fixture graph|checkout to database returns ordered hops over L5, L2, L3, L6 via R2, R1, R3|
|4|BE-A6|Contract and schema fixes after the freeze|Contract tests pass on the real back-end|
|4|AI-1|Evidence-bundle and output JSON schemas|Merged|
|4|AI-3|Scenario catalogue and ground-truth format, matching what George records in fault runs|Merged|
|S|AI-2|Model shortlist and prompt v1|Written|

### Abdaltwab

|Done by|ID|Task|Done when|
|---|---|---|---|
|1|FE-1|React project, routing, layout, API client generated from OpenAPI, lint|Runs locally and passes CI|
|1|FE-2|Prism mock server from OpenAPI; login screens and admin/viewer guards on the stub|Mock runs; stub login works|
|2|FE-3|Dashboard shell: Overview, Incidents (placeholder), Topology, Uptime/MTTR and SLA (placeholders), shared empty-state component|All pages reachable|
|2|FE-8 (part 1)|API contract tests (Schemathesis or Newman) in CI against the mock|Runs in CI and catches schema mismatches|
|3|FE-4|Cytoscape topology map: nodes, links with capacity, health colour, highlighted checkout to database path|Renders topology v6 with health colours from /api/topology/health|
|3|FE-6 (part 1)|Switch topology and health from the mock to the real back-end|UI shows real topology|
|4|FE-6 (part 2)|Switch path, link metrics and traces to the real back-end|UI shows real live data|
|4|FE-8 (part 2)|Contract tests against the real back-end|Green in CI|
|5|FE-7|Demo mode and walkthrough (with BE-7)|Demo script passes|
|S|FE-5|Trend chart for L2 and L3 utilisation|Renders live data|

### George

|Done by|ID|Task|Done when|
|---|---|---|---|
|0|NW-1|Lab host check: 3 containers, IP forwarding on R1, ping across R1, tc netem loss works (check the kernel if WSL2). Note the machine's RAM|Ping shows injected loss|
|1|NW-2|Shared Python YAML loader for the fixed topology.yaml (v6)|Loader merged; Omar approves|
|2|NW-3|Lab Compose: R1 to R3, client, checkout, database, dns; one Docker network per link L2 to L7; static routes; pinned interface names|Every host reaches every other host|
|2|NW-4|tc tbf shaping from capacity_mbps (L2 and L3 at 10 Mbit, others 100 Mbit), YAML-driven|iperf3 confirms about 10 Mbit on L2 and L3|
|2|NW-7|Run Omar's checkout and PostgreSQL in the lab|Checkout connects to 10.0.6.10; traffic counters on L2, L3 and L6 rise under load|
|3|NW-6|lab-check script: interface names, IPs, paths against topology.yaml|Prints pass or fail accurately|
|3|NW-8a|`prometheus.yml` and node_exporter on routers; filtered 1 s scrape of interface counters|All targets up|
|4|NW-8b|qdisc drops, cAdvisor per-container CPU and memory; measure disk growth per day against the 7-day retention|Metrics live; growth documented|
|4|NW-9|One netem fault run and one congestion run captured in Grafana|Screenshots saved|
|S|NW-5|dnsmasq records for checkout and database|dig resolves from checkout|

### Ali

|Done by|ID|Task|Done when|
|---|---|---|---|
|0|DO-1|Monorepo, branch protection, PR and issue templates, CODEOWNERS, GitHub Project board; turn this plan into issues|Repo protected|
|1|DO-4|OTel Collector and Tempo, standalone Compose first (Jaeger as fallback)|Synthetic spans visible in Tempo|
|1|DO-2|GitHub Actions: .NET build and test, front-end lint and build, docker compose config, yamllint on topology.yaml|Green on main|
|2|DO-7 (v0)|Metric catalogue draft: each Prometheus metric mapped to its interface or link|Draft merged|
|3|DO-7 (v1)|Catalogue final, approved by Omar|Used by BE-4|
|3|DO-5a|Blackbox ping probes per hop, timeout below the 1 s scrape interval|probe_success in Prometheus|
|3|DO-6|PostgreSQL logging for BE-3 (jsonlog, rotation keeping at least 60 minutes, read-only volume for the back-end), pg_stat_statements enabled for validation, postgres_exporter on the database host|Log volume mounted read-only in the back-end; pg_stat_statements queryable|
|4|DO-8a|Grafana as code: Prometheus datasource and one minimal dashboard (per-link utilisation and drops)|Loads automatically after compose up|
|2 to 5|DO-9|Top-level Compose built step by step: includes the lab, back-end, front-end, both PostgreSQL instances, Prometheus (with George's config), Grafana, Collector, Tempo; runs DB init (schema, seed, path function); .env.example and pinned versions|One `docker compose up` works on a clean machine|
|S|DO-5b, DO-8b|DNS/HTTP probes; extra Grafana panels|Active|
|S|DO-5c|ICMP probe from checkout's network namespace to 10.0.6.10 (src=checkout, dst=database)|probe_success visible for the new series|

### Key hand-offs

|From|To|What|Needed by|
|---|---|---|---|
|George|Everyone|topology.yaml loader (topology.yaml v6 is fixed)|Dec 3|
|Architect (via Omar)|Raghad, Abdaltwab|OpenAPI v1.0 candidate for review (frozen Dec 3)|Dec 2|
|Ali|Raghad, Omar|Collector and Tempo endpoint|Dec 3|
|Omar|George|Checkout image v0 (no tracing)|Dec 6|
|Raghad|Omar|SQL schema and seed|Dec 10|
|Omar|Ali|BE-3 decision, for postgres_exporter|Dec 10|
|George|Omar, Ali|Prometheus targets up|Dec 17|

## 6. Working rules

- **CODEOWNERS:** Omar reviews /contracts and /backend. George and Ali review each other on /lab and /ops. Abdaltwab and Raghad review each other on /frontend, contract tests, and data and AI scripts.
- **PRs:** one purpose each, about 300 changed lines at most, reviewed within 24 hours.
- **Contract changes:** after the OpenAPI freeze, any change needs the contract-change label and Omar's approval. CI regenerates the API client and reruns contract tests.
- **Blocked:** if you are blocked for more than a day, say so in the group and name who you are waiting for.

## 7. If we fall behind

**Drop nice-to-haves in this order:** AI-2, then DO-8b and DO-5b, then FE-5, then NW-5.

#### Smaller versions of Must tasks that still pass

- BE-5 ships with estimated server_ms (C) first; B replaces it only if BE-3 enables it.
- NW-8b uses node_exporter only (no cAdvisor); per-container CPU is then unavailable and Fault 7 in Phase 2 is at risk.
- FE-4 uses a fixed layout file in /frontend instead of auto-layout.
- NW-6 checks names, IPs and paths only.

**Never drop:** NW-3, NW-4, BE-2, DO-4, BE-5, BE-4, BE-A1, BE-A2, BE-A4a, BE-A4b, BE-8.

**If someone loses capacity (exams):** drop their nice-to-haves first, then hand their nearest blocking Must task to their backup.

## 8. Main risks

- **server_ms:** PostgreSQL emits no server spans. BE-3 decides, and any fallback is labelled in server_ms_source.
- **New components (Collector, Tempo):** started early in Stage 1. Jaeger is the drop-in fallback.
- **Lab host:** netem may be missing on WSL2, and RAM must fit about 15 containers. NW-1 checks both; switch machines before building the Compose if it fails. Interface names are pinned in NW-3 and verified by NW-6.

---

## Change log

**v1.1 (Dec 1, 2026)**: synchronized with the Phase 1 Technical Baseline v1.1. These edits are applied in the Project copy. The team master in the repository is not yet updated.

- **§1:**
  - **PL-01:** topology v6, fixed.
  - **PL-02:** cAdvisor and the 15 s set.
  - **PL-03:** trace record fields.
  - **PL-04:** ordered hops.
  - **PL-05:** link metrics and topology health.
  - **PL-06:** UI endpoints.
- **§2:**
  - **PL-07:** George row.
  - **PL-28:** Raghad row.
- **§3:**
  - **PL-08:** retention.
  - **PL-09:** server_ms.
  - **PL-10:** database.
- **§4:**
  - **PL-11:** Stage 1.
  - **PL-12:** Stage 4.
- **§5:**
  - **PL-13:** BE-3.
  - **PL-14:** BE-4.
  - **PL-15:** BE-5 part 2.
  - **PL-16:** BE-8 part 2.
  - **PL-17:** BE-A1.
  - **PL-18:** BE-A3.
  - **PL-19:** BE-A4b.
  - **PL-20:** FE-4.
  - **PL-21:** NW-2.
  - **PL-22:** NW-7.
  - **PL-23:** NW-8b.
  - **PL-24:** DO-6.
  - **PL-25:** new DO-5c.
  - **PL-26:** Key hand-offs.
  - **PL-30:** OpenAPI hand-off row.
  - **PL-29:** BE-1, ForgeCli removed.
- **§7:**
  - **PL-27:** fallbacks.
- **Formatting cleanup only:** removed PDF-conversion artifacts (split words, split table rows, highlight tags). No other wording changes.
