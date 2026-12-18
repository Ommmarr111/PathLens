# PathLens: Phase 2 Execution Plan

**Version 1.0, Dec 15, 2026. Owner: Omar. Approved by Omar on Dec 15; items marked [Pending] are still open.**

**Companion documents:** `architecture/PathLens Phase 2 Technical Baseline.md` (how it is built), `architecture/PathLens Backend Implementation Guidelines - Phase 2 Addendum.md`, `/contracts/openapi-v1.1-draft.yaml` (contract draft, BE-10), `decisions.md` (D-045 to D-050), `PathLens Phase 2 Status.md`.

**Team:** Omar (Back-end lead, rule-based RCA engine, integration) · Raghad (AI Analysis Service, AI evaluation) · Abdaltwab (Front-end) · George and Ali (Network, lab)

**Deadline:** [Pending] to be agreed with the team. The Proposal places Phase 2 in weeks 7 to 16 (Proposal §5), so this plan uses week numbers, not dates.

**Labels.** [Confirmed] = in the Proposal, Topology.yaml, Metrics.md, the Phase 1 plan, the repository, or a decision Omar gave on Dec 15. [Assumption] = our working choice until the team checks it. [Pending] = waits for a decision. Each claim cites its source.

---

## 1. What Phase 2 delivers

### 1.1 Minimum Required Scope (the Proposal)

Phase 2 is done when all of these are true. Omar's rule (Dec 15): the Proposal is the minimum; nothing in it is dropped. [Confirmed]

1. **Incidents.** Every detected problem becomes an incident with `opened_at`, `resolved_at`, affected service and status (Proposal §4 "Incident lifecycle"). Incidents are opened and closed by PathLens itself, not by hand.
2. **Uptime, MTTR, SLA.** Uptime is HTTP probe success from `client` (Technical Baseline §4.7; `uptime_pct` in Metrics.md R2). MTTR is the average of `resolved_at − opened_at` (Baseline §4.7). Automated SLA reports with export (Proposal §5 Phase 2). SLA target: [Pending].
3. **Rule-based engine** for the 8 fault types: detection, layer attribution, path, candidate scoring, top-3 suspects with confidence, explanation with evidence (Proposal §4, §5, §8.4).
4. **Evidence builder.** The back-end turns an incident into an evidence bundle that follows `contracts/ai/evidence-bundle.schema.json` (Proposal §6 component table; AI-1).
5. **Fault runner and ground truth.** Automated runner injects the scenarios of `contracts/ai/scenario-catalogue.json` and appends each run to `fault_log.json` (`contracts/ai/fault-log.schema.json`). At least 20 runs (Proposal §5; the catalogue sets 2 repeats × 14 scenarios = 28).
6. **Evaluation.** Top-1 and top-3 accuracy, layer accuracy, detection time, false positives (Proposal §4 Objectives; scoring in `contracts/ai/README.md` "Scoring").
7. **AI Analysis Service** (separate container) receives the same bundle and returns the same result shape, and the rules-versus-AI comparison: accuracy, consistency across repeats, invalid answers, latency (Proposal §4, §5).
8. **Manual baseline.** "A measured evaluation against a manual baseline" (Proposal §4 Expected contributions). Design in §4 of this plan.
9. **One-second telemetry experiment.** "Demonstrate why one-second telemetry catches short bursts that five-minute polling misses" (Proposal §4 Objectives). Uses Fault 8 (microburst).
10. **Real JWT login** with admin and viewer roles (Proposal §5, §7 table "Security").
11. **UI:** incident view, trend charts, report export (Proposal §5 Phase 2). Uptime/MTTR/SLA pages filled (they are placeholders since FE-3).
12. The five `x-phase2` operations of `/contracts/openapi.yaml` (`/api/incidents`, `/api/uptime`, `/api/mttr`, `/api/sla/reports`, `POST /api/analysis`) are implemented and no longer return 501 (D-040).
13. Everything still starts with one command and the end-to-end test still passes (D-032, D-039), extended to Phase 2.

### 1.2 Additions (only after the Stage 3 gate)

New scope, not in the Proposal. [Assumption] proposed by Claude on Dec 15, each tied to a PathLens goal; Omar approves the list.

|#|Addition|PathLens goal it serves|
|---|---|---|
|A1|**Dynamic baselines** for detection, run next to the static thresholds on the same fault runs; compare false positives and detection time|Evaluation (false positives, detection time); a second measured result next to rules vs AI|
|A2|**Evidence trail in the UI:** each suspect shows the bundle values it cites (the JSON Pointers already in `analysis-result.schema.json`)|"Explainable" scoring (Proposal §4 Expected contributions)|
|A3|**Impact view:** which monitored paths and services cross the suspected link or node, from the existing path function|Topology-aware scoring (Proposal §4)|
|A4|**Auto postmortem:** the AI service writes an incident report from the same bundle; it is added to the SLA export|AI Analysis Service and SLA reports|

### 1.3 Not in Phase 2

- **Moved to a later phase** [Assumption, Claude's recommendation; Omar's Dec 15 list had them]: alerting (A5: a simple webhook if Omar wants it back), live updates by SSE (A6; 5 s polling stays, D-030).
- **Stretch goals** (Proposal §5): fan-out anomaly, automatic restart script, automatic topology discovery, one cloud node. Only after week 12, and only after A1 to A4.
- **Out of scope** (Proposal §5): training custom ML models, multi-service demo apps, multi-tenancy, a separate time-series database, and the rest of that list. Not added without a Proposal change.
- `topology.yaml` v6 stays fixed (Proposal §8.2).

---

## 2. Who owns what

Owners from Omar, Dec 15. [Confirmed] Task split inside each area is [Assumption].

|Person|Owns|
|---|---|
|Omar|All C#: incidents, detection, evidence builder, rule-based engine, uptime/MTTR/SLA endpoints, JWT, contract changes, integration, end-to-end test. Also CI and Compose (done by Claude at Omar's request since Dec 3, project memory).|
|Raghad|AI Analysis Service (Python), model choice and prompt, AI evaluation: evaluation script, rules vs AI vs manual comparison, results write-up.|
|Abdaltwab|Incident view, uptime/MTTR/SLA pages, trend charts, report export, real login, contract tests for the new endpoints. Additions A2 and A3 in the UI.|
|George, Ali|Lab prerequisites (HTTP probe, DNS on the request path, CPU limits), fault runner, confirming every scenario on the lab, 1 s vs 5 min experiment, manual-baseline operators.|

**Backups** [Assumption]: George and Ali cover each other. Omar covers the evaluation script if Raghad is blocked on the AI service. Raghad pairs with Omar if the evidence builder is late, because both depend on the bundle schema she wrote.

---

## 3. Decisions

|Topic|Decision|Basis|
|---|---|---|
|Scope|Proposal is the minimum; additions A1 to A4 only after Stage 3|[Confirmed] Omar, Dec 15|
|Storage|`users` and `incidents` go into the platform PostgreSQL as new numbered SQL scripts after `003_topology_path.sql`|[Confirmed] Phase 1 plan §3, Technical Baseline §4.1; file numbering [Assumption]|
|Metrics and traces|Stay in Prometheus and Tempo, read on demand; no copy into SQL|[Confirmed] Phase 1 plan §3, Proposal §6|
|Evidence kept with the incident|The bundle and every analysis result are saved with the incident when they are built|[Assumption] Tempo keeps only 24 h of blocks (D-044), so a later rebuild would lose the trace part|
|Detection|Symptom-based on the HTTP uptime probe: an incident opens when `checkout` shows a symptom (`slow`, `errors`, `unavailable`, the kinds in the bundle schema) and resolves after a hold time without it. Static thresholds first; A1 adds dynamic ones. Details: Technical Baseline §4.2|Symptom kinds [Confirmed] `evidence-bundle.schema.json`; the rule [Assumption]; every value [Pending] (BE-9)|
|Engine input|The engine reads only the evidence bundle, the same input as the AI service, so the comparison is fair|[Confirmed] Proposal §4 Expected contributions, `contracts/ai/README.md`|
|Result shape|One shape for all analyzers: `analysis-result.schema.json`. Add `manual` to `analyzer.kind` (today `rules` or `ai`) so the manual baseline is scored by the same script|[Confirmed] current enum; the change [Assumption], contract change, Omar approves|
|AI service|Separate container, written in Python|[Confirmed] Omar, Dec 15. **This changes Phase 1 plan §3 ("Python … never a runtime service")**: record it as a decision in `docs/decisions.md`|
|AI model|GPT, Gemini, Llama or other|[Pending] Omar, Dec 15. Proposal §7 also leaves hosted free tier vs local open model open|
|Who calls the AI|The back-end builds the evidence bundle and sends it to the AI service; the AI service never reads Prometheus, Tempo or the platform DB itself. Its API is internal and only the back-end calls it. `POST /api/analysis` in the public contract is the back-end's endpoint: it runs an analyzer (`rules` or `ai`) for an incident and saves the result|Direction [Confirmed] Omar, Dec 15; the meaning of `POST /api/analysis` [Assumption], fixed in BE-10|
|Ground truth|Analyzers never read `fault_log.json` or the catalogue; only the evaluation does|[Confirmed] Proposal §8.4, `contracts/ai/README.md`|
|Fault runner|A Python helper script (not a service) that fills commands with `scripts/ai_contracts.py commands` and writes `fault_log.json` directly|[Confirmed] AI-3 README "Rules" and open point 1|
|Evaluation values|2 repeats per scenario (28 runs), 300 s quiet before each run, 60 s grace|In the catalogue [Confirmed]; the README lists them as "Values to agree" [Pending] team OK|
|Login|JWT with roles admin and viewer; the Phase 1 response shape stays, `token_type` becomes a real bearer type|[Confirmed] Proposal §7, OpenAPI `login` description|
|Live data|5 s polling stays|[Confirmed] D-030|
|Contract|New endpoints and schemas go into `/contracts/openapi.yaml` as an additive version. Version number [Assumption] v1.1|Phase 1 plan §6 "Contract changes"|

---

## 4. Manual baseline: design

Omar's proposal (Dec 15): diagnose the same fault runs by hand with Grafana, metrics and traces only, without the engine or the AI, then compare accuracy and diagnosis time. This plan keeps that and adds the rules that make the comparison fair. [Assumption] unless marked.

1. **Same runs.** The operator diagnoses incidents from the scored fault runs, not separate runs.
2. **Blind.** The operator never injected that run and does not see `fault_log.json`. Runs are given in shuffled order, so repeats do not give the answer away. The catalogue itself is public in the repository; this is noted as a limit of the study.
3. **Same starting point as the analyzers.** The operator gets what the bundle's `incident` object holds: `opened_at`, affected service and symptom [Confirmed fields, `evidence-bundle.schema.json`]. Nothing else.
4. **Same tools for everyone.** Grafana only, with Prometheus and Tempo data sources. Not the PathLens UI, because its health colours already come from the back-end. Today Grafana has only the Prometheus data source [Confirmed `ops/grafana/README.md`]; a Tempo data source is added (task DO-10).
5. **Same answer format.** The operator fills an analysis result with `analyzer.kind: manual`: layer, up to 3 suspects from the bundle's `candidates` list, short explanation. It is checked and scored by `scripts/ai_contracts.py` like the others.
6. **Time.** A stopwatch from the moment the operator opens the incident to the answer, saved as `duration_ms`; timebox 10 minutes [Assumption, value to agree]. Detection time is not compared for manual, because nobody watches the lab around the clock; the comparison is diagnosis time against the analyzers' `duration_ms`.
7. **Within 24 hours.** Tempo keeps 24 hours of blocks (D-044) [Confirmed], so each manual session happens within 24 hours of its runs.
8. **How many.** All scored runs if time allows; at least one repeat of each scenario (14 runs) [Assumption].
9. **Who.** George, Ali and Abdaltwab in rotation [Assumption]. Not Omar or Raghad, who built the analyzers.

---

## 5. Timeline

Every gate is a Thursday demo of what actually runs, as in Phase 1. Dates [Pending] until the deadline is agreed.

|Stage|Gate|What must be true|
|---|---|---|
|0. Kickoff|End of week 7|Plan agreed. Detection design note (BE-9) merged. Contract v1.1 draft. AI model shortlist. Lab prerequisites started (NW-10 to NW-12).|
|1. Incidents|End of week 9|HTTP uptime probe live. Incidents open and close on a manual netem run. `users` and `incidents` tables. JWT login. `/api/incidents`, `/api/uptime`, `/api/mttr` real. Fault runner writes `fault_log.json` for loss and delay.|
|2. Engine on network faults|End of week 11|Evidence builder valid against the schema. Rule engine returns top-3 for Faults 1 to 4. Evaluation script scores a fault-runner batch end to end. AI service returns schema-valid answers on stored bundles.|
|3. All Must items|End of week 13|All 8 fault types confirmed on the lab and in the runner. Full evaluation (≥ 20 runs) for rules and AI. Manual baseline sessions done. SLA reports and export. Incident view and trend charts on real data. 1 s vs 5 min result.|
|4. Additions|End of week 15|A1 to A4 in this order, each only if the previous stage is green. Final evaluation run and results write-up.|
|5. Freeze and demo|Week 16|Fixes only. Clean-machine start, end-to-end test, demo script.|

---

## 6. Tasks per person

"Done by" is the stage gate. Work in the order listed. (S) means do only if on track. IDs continue the Phase 1 numbering.

### Omar

|Done by|ID|Task|Done when|
|---|---|---|---|
|0|BE-9|Detection design note (Technical Baseline §4.2): calibration run, then the symptom rule on the HTTP uptime probe, static thresholds, window, open and resolve rules, hold time|Merged; detection values no longer [Pending]|
|0|BE-10|Contract v1.1: incidents, uptime, MTTR, SLA reports, analysis; add `manual` to `analyzer.kind`; JWT security scheme|Agreed with Abdaltwab and Raghad; Prism mock serves it|
|1|BE-11|SQL scripts for `users` and `incidents` (incident, analysis results, saved bundle); re-scaffold entities|Applies cleanly on an empty DB; tests on real PostgreSQL|
|1|BE-12|Detector and incident lifecycle (static thresholds), `GET /api/incidents`|A manual netem run opens one incident and closes it after undo|
|1|BE-13|`GET /api/uptime`, `GET /api/mttr` from `uptime_pct` and incidents|Values match a hand calculation on a test window|
|1|BE-14|JWT login with admin and viewer roles, replacing the stub|Viewer cannot call admin-only operations; contract tests pass|
|2|BE-15|Evidence builder (windows, paths, candidates, links, nodes, probes, DB calls, data quality)|Every bundle passes `ai_contracts.py bundle`|
|2|BE-16|Rule-based engine v1: layer attribution and top-3 for network faults (1 to 4)|Correct rank 1 on one run of each of f1 to f4|
|2|BE-17|`POST /api/analysis` runs `rules` or `ai` for an incident and saves the result|Results pass `ai_contracts.py result`|
|3|BE-18|Engine v2: Faults 5 to 8, including negative cases 6 and 7|Full evaluation run scored|
|3|BE-19|Daily SLA job (`sla_daily`), `GET /api/sla/reports` and export (Technical Baseline §4.7)|Report for a period of days downloads; a day without data shows `no_data`|
|3|BE-20|End-to-end test extended to Phase 2 (one fault, one incident, one analysis)|`E2E OK` in CI|
|4|BE-21 (A1)|Dynamic baselines next to static thresholds, replayed over the same runs|Comparison table in the results|
|Ongoing|BE-6|Reviews for `/contracts` and `/backend`, gate checks|Every gate passes|

### Raghad

|Done by|ID|Task|Done when|
|---|---|---|---|
|0|AI-2|Model shortlist (GPT, Gemini, Llama or other: cost, rate limits, offline option) and prompt v1. Was a Phase 1 nice-to-have; now a Must|Omar picks the model; [Pending] resolved|
|1|AI-4|AI Analysis Service skeleton: Python container, internal API, health check, joins Compose|Starts with the platform; health ok|
|2|AI-5|Bundle in, result out with the chosen model; refuses with `insufficient_evidence` when key signals are missing|Answers on the example bundles pass `ai_contracts.py result`|
|2|AI-6|Evaluation script: per-result scores (already in `ai_contracts.py score`) plus false positives and consistency across repeats over a whole batch|One batch scored end to end|
|3|AI-7|Rules vs AI vs manual comparison: accuracy, consistency, invalid answers, latency, diagnosis time|Results table and charts written|
|4|AI-8 (A4)|Auto postmortem from the bundle and the result|Report text added to the SLA export|

### Abdaltwab

|Done by|ID|Task|Done when|
|---|---|---|---|
|1|FE-9|Real login with JWT and role guards (replaces the stub)|Admin and viewer see the right pages|
|1|FE-10|Contract tests extended to v1.1 (mock and real back-end), Phase 2 tag no longer excluded|Green in CI|
|2|FE-11|Incident list and incident view: status, times, layer, top-3 suspects, explanation|Shows real incidents|
|3|FE-12|Uptime and MTTR pages, trend charts|Real data|
|3|FE-13|SLA reports page and export|Report downloads|
|4|FE-14 (A2)|Evidence trail: each suspect shows the values it cites|Pointers resolve to values on screen|
|4|FE-15 (A3)|Impact view on the topology map|Affected paths highlighted|

### George and Ali

Split between the two [Pending]; they agree it at kickoff.

|Done by|ID|Task|Done when|
|---|---|---|---|
|0|NW-10|HTTP uptime probe from `client` to `checkout` (job `uptime_checkout`, Metrics.md R2), target `GET /products`, in the 1 s set if approved (Technical Baseline §2 row 7, §3); was DO-5b in Phase 1|V21 and V22 pass|
|1|NW-11|DNS on the request path: dnsmasq records (was NW-5) and checkout reaches the database by name; DNS probe|Stopping `dns` changes what checkout sees (AI-3 open point 3)|
|1|NW-12|CPU limits on `checkout` and `database` (AI-3 open point 4), chosen with Omar|Faults 6 and 7 slow the target without slowing other containers|
|1|NW-13|Fault runner: injects a scenario, waits, undoes, appends to `fault_log.json`; quiet time between runs|`ai_contracts.py fault-log` accepts the log|
|2|NW-14|Confirm on the lab every scenario still `confirmed_on_lab: false` (delay 200 ms, link down, DNS, DB overload, CPU, microburst)|All 14 scenarios confirmed|
|3|NW-15|1 s vs 5 min: the same microburst runs read at 1 s and at 5 min resolution|Chart and numbers in the results|
|3|NW-16|Full evaluation batch on one lab host (≥ 20 runs)|Batch logged and scored|
|3|DO-10|Tempo data source in Grafana for the manual baseline|Traces visible in Grafana|
|3|MB-1|Manual baseline sessions (§4), with Abdaltwab|Manual results scored|

### Key hand-offs

|From|To|What|Needed by|
|---|---|---|---|
|Omar|Everyone|BE-9 detection note and BE-10 contract v1.1|Stage 0|
|Raghad|Omar|AI-2 model decision|Stage 0|
|George, Ali|Omar|HTTP probe (NW-10); BE-9 calibration needs it|Stage 0|
|George, Ali|Omar, Raghad|Fault runner and first `fault_log.json` batch|Stage 1|
|Omar|Raghad|Stored real bundles from BE-15|Stage 2|
|Omar|Abdaltwab|Real incidents and analyses|Stage 2|

---

## 7. Working rules

Same as Phase 1, as practised and recorded in `docs/decisions.md` [Confirmed]: Omar merges into `main`, CI must be green, contract changes need Omar's approval, lab images pinned, Python only for helper scripts except the AI service (§3).

New for Phase 2 [Assumption]:
- A scenario is used in an evaluation batch only after NW-14 confirms it on the lab.
- Evaluation batches run on one lab host with no other load, and the host is named in the results.
- Any change to detection or the engine after a batch means the batch is scored again (replay) and both versions are kept.

---

## 8. If we fall behind

**Drop in this order:** A4, then A3, then A2, then A1. The Minimum Required Scope is never dropped (§1.1).

**Smaller versions that still pass** [Assumption]:
- Fault 5 (DNS): if NW-11 is late, evaluate it with the DNS probe only and say so in the results.
- Manual baseline: one repeat of each scenario (14 runs) instead of all.
- SLA export: one format first. Which format [Pending].
- AI service: a hosted model first, a local model only if time allows (depends on AI-2).

---

## 9. Main risks

|Risk|Action|
|---|---|
|Fault 5 has no effect today: checkout uses the database IP and dnsmasq is not set up|NW-11 in Stage 1 (`scenario-catalogue.json` fault 5 notes)|
|Faults 6 and 7 leak into other containers without CPU limits, so the network looks guilty|NW-12 (AI-3 open point 4)|
|Fault 7 also raises `outside_db_ms` (checkout driver work), so the engine may blame the network|Covered in BE-18; it is the hard negative case (AI-3 README)|
|Microburst hides in window means|`max` in `Signal`; add p99 or a short series if not enough (AI-1 open point 3)|
|AI model cost, rate limits or downtime during a batch|Store bundles; run the AI on stored bundles, not live (AI-2 decides the model)|
|Tempo keeps 24 h|Save bundles with incidents; manual sessions within 24 h|
|`quiet_before_s` (300 s) is shorter than the bundle baseline reach (~345 s), so a baseline can include the previous run|Decide at kickoff: 420 s quiet time or a 240 s baseline (Technical Baseline §4.9)|
|Prometheus keeps 7 days, too short for a monthly SLA|`sla_daily` rows (Technical Baseline §4.1)|
|netem replaces tbf on the target interface while it runs|Known and accepted for loss and delay (AI-3 open point 6)|
|Deadline not set|[Pending] fix it at kickoff; stages use week numbers until then|

---

## 10. Open items

|#|Item|
|---|---|
|1|Phase 2 deadline and gate dates|
|2|SLA target (for example a percent over a period)|
|3|AI model (GPT, Gemini, Llama, other; hosted or local)|
|4|Detection thresholds and hold time|
|5|Shape of the AI service's internal API (path, timeout, retries)|
|6|Evaluation values in the catalogue (repeats, quiet time, grace)|
|7|Manual baseline timebox and number of runs (§4)|
|8|Additions A1 to A4 approved|
|9|Split of tasks between George and Ali|
|10|SLA export format|
|11|`quiet_before_s` vs baseline length (Technical Baseline §4.9)|
|12|HTTP uptime probe in the 1 s scrape set|
|13|Rule-engine weights and thresholds (Technical Baseline §4.5)|
|14|JWT lifetime and the JWT package for .NET 10|
