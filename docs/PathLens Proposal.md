# PathLens: Network-Aware Application Monitoring and Root Cause Analysis

#### Graduation Project Proposal 2026-2027 | Version 2.1, updated Dec 1, 2026 (synchronized with the Phase 1 Technical Baseline v1.1)

**Team:** Omar Ahmed (Back-end lead, integrator) · Raghad Soliman (Data, contracts, AI) · Abdaltwab Sayed (Front-end) · George Amged (Network, lab) · Ali Mohamed (Network, DevOps)

**One-line summary.** A monitoring platform that does not only show that something is slow, but explains where the problem is by correlating application traces with network telemetry on a single topology graph, and proves its accuracy with fault injection.

## 1. Executive Summary

Modern applications run across hosts, routers, DNS, databases and, increasingly, several clouds. When an application becomes slow, the application team sees code and traces, the network team sees interfaces and routers, and nobody sees the whole path. Diagnosis becomes a manual, hours-long search, and every extra minute adds to the Mean Time To Recovery (MTTR).

Our team builds an **IT Monitoring and Management System** (uptime, MTTR, historical trends, automated SLA reports) and extends it with **PathLens**, an incident-intelligence module. PathLens ingests application traces and network metrics, maps them onto a topology graph, decides which layer is at fault (application, database, DNS or network), ranks the most likely components with a confidence score, and explains the result in plain language with evidence. A separate AI Analysis Service later receives the same structured evidence and is compared against the rule-based engine.

The work runs in two phases. **Phase 1 (weeks 1-6, ending Jan 1, 2027)** builds contracts, a Docker/Linux lab, one demo application, and metrics and traces flowing into the back-end and a UI. **Phase 2 (weeks 7-16)** adds incidents, uptime, MTTR and SLA reports, the rule-based engine, the AI Analysis Service and the evaluation.

The system is evaluated on a reproducible lab where faults are injected on purpose, so accuracy is measured against ground truth rather than claimed.

## 2. Problem Statement

**When a distributed application slows down, no single tool tells the operator whether the cause is the application, the database, DNS or a specific network link, because application data and network data are collected and displayed separately.**

- **Longer request paths.** A request crosses a load balancer, services, VPNs, routers and a database. Each hop can add delay.
- **Split visibility.** Network, cloud and application teams each use their own tool and see only their own piece.
- **Tool sprawl.** Different tools name the same device differently (hostname, IP, instance id) and timestamp events differently, so humans correlate by hand.
- **Coarse polling.** Metrics sampled every few minutes can average away short bursts that still hurt users.
- **Monitoring without explanation.** Dashboards report numbers (for example router CPU 90%) but not what they mean for a specific service.

**Research question.** Can combining application traces, network telemetry and a topology graph reduce diagnosis time and correctly identify the root-cause layer and component in a reproducible lab, using explainable rule-based and statistical methods? A second question: when an AI analysis service is given the same structured evidence, does it match or improve on the rule-based engine, and how consistent and trustworthy is it?

## 3. Existing Solutions and the Gap

|Tool family|Does well|Why it does not close the gap|
|---|---|---|
|Zabbix / Nagios|Availability checks, SNMP polling, alerting|Device-centric; no link to application traces or service dependencies|
|Prometheus + Grafana|Flexible metrics, dashboards, alerting|Shows data; does not correlate layers or explain causes|
|Uptime Kuma and similar|Uptime and status pages|No network path analysis or root-cause reasoning|
|Datadog / Dynatrace|Full-stack observability with AI assistance|Commercial and closed; not a research platform|
|ThousandEyes and similar|Strong network path visibility|Commercial; network paths rather than service-level traces|

**Our position.** We do not claim to replace these tools. We build an open, explainable correlation layer on top of standard open-source collectors, and we measure its diagnostic accuracy. That measurement, not the dashboard, is the contribution.

## 4. Proposed Solution

The system has four cooperating parts in one monorepo (the fourth is Phase 2 and never blocks the MVP):

- **Monitoring base.** Collects metrics and probes, calculates uptime and availability, and produces automated SLA reports.
- **Incident lifecycle.** Every detected problem becomes an incident with opened_at, resolved_at, affected service and status. MTTR is calculated from real incidents.
- **PathLens root-cause engine.** For each incident it attributes the layer, walks the topology path, scores candidate components and writes a ranked explanation. It is rule-based, and it is the MVP and the baseline.
- **AI Analysis Service (Phase 2).** A separate service that receives a structured evidence bundle for an incident (built by the back-end) and returns ranked suspects and an explanation in the same format as the rule engine, so the two can be compared on the same fault runs.

### Objectives

- Collect application traces, host and interface metrics and active probes at one-second resolution in the lab.
- Maintain a unified topology graph (services, hosts, routers, interfaces, links).
- Attribute each incident to a layer: application, database, DNS, or network. CPU saturation on an application host counts as application.
- Rank the top-3 suspected components with confidence and an evidence trail.
- Report uptime, MTTR, trend charts and downloadable SLA reports from the same data.
- Evaluate with at least 20 injected faults: top-1 and top-3 accuracy, detection time, false positives.
- Compare the rule-based engine with the AI Analysis Service on the same fault runs (accuracy, consistency across repeats, invalid answers, latency).
- Demonstrate why one-second telemetry catches short bursts that five-minute polling misses.

### Expected contributions

- A method that separates time spent outside the database (network, driver and protocol) from database execution time, using the client span and a database-side time whose source and status are always recorded, and that attributes the outside-database part to specific links using per-hop network probes.
- A topology-aware scoring method that is explainable (no black-box model required).
- A reproducible lab and fault catalogue with ground-truth logging.
- A measured evaluation against a manual baseline.
- A controlled comparison between a rule-based engine and an AI analysis service that receive identical evidence.

## 5. Scope and Phases

### Phase 1 (weeks 1-6, before Jan 1, 2027)

- One `docker compose up` that starts the lab and the platform.
- A lab with 3 routers, client, checkout, database and dns, link capacities shaped with tc, and a labcheck script that validates the lab against topology.yaml.
- Prometheus scraping every second a filtered set: router interface counters, qdisc drops, per-container CPU and memory (cAdvisor), ping probes per hop; everything else every 15 seconds. Retention is 7 days.
- The demo app (checkout API with PostgreSQL) sending spans to the OTel Collector and Tempo. The back-end reads Tempo and returns one trace record per checkout-to-database call with client_ms, server_ms, server_ms_source, server_ms_status and outside_db_ms. outside_db_ms is derived (client_ms minus server_ms), is reported only when server_ms is measured, and is not a direct network measurement.
- The topology in PostgreSQL, seeded from topology.yaml, and a path query: checkout to database returns L5, L2, L3, L6.
- The back-end returns per-direction utilisation, loss and latency for every link (L2 and L3 verified under load) from Prometheus, and a live health status per link and node for the topology map.
- OpenAPI v1.0 (Phase 1 subset) frozen. A React UI with a topology map running on the real backend, with a fixed-user login stub.
- A protected repo with green CI. One manual netem fault run and one congestion run visible in Grafana.
- Phase 2 AI contracts prepared: evidence-bundle and output JSON schemas, and the scenario catalogue with ground-truth format.

### Phase 2 (weeks 7-16)

- Incident lifecycle, uptime, MTTR and automated SLA reports.
- The rule-based engine (detection, layer attribution, path, scoring, explanation) for 8 fault types.
- Real JWT login with admin and viewer roles.
- An automated fault runner and at least 20 evaluation runs.
- The AI Analysis Service and the rules-versus-AI comparison.
- Incident view, trend charts, report export.

### Out of scope

Training custom ML or deep-learning models; multi-service demo applications; multi-tenancy; full SIEM or security detection; billing and cost optimisation; multi-vendor device support; production-grade high availability; GraphQL; a separate time-series database for metric history.

### Stretch goals (only after week 12)

Fan-out anomaly (one host suddenly talks to many hosts); automatic restart script on container failure (separate from RCA); automatic topology discovery; one real cloud free-tier node.

## 6. System Architecture

```
 Lab network (Docker)                         Application under test
 client --L7-- R1 --L2-- R2 --L5-- checkout   client -> checkout (ASP.NET Core API)
               |                                        -> database (PostgreSQL)
               +--L3-- R3 --L6-- database               | OpenTelemetry spans
               |                                        v
               L4                              OTel Collector --> Tempo (traces)
               |
               dns (dnsmasq)

 node_exporter, qdisc collector, cAdvisor, blackbox probes, postgres_exporter
 (1 s scrape for a filtered set)
        v
 Prometheus -----> Grafana (raw dashboards)
     |
     |  read on demand, no history copy      Tempo
     +------------------+----------------------+
                        v
 BACK-END (ASP.NET Core, REST + OpenAPI)
  - Prometheus reader, Tempo trace reader
  - topology + path query (PostgreSQL, recursive SQL)
  - incidents, uptime, SLA (Phase 2)
  - PathLens engine, rule-based (Phase 2)
  - evidence builder -> analyzer interface (rules | AI)
        v
 AI ANALYSIS SERVICE (Phase 2, separate container)
  evidence bundle in -> ranked suspects + explanation out
        v
 FRONT-END (React): topology map, link metrics, traces,
 incident view, uptime/MTTR, SLA export (Phase 2)
```

Prometheus, Grafana, the Collector, Tempo and the PathLens back-end run on a separate management network and are not part of the topology graph.

|Component|Responsibility|
|---|---|
|Collectors and probes|Expose interface counters, qdisc drops, CPU, memory, container state, ping/DNS/HTTP results, PostgreSQL statistics|
|Prometheus|Scrapes and stores metrics; source of truth for network and host time series|
|OTel Collector and Tempo|Receive application spans and store traces; the back-end reads them on demand|
|Topology service|PostgreSQL tables seeded from topology.yaml plus a recursive SQL function that answers which components lie on the path between A and B|
|Entity resolution|Maps hostname, IP and container name to one canonical id (for example R1:eth1) through an alias table|
|Incident service|Phase 2. Opens, updates and closes incidents; feeds uptime, MTTR and SLA|
|PathLens engine|Phase 2. Rule-based layer attribution, candidate scoring, explanation (MVP and baseline)|
|Evidence builder|Phase 2. Turns an incident into a compact structured evidence bundle|
|AI Analysis Service|Phase 2. Receives the evidence bundle and returns ranked suspects and an explanation|
|API and UI|REST API with OpenAPI contract; React dashboards and reports|

## 7. Technology Stack, Tools and Alternatives

|Layer|Primary choice|Alternatives|Reason|
|---|---|---|---|
|Network lab|Docker + Compose on Linux|Containerlab, GNS3, EVE-NG|Real kernel traffic, free, light, scriptable|
|Routers|Linux containers with IP forwarding and static routes|FRRouting, vendor images|Behaviour matters, not brand|
|Fault injection|tc netem, tc tbf, iperf3, stress-ng, ip link set down|Pumba, Chaos Mesh|Native, precise, repeatable|
|Exporters|node_exporter, qdisc collector, cAdvisor, blackbox_exporter, postgres_exporter|snmp_exporter, Telegraf|Standard and well documented|
|Metrics store|Prometheus. 1 s scrape for a filtered set, 15 s for the rest. History stays in Prometheus with 7-day retention, reviewed after disk-growth measurement|VictoriaMetrics, InfluxDB|One source of truth, nothing to sync|
|Traces|OpenTelemetry Collector + Grafana Tempo, read through the Tempo HTTP API (Jaeger as fallback)|Custom trace receiver|Standard components, no custom ingest endpoint|
|Demo application|One ASP.NET Core API (checkout) with PostgreSQL, instrumented with OpenTelemetry|OpenTelemetry Demo app (too large)|Produces the client spans for the traced paths|
|Back-end|ASP.NET Core (C#), EF Core with Npgsql, REST + OpenAPI|Node.js, FastAPI|Decided; the back-end lead's stack|
|Databases|PostgreSQL for the platform (topology in Phase 1; users and incidents are added in Phase 2) and a separate PostgreSQL for the demo app (same major version, 15 or later)|SQL Server, TimescaleDB, Neo4j|Light on RAM, no licence, recursive SQL is enough for a small graph|
|Helper scripts|Python and SQL: synthetic span generator, topology seed script, lab scripts|C#|Used for helper tooling only, never as a runtime service|
|Front-end|React, Cytoscape.js for topology, Prism mock server, Schemathesis or Newman contract tests|Vue|Charts plus an interactive graph, and parallel work against a contract|
|Dashboards|Grafana (as code) for raw metrics|Kibana|Lets the network team inspect data directly|
|Alerting and scripts|Alertmanager + webhook to shell/Python scripts (optional)|Zabbix actions|Notification or restart, not core|
|DevOps|Git monorepo, GitHub Actions, Docker Compose|GitLab CI|Already in the team plan|
|Security|Fixed-user login stub in Phase 1; JWT and roles (admin, viewer) in Phase 2|OAuth provider|Enough for a graduation scope|
|AI analysis (Phase 2)|A separate service that calls a pre-trained LLM with a structured evidence bundle and a fixed output schema (hosted free tier or local open model, to be decided)|A trained ML classifier|No training data needed; 20 fault runs are too few to train a model|

### 7.1 Database-side time (server_ms)

PostgreSQL emits no native server spans, and pg_stat_statements is aggregate-only.

The source of server_ms is decided by a timeboxed spike (BE-3) and never blocks the rest of Phase 1.

- **B (primary, measured).** The checkout app prefixes every SQL statement with a comment carrying trace_id and span_id. PostgreSQL 15 or later writes a JSON log with log_min_duration_statement set to 0, and the back-end reads it from a read-only volume. B is enabled only if, over an isolated run of 100 calls: at least 95% of database spans are matched and pass the timing-boundary checks; logging adds at most 10% to median client_ms; log rotation keeps at least 60 minutes within the agreed disk budget; reading 60 minutes of log takes at most 1 second; and the mean of B is within 20% of the pg_stat_statements mean for the same run.
- **C (fallback, estimated).** client_ms minus the sum of the latest per-hop probe round-trip times along the path.
- **pg_stat_statements** is aggregate-only, so it is never used as a per-call value. It only validates B (mean against mean over the same 100 calls) and, in Phase 2, serves as a window-level database statistic.

Every trace record carries server_ms_source (pg_log or estimated) and server_ms_status (measured, estimated, unmatched, ambiguous, out_of_bounds, source_unavailable). server_ms is accepted as measured only when the statement is uniquely matched to its span, its server interval lies inside the client span, and 0 < server_ms ≤ client_ms. outside_db_ms is reported only for measured values. Accuracy is reported per source and status.

## 8. How the Network Team Builds the Lab

### 8.1 Platform options compared

|Option|Real traffic|Exportable metrics|Fault injection|Verdict|
|---|---|---|---|---|
|Docker + Linux|Yes (kernel)|Yes (/proc, exporters)|Native tc netem|**Recommended**; light, 8 GB RAM is workable|
|Containerlab|Yes|Yes|tc netem|Good alternative; adds topology files|
|GNS3 / EVE-NG|Yes, with images|Via SNMP/CLI or Linux nodes|Partial|Heavy; only if vendor images are legally available|
|Cisco Packet Tracer|No (simulation)|No external export|No|Diagrams and teaching only|

**Why Packet Tracer is not the data source.** It simulates devices inside its own program: packets are calculated, not forwarded by a real network stack, and live counters cannot be read by an external system. Metrics from it would be hand-made, which would make the accuracy evaluation meaningless. It stays useful for drawing the topology and teaching.

### 8.2 Reference topology

The topology is defined in `topology.yaml` (topology v6). The file reflects the built lab, is fixed, and is the single source of truth for entity names.

```
 client --L7-- R1 --L2-- R2 --L5-- checkout
               |
               +--L3-- R3 --L6-- database
               |
               L4
               |
               dns (dnsmasq)
```

|Link|Between|Capacity|Subnet|
|---|---|---|---|
|L2|R1 - R2|10 Mbit|10.0.2.0/24|
|L3|R1 - R3|10 Mbit|10.0.3.0/24|
|L4|R1 - dns|100 Mbit|10.0.4.0/24|
|L5|R2 - checkout|100 Mbit|10.0.5.0/24|
|L6|R3 - database|100 Mbit|10.0.6.0/24|
|L7|R1 - client|100 Mbit|10.0.7.0/24|

- **Monitored paths.** client to checkout crosses L7, L2, L5 (R1, R2). checkout to database crosses L5, L2, L3, L6 (R2, R1, R3). checkout to dns crosses L5, L2, L4 (R2, R1). Only checkout to database produces trace records; the other paths are observed through link metrics and probes.
- **Traced services.** Only checkout and database appear in traces. The client generates load and the uptime probe and is not traced.
- **Naming.** Link LN uses subnet 10.0.N.0/24. Gaps in the link numbering (no L1, no L8) are intentional. Interface names are those recorded in topology.yaml (R1 uses eth0 to eth3) and are verified by the lab-check script.
- **Capacity rule.** capacity_mbps in the file must equal the rate applied with tc tbf on both ends of the link when the lab starts.

### 8.3 Build steps

- **Day-one check.** Run three containers (client, R1, R2), enable IP forwarding on R1, confirm a ping from client to R2 crosses R1, then add tc netem loss 5% on R1 and confirm the ping loses packets. If the kernel lacks netem (possible with WSL2), switch to a Linux VM. Record the machine's RAM at the same time.
- Define each link as its own Docker network so every hop is a real forwarding step. Fix static routes and pin interface names.
- Limit link speed with tc tbf on both ends: L2 and L3 to 10 Mbit, the others to 100 Mbit, so utilisation of L2 and L3 can genuinely reach 95%.
- Deploy Prometheus, node_exporter on the routers, a qdisc collector, cAdvisor and blackbox probes. Scrape a filtered set at 1 s (router interface counters, qdisc drops, per-container CPU and memory, probe results) and everything else at 15 s. Measure disk growth per day.
- Run the checkout API and PostgreSQL in the lab, with environment variables for the database address and the Collector URL. The database address is the lab IP 10.0.6.10, so database traffic crosses R2, R1 and R3.
- Write the lab-check script, which validates interface names, IPs and paths against topology.yaml and prints pass or fail.
- Phase 1 ends with one manual netem fault run and one congestion run captured in Grafana. In Phase 2 the fault runner and the ground-truth log replace the manual runs.
- Pin versions, commit the Compose files and document one-command start-up.

### 8.4 Fault catalogue (ground truth for evaluation)

|#|Fault|How it is injected|Expected root cause|
|---|---|---|---|
|1|Packet loss on a link|tc netem loss 5% on R1 egress toward R2 or R3|Link L2 or L3|
|2|High latency on a link|tc netem delay 200 ms|Same link|
|3|Link congestion|iperf3 saturates a 10 Mbit link (L2 or L3)|Utilisation of that link|
|4|Link down|ip link set down|The downed link|
|5|DNS slow or failing|Delay or stop the DNS container|DNS|
|6|Database overload|Heavy queries or stress-ng on the database host|Database host (not network)|
|7|CPU saturation on app host|stress-ng on the checkout host|Checkout host CPU (not network)|
|8|Microburst|1 to 2 second iperf3 bursts on L2 or L3|Link, visible only at 1 s sampling|

Ground truth records the injected target (an interface ID such as R1:eth1 for network faults, a node ID otherwise) and, for network faults, the link derived from it (for example L3); network faults are scored at link level. Congestion and microburst faults target L2 and L3 only, because they are the only links shaped to 10 Mbit. Faults 6 and 7 are deliberate **negative cases**: the system must not blame the network for everything. Every run appends to fault_log.json (start time, fault type, layer, target, target link for network faults, end time). The engine never reads this file at run time; only the evaluation script does.

---

## Change log

**v2.1 (Dec 1, 2026)**: synchronized with the Phase 1 Technical Baseline v1.1. These edits are applied in the Project copy. The team master in the repository is not yet updated.

- **P-01:** §5 Phase 1, scrape set and retention.
- **P-02:** §5 Phase 1, trace record fields.
- **P-03:** §5 Phase 1, link metrics and topology health.
- **P-04:** §4 Objectives, layers.
- **P-05:** §4 Expected contributions, outside-DB time.
- **P-06:** §7, Exporters row: added cAdvisor.
- **P-07:** §7, Metrics store row: retention.
- **P-08:** §7, Databases row.
- **P-09:** §7.1, server_ms source rule.
- **P-10:** §8.2, first sentence: topology v6, fixed.
- **P-11:** §8.2, Monitored paths.
- **P-12:** §8.2, Naming.
- **P-13:** §8.3, Prometheus / cAdvisor.
- **P-14:** §8.3, database address 10.0.6.10.
- **P-15:** §8.4, ground-truth fields.
- **Consistency:**
  - Added cAdvisor to the §6 diagram exporter line (follows P-06).
  - Formatting cleanup only: removed PDF-conversion artifacts (split words, split code blocks, highlight tags) and rebuilt the §6 and §8.2 diagrams as single blocks. No other wording changes.
