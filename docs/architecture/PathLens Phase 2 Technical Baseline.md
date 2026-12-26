# PathLens — Phase 2 Technical Baseline

**Version 1.0 · Dec 15, 2026 · Owner: Omar · Approved by Omar on Dec 15; items marked [Pending] are still open**

This is the technical reference for Phase 2. It says how the Phase 2 parts are built and why. It **adds to** the Phase 1 Technical Baseline v1.2; everything there stays true unless §2 of this document names a change.

- **Tasks and owners:** PathLens Phase 2 Execution Plan.
- **API contract:** `/contracts/openapi.yaml`, version 1.1 (D-085).
- **AI contracts:** `/contracts/ai/` (AI-1, AI-3).
- **Implementation rules:** Backend Implementation Guidelines, Phase 2 addendum.

**Labels.** [Confirmed] = in the Proposal, Topology.yaml, Metrics.md, the Phase 1 documents, the repository (`main`, Dec 15) or a decision Omar gave on Dec 15. [Assumption] = our working choice until the team checks it. [Pending] = waits for a decision or a lab check. **General knowledge** = a .NET, Prometheus, Tempo or blackbox fact from outside our files: check it against the official docs of the installed version (marked **Check:**, as in the Guidelines).

To change a decision, open an issue. The back-end lead decides and records it in `/docs/decisions.md`.

---

## 1. Phase 2 in one page

**Goal** [Confirmed, Proposal §4, §5]. Every problem the lab produces becomes an incident. PathLens attributes it to a layer, ranks the top-3 suspect components with evidence, and an AI service answers the same question from the same evidence. Both are scored against ground truth on ≥ 20 injected faults, and against a simple comparison (D-086). Uptime, MTTR and SLA reports come from the same data.

**What the demo shows** [Assumption, built from Proposal §4 Objectives]
1. The lab runs under load. The fault runner injects 200 ms delay on L3.
2. Within seconds an incident opens for `checkout` (symptom `slow`).
3. The rule engine answers: layer `network`, rank 1 `L3`, with the evidence: L3 probe RTT up, `outside_db_ms` up, `server_ms` flat.
4. The AI service answers from the same bundle; both answers are shown side by side.
5. The fault is undone; the incident closes; MTTR and the SLA report update.
6. The evaluation table: top-1 / top-3 / layer accuracy, detection time, false positives, for rules, AI and a simple comparison (D-086).
7. The microburst run: visible at 1 s, invisible at 5 min.

**Architecture (Phase 2 parts in bold)** [Confirmed shape, Proposal §6; AI direction Omar, Dec 15]

```
Lab (unchanged) ──► Prometheus (+ HTTP uptime probe, DNS probe)      Tempo
                          │                                             │
                          ▼                                             ▼
                 PathLens back-end (ASP.NET Core)
                   ├─ Phase 1 readers and endpoints (unchanged)
                   ├─ **Detector** (background loop) ─► **Incident service**
                   ├─ **Evidence builder** ─► evidence bundle (contracts/ai)
                   ├─ **Rule engine** (pure, in-process) ─► analysis result
                   ├─ **AI client** ──── bundle ────► **AI Analysis Service** (Python, own container)
                   │                 ◄─── result ────
                   ├─ **Uptime / MTTR / SLA** (+ daily SLA job)
                   └─ **JWT auth**
                          │
                 Platform PostgreSQL: topology (Phase 1) + **users, incidents, bundles, results, sla_daily**
                          ▲
                 React UI: + incident view, uptime/MTTR/SLA pages, trends, export

 Outside the platform (helper scripts, not services):
   **fault runner** ─► fault_log.json ─► **evaluation script** ◄─ stored bundles and results (rules, ai, manual)
```

**Principles**
1. Phase 1 principles 2 to 6 stay (metrics in Prometheus, traces in Tempo, aliases, names in config, missing = `null` with a status, measured vs estimated labelled) [Confirmed, Phase 1 Baseline §2].
2. **Analyzers see only the evidence bundle.** The rule engine and the AI service get the same bundle and return the same result shape. Neither reads Prometheus, Tempo, the database, the catalogue or `fault_log.json` [Confirmed, Proposal §4 Expected contributions, `contracts/ai/README.md`; Omar, Dec 15].
3. **The engine is deterministic and explainable.** Same bundle, same result. Every suspect cites bundle values by JSON Pointer [Confirmed pointers, `analysis-result.schema.json`; determinism Assumption].
4. **Detection is separate from diagnosis.** The detector decides *that* something is wrong for a service; the engine decides *where* [Assumption].
5. **Every answer is kept**, including invalid AI answers, because "invalid answers" is a measured result [Confirmed metric, Proposal §4].
6. **Ground truth never reaches the platform.** Only the evaluation script reads `fault_log.json` [Confirmed, Proposal §8.4].

---

## 2. What changes from Phase 1

| # | Phase 1 rule | Phase 2 | Basis |
|---|---|---|---|
| 1 | Back-end writes nothing except the topology seed (Baseline §2, principle 1) | Back-end writes `users`, `incidents`, bundles, results, `sla_daily`. Topology tables stay read-only | [Confirmed] Proposal §7 ("users and incidents are added in Phase 2"); write scope [Assumption] |
| 2 | EF Core database-first and **read-only** (Baseline §4.6) | Still database-first (scaffold from SQL scripts, no migrations); writes allowed only on the Phase 2 tables | [Assumption], decision needed |
| 3 | No background jobs (Guidelines §7) | Four background loops: detector, evidence with rules, AI (D-082), daily SLA job | [Assumption] |
| 4 | Python is never a runtime service (Execution Plan Phase 1 §3) | The AI Analysis Service is a Python runtime service | [Confirmed] Omar, Dec 15. Record as a decision |
| 5 | Login stub; no endpoint checks tokens (Baseline §4.4) | JWT; every `/api/*` route except health and login needs a token | [Confirmed] Proposal §7 table "Security" |
| 6 | DNS not on the request path; checkout uses `10.0.6.10` (Baseline §4.5) | checkout resolves the database by name through `dns`, and DB traffic must still cross R2, R1, R3 | [Confirmed need] AI-3 open point 3; the method: D-064 (NW-11) |
| 7 | 1 s scrape for the filtered set; everything else 15 s (Proposal §5) | The HTTP uptime probe joins the 1 s set, because detection depends on it | [Assumption]; extends the Proposal's filtered set, decision needed |
| 8 | x-phase2 operations return 501 (D-040) | Implemented per contract v1.1 | [Confirmed] Proposal §5 |
| 9 | No CPU limits on lab containers | `cpus` limit on `checkout` and `database` | [Confirmed need] AI-3 open point 4; 0.5 each, D-065 (NW-12) |

---

## 3. New lab signals

| Signal | Source | Use | Status |
|---|---|---|---|
| HTTP uptime probe from `client` to `checkout` | blackbox HTTP probe, job `uptime_checkout` (Metrics.md R2 `uptime_pct`) | Uptime, SLA, detection, bundle `service_probes.http_uptime` | [Confirmed] defined in Metrics.md R2 and the bundle schema; **not deployed** in `lab/prometheus.yml` (Dec 15). NW-10 |
| Probe target | `GET /products` on `10.0.5.10:8080` | It touches the database, so uptime covers the whole call chain | [Assumption]; `/health` is not traced and is not used |
| DNS probe | blackbox DNS probe, job `dns_lookup`, `probe_dns_duration_seconds{phase="request"}` (Metrics.md R2 `dns_lookup_s`) | Bundle `service_probes.dns`; Fault 5 | Deployed (NW-11, D-064). `probe_dns_lookup_time_seconds`, named here before, is not the answer time (V23) |
| HTTP status of a failed probe | **General knowledge:** blackbox exports `probe_http_status_code` (0 when no response) | Tells `errors` (5xx) from `unavailable` (no response) | **Check:** V22 |

---

## 4. Decisions

### 4.1 Data model (platform PostgreSQL)

New numbered plain-SQL scripts after `003_topology_path.sql` [Confirmed pattern, Phase 1 Baseline §4.1; file numbers Assumption]. Entities are scaffolded again; no EF migrations.

| Table | Columns | Constraints |
|---|---|---|
| `app_user` | `username`, `password_hash`, `role`, `created_at` | PK `username`; `role` in (admin, viewer) |
| `incident` | `incident_id`, `affected_service`, `symptom_kind`, `symptom_description`, `status`, `opened_at`, `resolved_at`, `detector`, `detector_version` | PK; FK `affected_service` → `service.name`; `status` in (open, resolved); `symptom_kind` in (slow, errors, unavailable); `resolved_at` null while open, > `opened_at` when set; at most one open incident per service |
| `evidence_bundle` | `bundle_id`, `incident_id`, `created_at`, `body` (jsonb) | PK `bundle_id`; FK incident, one bundle per incident; `body` is the bundle as built (jsonb keeps the content, not the exact spacing or key order) |
| `analysis` | `analysis_id`, `incident_id`, `bundle_id`, `analyzer_kind`, `analyzer_name`, `analyzer_version`, `model`, `valid`, `errors` (jsonb), `raw_output`, `status`, `layer`, `duration_ms`, `produced_at`, `stored_at`, `body` (jsonb) | PK; FKs; `analyzer_kind` in (rules, ai, manual); `body` null when the answer could not be parsed; the raw text is then kept in `raw_output` (API field `raw_output`, contract v1.1) |
| `sla_daily` | `day` (UTC date), `service`, `uptime_pct`, `uptime_status`, `probe_samples`, `incidents_opened`, `incidents_resolved`, `mttr_s`, `computed_at` | PK (`day`, `service`) |

- `app_user`, not `users`: `user` is reserved in PostgreSQL (**general knowledge**). [Assumption] The Proposal says "users"; the name is cosmetic.
- **Why `sla_daily` exists** [Assumption]: Prometheus keeps 7 days (Phase 1 Baseline §4.3), so a monthly SLA cannot be read from Prometheus. One row per day per service is a report, not a copy of metrics, so Phase 1 principle 2 still holds. A day without probe samples (lab off) has `uptime_status = no_data` and `uptime_pct = null`, never 0 (principle 5).
- Bundles and results are stored because Tempo keeps 24 h of blocks (D-044) [Confirmed], so a bundle cannot be rebuilt later.

### 4.2 Detection

Symptom-based, per service. The only monitored service in v6 is `checkout` [Confirmed, Proposal §8.2 "Traced services": only checkout and database appear in traces; client is a load generator]. [Assumption] unless marked.

**Signals** (all from Prometheus, so detection is cheap and works when no request reaches checkout):

| Symptom (`symptom.kind`, bundle schema) | Rule |
|---|---|
| `unavailable` | Every HTTP uptime probe in the window failed with no HTTP response |
| `errors` | Share of failed probes in the window ≥ `ErrorsPct`, when not every probe was without an answer |
| `slow` | Mean duration of the answered probes in the window ≥ `SlowMs` |

- **Why the probe and not traces:** when L2 is down no request reaches checkout, so there are no traces at all; the probe still reports it. Tempo search every few seconds would also be heavy. Traces go into the bundle (`db_calls`), not into detection.
- **Loop:** every `IntervalSeconds`, evaluate the window `WindowSeconds`.
- **Open:** a symptom is true in `OpenAfter` consecutive evaluations, and no incident is open for that service. The worst symptom wins (`unavailable` > `errors` > `slow`). An open incident can get worse until its bundle is stored (D-072).
- **Resolve:** no symptom for `HoldSeconds`. `resolved_at` = the time of the last evaluation that still had the symptom.
- **Static thresholds first.** `SlowMs` and `ErrorsPct` come from a calibration run: the lab under the normal 5 req/s load for 30 minutes, no faults (task BE-9). Addition A1 replaces them with dynamic baselines and is compared on the same runs.
- **Values** [Decided, BE-9, D-070]: `IntervalSeconds` 5, `WindowSeconds` 15, `OpenAfter` 2, `HoldSeconds` 60, `SlowMs` 15, `ErrorsPct` 10. From the calibration run on the CI lab; repeat it on the demo host (`detection-calibration.py`).
- **Replay** [Assumption]: the detector can run over a past time range (Prometheus keeps 7 days), so a new threshold or A1 is scored on the same runs without injecting them again.
- **Known risk:** a 2 s microburst may not raise the mean of a 15 s window (Fault 8). Measured in Stage 3; if it fails, the window or a `max` rule changes in BE-9.

### 4.3 Analysis flow

1. An incident opens.
2. After `Analysis:DelaySeconds` [Pending; proposal 60 s, inside the 60 to 90 s fault durations of the catalogue], or when the incident resolves if that is earlier, the evidence builder builds one bundle and stores it.
3. The analyzers in `Analysis:AutoAnalyzers` run on it (default `rules` and `ai`) and every result is stored. The AI runs in its own loop, so it never delays the bundle of the next incident; without an answer it is asked again after 1, 2 and 4 minutes (D-082).
4. `POST /api/analysis` (admin) re-runs an analyzer on the stored bundle of an incident.

- AI failures never block the incident or the rule result.
- Manual-baseline answers are not entered through the API; they are files scored by the evaluation script (Execution Plan §4) [Assumption].

### 4.4 Evidence builder

Builds a bundle that passes `scripts/ai_contracts.py bundle` [Confirmed tool, AI-1 README].

**Windows** [shape Confirmed from the AI-1 example: 5 min baseline ending 30 s before the incident window; values Assumption]:
- `incident` = [`opened_at` − `WindowSeconds`, build time]
- `baseline` = 300 s, ending 30 s before the incident window starts. When an earlier incident is that close, it covers only the time without one: shorter (at least 30 s), or before that incident (D-093)

**Sources per section**

| Section | Source | Notes |
|---|---|---|
| `paths` | Phase 1 `PathService`: client → checkout, checkout → database | [Confirmed] schema description |
| `candidates` | Every link and node on those paths, plus the hosts of the other services (dns) with their layer | [Confirmed] schema description and example |
| `links[]` | Prometheus: per-direction `util_pct`, a-end and reverse probes `loss_pct`, `latency_ms`, `qdisc_drops_per_s`; health at build time from `/api/topology/health` logic | Signal = baseline mean, incident mean, incident max |
| `nodes[]` | cAdvisor `cpu_pct`, `mem_bytes`, `container_up`; reachability from Phase 1 node health | `mem_bytes` needs V3 |
| `service_probes` | HTTP uptime probe; DNS probe | DNS `not_available` until NW-11 |
| `db_calls` | Phase 1 trace records in each window | `outside_db_ms` only for `measured` (B is active, D-036) |
| `data_quality` | Every value whose status is not `ok` | never read silence as health |

- **Signal values** come from instant queries at the window end with `avg_over_time` / `max_over_time` over the window (**general knowledge**, PromQL; **Check** on Prometheus 3.13.5).
- **Volume risk** [Assumption]: about 5 req/s × 2 DB calls × ~7 min ≈ 4,000 trace records per bundle. Build time is measured (V26); if it is too slow, `db_calls` uses a sample and says so in `data_quality.notes`.

### 4.5 Rule engine

A pure Domain function: bundle in, result out. No I/O. Weights and thresholds in `config/rules.json`; the file's version is `analyzer.version`. [Assumption] for the whole section; every number is [Pending] until calibrated on the Stage 2 runs.

**Step 1: findings.** For each candidate, compare `current`/`max` with `baseline` and fixed thresholds:

| Candidate | Finding | Threshold source |
|---|---|---|
| link | loss: `loss_pct` current > 0 (warning) or ≥ 5 (critical) | Phase 1 map thresholds [Confirmed, Baseline §4.3] |
| link | latency: `latency_ms` current − baseline ≥ `LatencyDeltaMs` and ≥ `LatencyDeltaRatio` × baseline | 5 ms and 0.5, D-089 |
| link | utilisation: `util_pct` max ≥ 80 / 95 | Phase 1 map thresholds [Confirmed] |
| link | queue drops: `qdisc_drops_per_s` max > 0 | [Assumption] |
| link | down: a-end probe loss 100 % for the window (`probe_failed`) | [Confirmed reason name, `HealthReason`] |
| node | CPU: `cpu_pct` current − baseline ≥ `CpuDeltaPct` (relative to the NW-12 limit) | [Pending] |
| node | down: `container_up` current < 1, or `unreachable` | [Assumption] |
| database | DB time: `db_calls.server_ms` p95 current ÷ baseline ≥ `ServerMsRatio`, and the calls did not lose more time outside the database | [Pending]; the second part D-089 |
| dns | DNS: `service_probes.dns` success < 100 or `lookup_ms` delta ≥ `DnsDeltaMs` | [Pending] |

**Step 2: layer rules** (from the DB-call split, the PathLens method of Proposal §4 Expected contributions):
- `server_ms` up and `outside_db_ms` flat → favour `database`.
- `outside_db_ms` up and a link on the checkout → database path has a finding → favour that link (`network`).
- `outside_db_ms` up, **no link finding**, checkout CPU finding → `application`. This is the Fault 7 rule: checkout's own driver work is inside `outside_db_ms` [Confirmed problem, AI-3 README].
- `outside_db_ms` up, **no link finding**, database CPU finding → `database`. In the lab, Fault 6 raises `outside_db_ms` (p95 1 → 192 ms) and hardly `server_ms` (0.4 → 1.1 ms): a call waits for a CPU-starved database before PostgreSQL starts to count [Confirmed, D-074].
- HTTP probe slow or failing, DB calls normal, a link on client → checkout (L7, L2, L5) has a finding → that link.
- DNS finding and links on the call paths normal → `dns`. If the link to the dns host is down, loses packets or is slow → that link. If no ping over that link was measured and the dns container runs, the evidence fits both: link and `dns` get the same score, so the same confidence [Confirmed, D-089; before that D-074].
- **Negative cases** (Faults 6, 7): a network suspect needs a network finding; a slow service alone never blames the network.

**Step 3: score and rank.** Score = Σ weight × min(deviation ÷ threshold, cap) over the candidate's findings, × the layer factor from step 2. On-path candidates before off-path ones on ties. Routers are suspects only with a node finding (down or unreachable); otherwise network faults are blamed on links, which is how they are scored [Confirmed, Proposal §8.4].

**Step 4: confidence.** Score ÷ sum of all positive scores, rounded to 2 decimals; non-increasing by rank [Confirmed rule, `analysis-result.schema.json`]. `layer.value` = layer of rank 1.

**Step 5: refuse.** `insufficient_evidence` when no candidate has a positive score [Confirmed status, schema]. Missing link probes alone are no reason to refuse; the summary then says that they are missing (D-089).

**Step 6: explain.** One sentence per finding from fixed templates ("RTT on L3 rose from 0.4 ms to 200.6 ms"), each with its pointer; `summary` names the layer and rank 1.

**Test:** the engine run on `contracts/ai/examples/evidence-bundle.l3-delay.json` gives rank 1 `L3`, layer `network`, like `analysis-result.l3-delay.rules.json` [Confirmed example files].

### 4.6 AI Analysis Service

| Topic | Decision | Basis |
|---|---|---|
| Form | Separate container, Python, owned by Raghad | [Confirmed] Omar, Dec 15 |
| Direction | The back-end sends the bundle; the service never reads any other source | [Confirmed] Omar, Dec 15 |
| Model | GPT, Gemini, Llama or other; hosted or local | [Pending] AI-2; Proposal §7 |
| Internal API | `POST /v1/analyze` (bundle in, result out), `GET /health`. Only the back-end calls it, on the management network; not in the public contract | [Assumption]; shape [Pending] BE-10 / AI-4 |
| Output check | The service validates its answer with the same rules as `scripts/ai_contracts.py result` (jsonschema 4.26.0) | [Confirmed] tool and version, AI-1 README; reuse [Assumption] |
| Invalid answer | Returned as an invalid answer (raw text and errors), not retried and not repaired, so "invalid answers" is measured honestly. The back-end stores it with `valid = false` | [Assumption] |
| Retries | Inside one call: one retry on connection failure to the model provider only (same rule as Phase 1 HTTP clients). Automatic runs: asked again after 1, 2 and 4 minutes when there was no answer | [Assumption], Phase 1 Baseline §4.3; D-082 |
| Timeout | Back-end → AI service `AiService:TimeoutSeconds` | [Pending]; proposal 60 s |
| Repeatability | Lowest-randomness setting the chosen model offers; prompt and model version stored in `analyzer.version` / `analyzer.model` | [Assumption]; **Check** the model's docs |
| Secrets | API key from environment only; never in the repo | [Confirmed rule] Phase 1 Baseline §4.6 |
| Evaluation | Runs on stored bundles, so a model outage does not cost a fault run | [Assumption] |

### 4.7 Uptime, MTTR, SLA

| Value | Definition | Basis |
|---|---|---|
| Uptime | `avg_over_time(probe_success{job="uptime_checkout"}[range]) × 100` | [Confirmed] Metrics.md R2, Phase 1 Baseline §4.7 |
| MTTR | Mean of `resolved_at − opened_at` over incidents resolved in the range | [Confirmed] Phase 1 Baseline §4.7 |
| SLA target | A percent of uptime over the days of the report | 99.5 % (D-083); set with `SLA_TARGET_PCT` (D-075) |
| SLA report | Per day from `sla_daily`; a period report adds up its days (uptime weighted by probe samples) | [Assumption] |
| Daily job | 5 minutes after each UTC day ends, compute that day's row; fill every day missed since the last row. Days outside the 7-day retention get `no_data` for uptime | [Confirmed] D-075 |
| Export | CSV first; other formats [Pending] | D-075 |

- `GET /api/uptime` reads Prometheus directly, so its range is at most 7 days. Longer periods use SLA reports.
- Note: in the lab, incidents come from injected faults that are undone after 60 to 90 s, so MTTR mostly measures fault duration plus detection and hold time [Assumption, observation for the write-up].

### 4.8 Authentication

| Topic | Decision | Basis |
|---|---|---|
| Method | JWT bearer tokens, roles `admin` and `viewer` | [Confirmed] Proposal §7 |
| Login | `POST /api/auth/login`, same response shape as Phase 1; `token_type` becomes `bearer` | [Confirmed] OpenAPI v1.0 login description |
| Token in the browser | `login` also sets the token as the cookie `pathlens_token`: HttpOnly, SameSite=Strict, `Path=/api`, same lifetime, Secure on https. The back-end reads the token from the `Authorization` header, else from this cookie. `POST /api/auth/logout` (204) deletes it | [Confirmed] Omar, Dec 23 (D-078) |
| Users | Created at start-up from environment variables when `app_user` is empty (one admin, one viewer). No user-management endpoints in Phase 2 | [Assumption], keeps scope small |
| Passwords | Stored hashed with a standard ASP.NET Core password hasher | **General knowledge, Check** which class in .NET 10 |
| Signing | Symmetric key from environment; issuer, audience and lifetime from config | [Assumption]; lifetime 8 hours [Confirmed] Omar, Dec 23 (D-077) |
| Access | Anonymous: `/healthz` (liveness, no data), `/api/auth/login`, `/api/auth/logout`. Viewer: every GET, also `/api/health`. Admin: every GET and `POST /api/analysis` | [Confirmed] Omar, Dec 24 (D-079) |
| Errors | 401 `unauthorized` (no or bad token), 403 `forbidden` (wrong role); login failure stays 401 `invalid_credentials` | New codes [Assumption], contract change |
| Library | ASP.NET Core JWT bearer authentication | **General knowledge, Check** the package for .NET 10; needs a Guidelines §5 decision |

### 4.9 Fault runner and evaluation

| Topic | Decision | Basis |
|---|---|---|
| Runner | Python helper script on the lab host; commands only from `scripts/ai_contracts.py commands`; writes `fault_log.json` in the AI-3 format directly | [Confirmed] AI-3 README "Rules", open point 1 |
| Batch | 14 scenarios × 2 repeats = 28 runs, shuffled order | [Confirmed] counts in the catalogue; order [Assumption] |
| Quiet time | `quiet_before_s` = 420 in the catalogue | [Confirmed] Omar, Dec 22 (D-069) |
| Matching | An incident belongs to a run if it opened after `start` and ≤ `end` + `match_grace_s` (60 s) | [Confirmed] AI-3 README "Scoring" |
| Per-result scores | `detection_s`, `layer_correct`, `top1`, `top3`, `valid` from `ai_contracts.py score` | [Confirmed] AI-3 README |
| Batch scores | false positives (incidents matching no run), consistency across repeats (same rank 1 in both repeats), latency (`duration_ms`) | [Confirmed] measures, Proposal §4; consistency definition [Assumption] |
| Results | Stored as files under `/docs/evaluation/` with the batch's `fault_log.json`, host name and git commit | [Assumption] |

**Why 420 s** (D-069, was 300): the baseline window starts about 300 + 30 + 15 s ≈ 345 s before `opened_at`, so with 300 s it could include the last ~40 s of the previous run or its recovery. 28 runs take about 4 hours.

### 4.10 One-second experiment

For the Fault 8 runs, read L2/L3 `util_pct` at 1 s resolution and as a 5-minute average, and report the peak each one shows [Assumption method; goal Confirmed, Proposal §4 Objectives]. A PromQL script, not a back-end feature. "Five-minute polling" is simulated from the same 1 s data, which is fair because both see the same traffic.

---

## 5. API summary (contract v1.1)

Phase 1 operations are unchanged except that they now need a token (§4.8).

| Method | Path | Purpose | Role |
|---|---|---|---|
| GET | `/api/incidents?status=&start=&end=&limit=` | Incident list | viewer |
| GET | `/api/incidents/{incident_id}` | One incident with its latest analysis per analyzer | viewer |
| GET | `/api/incidents/{incident_id}/evidence` | The stored evidence bundle | viewer |
| GET | `/api/incidents/{incident_id}/analyses` | Every stored analysis of the incident | viewer |
| POST | `/api/analysis` | Run `rules` or `ai` on an incident's bundle | admin |
| GET | `/api/uptime?service=&start=&end=` | Uptime over a range (≤ 7 days) | viewer |
| GET | `/api/mttr?service=&start=&end=` | MTTR over a range | viewer |
| GET | `/api/sla/reports?service=&from_day=&to_day=` | Daily SLA rows and the period total | viewer |
| GET | `/api/sla/reports/export?service=&from_day=&to_day=&format=csv` | Export | viewer |

**New error codes** [Assumption]

| HTTP | `code` |
|---|---|
| 401 | `unauthorized` |
| 403 | `forbidden` |
| 404 | `unknown_incident` |
| 409 | `evidence_not_ready` (incident has no bundle yet) |
| 502 / 503 / 504 | existing `upstream_*` codes, also for the AI service |

**New edge cases** [Assumption]

| # | Case | Response |
|---|---|---|
| 18 | No token, expired or bad token | 401 `unauthorized` |
| 19 | Viewer calls `POST /api/analysis` | 403 `forbidden` |
| 20 | Unknown incident | 404 `unknown_incident` |
| 21 | Analysis requested before the bundle exists | 409 `evidence_not_ready` |
| 22 | AI service unreachable / timeout / error | 503 / 504 / 502; nothing stored |
| 23 | AI answer fails the checks | 200 with `valid: false` and the errors; stored |
| 24 | Uptime range > 7 days | 400 `invalid_time_range` |
| 25 | A day with no probe samples | `uptime_pct: null`, `uptime_status: no_data` |
| 26 | MTTR with no resolved incidents | `mttr_s: null`, `incident_count: 0` |
| 27 | Prometheus down while the detector runs | no incident opened or closed in that cycle; logged; `/api/health` shows it |

---

## 6. Lab and setup checks (Phase 2)

Results go in `/docs/verification.md`, as in Phase 1.

| ID | Check | Owner | How |
|---|---|---|---|
| V21 | HTTP uptime probe: series, labels, 1 s interval | George or Ali | `count by (job) (probe_success{job="uptime_checkout"})` |
| V22 | Probe status on 5xx vs no response | George or Ali | stop `database-app`, then L2 down; read `probe_http_status_code` (**Check** name) |
| V23 | DNS probe metric names | George or Ali | `probe_dns_duration_seconds{phase="request"}` present and rises with a delay on `dns` |
| V24 | DB by name still crosses R2, R1, R3 | George or Ali | as V6, after NW-11 |
| V25 | CPU limits isolate Faults 6 and 7 | George or Ali, Omar | run f6, f7; other containers' latency flat |
| V26 | Bundle build time | Omar | time at `Analysis:DelaySeconds`, under load |
| V27 | Engine is deterministic | Omar | same bundle twice → identical result except `produced_at` |
| V28 | AI latency and rate limits | Raghad | 28 stored bundles in a row |
| V29 | Microburst opens an incident | Omar | f8 runs after BE-9. Dec 22: L2 yes, L3 no (known limit, D-074) |
| V30 | JWT package works with .NET 10 | Omar | build and integration test |

---

## 7. Open items

1. Detection values (§4.2): closed by D-070; to be repeated on the demo host.
2. Rule-engine weights and thresholds (§4.5).
3. `quiet_before_s` vs baseline length (§4.9): decided, 420 s (D-069).
4. AI model, timeout, internal API shape (§4.6).
5. SLA target value (§4.7); export formats after CSV.
6. HTTP probe in the 1 s set (§2 row 7).
7. EF Core writes on Phase 2 tables (§2 row 2).
8. JWT lifetime (§4.8): decided, 8 hours (D-077).
9. How checkout resolves the database by name without changing the path (§2 row 6).
