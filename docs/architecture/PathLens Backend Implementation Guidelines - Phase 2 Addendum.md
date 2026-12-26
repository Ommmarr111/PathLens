# PathLens — Backend Implementation Guidelines, Phase 2 Addendum

**Version 1.0 · Dec 15, 2026 · Owner: Omar · Approved by Omar on Dec 15; items marked [Pending] are still open**

This addendum adds the Phase 2 rules to the Backend Implementation Guidelines v1.1. Every rule there stays unless a section here replaces it by number. It follows the Phase 2 Technical Baseline (called "P2 Baseline" below).

Labels as in the P2 Baseline: [Confirmed], [Assumption], [Pending]. **Check:** = a general .NET or tool fact to confirm against the official docs of the installed version (same meaning as in v1.1).

---

## 1. Repository layout: additions

```
/backend                 + Phase 2 folders (§2)
/backend/config          + rules.json (rule-engine thresholds and weights)
/db/platform             + 004_users.sql, 005_incidents.sql, 006_sla.sql   [file names Assumption]
/ai-service              AI Analysis Service, Python (Raghad)             [folder name Assumption]
/scripts/faults          fault runner (George, Ali)                       [Assumption]
/scripts/evaluation      batch evaluation (Raghad)                        [Assumption]
/docs/evaluation         batch results: fault_log.json, scores, host, commit
```

- Replaces v1.1 §2 rule "Do not create Phase 2 folders (incidents, engine, evidence)".
- `/contracts/ai` stays Raghad's; any change there is a contract change (v1.1 §15, §16).

---

## 2. Back-end solution structure: additions

```
/PathLens.Domain
  /Incidents     Incident, IncidentStatus, SymptomKind, SymptomEvaluator (one window), IncidentLifecycle (open, worsen, resolve); both pure
  /Evidence      typed bundle model (Signal, Stats, Distribution, LinkEvidence, NodeEvidence, ...)
  /Engine        RuleEngine, Finding, RuleOptions, LayerRules, Scorer, ExplanationTemplates
  /Reports       SlaDay, SlaTotal
/PathLens.Application
  /Abstractions  + IIncidentRepository, IEvidenceRepository, IAnalysisRepository, IUserRepository,
                   ISlaRepository, IProbeReader, IAiAnalyzer, IPasswordHasher, ITokenIssuer
  /Incidents     DetectionService (runs one cycle), IncidentAnalysisService (bundle + analyzers), IncidentQueryService
  /Evidence      EvidenceBuilder
  /Analysis      AnalysisService (rules in-process, ai through IAiAnalyzer; stores every answer)
  /Reports       ServiceReportService (uptime, MTTR), SlaReportService, SlaDailyService
  /Auth          AuthService (replaces the stub), UserSeeder
/PathLens.Infrastructure
  /Persistence   + Phase 2 repositories (writes, §4)
  /Prometheus    + PrometheusProbeReader, window queries for bundle Signals
  /AiService     AiServiceClient (typed HttpClient, internal API)
  /Auth          JwtTokenIssuer, password hasher adapter
/PathLens.Api
  /Controllers   + Incidents, Analysis, Reports (uptime, MTTR), SlaReports (replace Phase2PlaceholdersController)
  /Background    DetectorLoop, IncidentAnalysisLoop, SlaDailyLoop (hosted services; they only call Application services)
```

- [Assumption] for every name above; one type per file, namespace = folder (v1.1 §2).
- **Why the loops live in Api:** hosted services are hosting types; Application must not contain ASP.NET or hosting types (v1.1 §3).

---

## 3. Layer rules: additions

- **The rule engine is pure Domain code.** Input: the typed bundle. Output: the result. No I/O, no clock (it takes `produced_at` from the caller), no logging. Same bundle → same result (P2 Baseline §1 principle 3, V27).
- **The engine never sees anything outside the bundle.** It must not take a repository, a reader or options other than `RuleOptions` (P2 Baseline §1 principle 2).
- **Bundle JSON** is parsed and written in Infrastructure. The stored `body` is the exact JSON sent to the analyzers.
- **Detection logic** (`SymptomEvaluator`) is Domain; reading probe data is Infrastructure; the loop timing is Api.
- No MediatR, AutoMapper or generic repository, as in v1.1.

---

## 4. Database writes (replaces v1.1 §9.1 "Reads" for Phase 2 tables)

- Topology tables stay read-only, `AsNoTracking` (v1.1 §9.1 unchanged).
- Phase 2 tables (`app_user`, `incident`, `evidence_bundle`, `analysis`, `sla_daily`) are written with EF Core on the scaffolded context. Still no EF migrations; the SQL scripts are the schema, then scaffold again (v1.1 §9.1).
- **One open incident per service** is enforced in the database (a partial unique index on `affected_service` where `status = 'open'`), not only in code. **Check:** partial unique index in PostgreSQL 17 (general knowledge).
- Opening and resolving an incident is one transaction.
- `jsonb` columns store the bundle and results as text received/sent; never re-serialise them through another model before storing. **Check:** Npgsql `jsonb` mapping for scaffolded `string` columns.

---

## 5. Packages: additions (needs a decision, v1.1 §16)

| Package | Where | Why | Status |
|---|---|---|---|
| ASP.NET Core JWT bearer authentication package | Api | Validate tokens | [Pending] decision; **Check:** package name and version for .NET 10 (V30) |
| Token creation library | Infrastructure | Issue tokens | [Pending]; **Check** whether the bearer package's dependency covers it |
| Password hasher | Infrastructure | Hash stored passwords | **Check:** which ASP.NET Core class, and whether it is already in the shared framework |

Still not used: MediatR, AutoMapper, FluentValidation, Polly, Swashbuckle, Moq/NSubstitute, FluentAssertions, Serilog (v1.1 §5). No job scheduler package: the two loops use a hosted service with a periodic timer (**Check:** `BackgroundService`, `PeriodicTimer` in .NET 10). No JSON Schema package in C#: bundle and result checks run with `scripts/ai_contracts.py` in tests and CI (§9).

---

## 6. API layer: additions

### 6.1 Routes
Copied exactly from `/contracts/openapi.yaml` (v1.1 §6.1). `Phase2PlaceholdersController` is deleted in the same PR that adds the real controllers.

### 6.2 Validation

| Parameter | Rule |
|---|---|
| `incident_id` | `^[A-Za-z0-9._-]{1,64}$` |
| `status` | `open` or `resolved` |
| `analyzer` | `rules` or `ai` |
| `service` | a service in the topology; default `checkout`; unknown → 404 `unknown_node` |
| uptime `start`/`end` | as v1.1 §6.4, but range ≤ 7 days |
| incidents / mttr `start`/`end` | both or none; `start < end`; range ≤ 92 days [Assumption] |
| `from_day`/`to_day` | dates; `from_day ≤ to_day`; ≤ 92 days; `to_day` before today (UTC) |

### 6.3 Errors: additions to v1.1 §6.5

| Code | HTTP |
|---|---|
| `unauthorized` | 401 |
| `forbidden` | 403 |
| `unknown_incident` | 404 |
| `evidence_not_ready` | 409 |

- AI service unreachable / timeout / error reply → the existing `UpstreamUnavailableException`, `UpstreamTimeoutException`, `UpstreamErrorException` (503 / 504 / 502). The AI service is the main source of `runAnalysis` with `analyzer: ai`.
- An AI answer that fails the checks is **not** an error: 200 with `valid: false` (P2 Baseline §5 case 23).

### 6.4 Authentication (replaces v1.1 §6.7 "Login stub")
- Every route needs a token except `/healthz`, `/api/auth/login`, `/api/auth/logout`. `MapControllers().RequireAuthorization()` closes new endpoints too (D-079).
- Roles from the token: viewer = GET; admin = GET + `POST /api/analysis` (P2 Baseline §4.8).
- 401 and 403 bodies are ProblemDetails with the codes above, not the framework default. **Check** how to customise the challenge and forbidden responses.
- Users are created at start-up from `Auth:InitialAdmin:*` and `Auth:InitialViewer:*` only when `app_user` is empty.
- Never log passwords, tokens or the signing key.
- The UI uses the HttpOnly cookie `pathlens_token` (D-078); scripts use the `Authorization` header, which wins if both are sent.
- CORS stays as v1.1, without credentials: the UI calls `/api` on its own origin (nginx, or the Vite proxy).

---

## 7. Background loops

| Rule | Why |
|---|---|
| A cycle never overlaps the next one; a slow cycle skips, it does not queue | Bounded load on Prometheus |
| Every cycle catches and logs its own exceptions; the host never stops because of one | A Prometheus outage must not kill the API (P2 Baseline §5 case 27) |
| Time from the injected `TimeProvider` | Tests control time (v1.1 §3) |
| `Detection:Enabled` and `Sla:DailyEnabled` switch the loops off | Unit and API tests, contract tests |
| Prometheus down in a cycle → no open and no resolve in that cycle | No false incidents from missing data (principle 5) |
| One analysis run per incident at a time | Avoid double AI calls |
| The AI is asked in its own loop (`AiAnalysisLoop`), never in the loop that builds bundles | An answer can take a minute, and the next incident's window ends when its bundle is built (D-082) |

---

## 8. Configuration: additions (v1.1 §10)

| Key | Default | Note |
|---|---|---|
| `Detection:Enabled` | `true` | Compose |
| `Detection:IntervalSeconds` | 5 | D-070 |
| `Detection:WindowSeconds` | 15 | D-070 |
| `Detection:OpenAfter` | 2 | D-070 |
| `Detection:HoldSeconds` | 60 | D-070 |
| `Detection:SlowMs` | 15 | calibration run (D-070) |
| `Detection:ErrorsPct` | 10 | calibration run (D-070) |
| `Detection:UptimeJob` | `uptime_checkout` | Metrics.md R2 |
| `Analysis:DelaySeconds` | 60 | after `opened_at`, or at resolve if earlier (D-072) |
| `Analysis:AutoAnalyzers` | `rules` | `rules,ai` in Compose, `ANALYSIS_AUTO_ANALYZERS` in `.env` (D-080); `ai` runs in its own loop (D-082) |
| `Evidence:BaselineSeconds` | 300 | AI-1 example; fits `quiet_before_s` = 420 (D-069) |
| `Evidence:BaselineGapSeconds` | 30 | AI-1 example; also kept after an earlier incident (D-093) |
| `Evidence:BaselineMinSeconds` | 30 | shortest baseline window beside an earlier incident (D-093) |
| `Evidence:BaselineLookbackSeconds` | 86400 | how far the baseline window may move back (D-093) |
| `Rules:Path` | `config/rules.json` | thresholds and weights; version = `analyzer.version` |
| `AiService:BaseUrl` | — (env) | Required when `ai` is in `AutoAnalyzers` |
| `AiService:TimeoutSeconds` | 60 | Longer than `AI_MODEL_TIMEOUT_S` (55) of the service (D-080) |
| `Auth:Jwt:Issuer` / `Audience` | — | |
| `Auth:Jwt:SigningKey` | — (env) | Secret; never in the repo |
| `Auth:Jwt:LifetimeMinutes` | 480 | 8 hours (D-077) |
| `Auth:InitialAdmin:Username` / `Password` | — (env) | Replaces `Auth:Stub:*` |
| `Auth:InitialViewer:Username` / `Password` | — (env) | |
| `Uptime:MaxRangeDays` | 7 | Prometheus retention |
| `Sla:TargetPct` | `null` | 99.5 in Compose, `SLA_TARGET_PCT` in `.env` (D-083) |
| `Sla:MaxDays` | 92 | [Assumption] |
| `Sla:DailyEnabled` | `true` | |

- Every new key goes into `.env.example` (no real values) and is validated at start-up (v1.1 §9.5). `Auth:Stub:*` is removed.

---

## 9. Tests: additions (v1.1 §12)

| Area | Test |
|---|---|
| Engine | Golden test: `contracts/ai/examples/evidence-bundle.l3-delay.json` → rank 1 `L3`, layer `network`. One stored bundle per fault type once Stage 2 runs exist. Determinism: same bundle twice → same result |
| Engine negative cases | Fault 6 and 7 bundles never give a `network` rank 1 |
| Engine refusal | A bundle without link probes and with nothing else out of normal → `insufficient_evidence` |
| Detector | `SymptomEvaluator` with recorded probe series and a fake clock: opens after `OpenAfter`, resolves after `HoldSeconds`, nothing when data is missing |
| Evidence builder | Bundles built in integration tests are written to files; CI runs `python3 scripts/ai_contracts.py bundle` on each |
| Analysis | Rule results and fake-AI results pass `ai_contracts.py result`; an invalid fake-AI answer is stored with `valid: false` |
| Persistence | One open incident per service (the second insert fails), on real PostgreSQL (Testcontainers) |
| Auth | No token → 401 `unauthorized`; viewer on `runAnalysis` → 403 `forbidden`; expired token → 401 |
| Reports | Uptime and MTTR against a hand calculation; a day with no samples → `null` / `no_data` |
| Contract | Schemathesis runs (D-041) on v1.1 with a token; the `phase2` exclusion is removed |
| End to end | `scripts/e2e/e2e.sh` (D-039) adds: one fault → one incident → one rules analysis |

---

## 10. AI Analysis Service (`/ai-service`): rules for Raghad

[Assumption] unless marked.

- Python, separate container, image pinned to a version tag (Phase 1 rule, `docs/team-handoff.md` §2.2 "Pin every image") [Confirmed: Python, Omar Dec 15].
- Web framework and Python version: [Pending] AI-4, proposed by Raghad, approved by Omar.
- Internal API: `POST /v1/analyze` (body = bundle; 200 = result), `GET /health`. Shape [Pending] BE-10 / AI-4.
- Validates its own answer with the same checks as `scripts/ai_contracts.py result` (jsonschema 4.26.0, as in `contracts/ai/README.md`) [Confirmed tool].
- Invalid answer: return it as invalid with the raw text and the errors; no retry and no repair (P2 Baseline §4.6).
- Model API key from the environment only; never committed; never logged.
- Prompt in the repository, versioned; the version goes into `analyzer.version`, the model name and version into `analyzer.model`.
- Logs JSON to the console; logs bundle IDs, not whole bundles.
- Joins the management network only; never the lab networks.

---

## 11. Do not decide these alone: additions (v1.1 §16)

- Any change to `config/rules.json` or the detection values after an evaluation batch: the batch is scored again (replay) and both results are kept.
- A change of AI model or prompt after a batch.
- Any change to `/contracts/ai/*` (for example `analyzer.kind: manual`).
- Moving a signal between the 1 s and the 15 s scrape sets.

---

## 12. Checklists for the first Phase 2 tasks

### BE-9 · Detection design note
- [x] Calibration run: 30 min, normal load, no faults; probe duration mean and spread written down
- [x] `SlowMs`, `ErrorsPct`, window, interval, `OpenAfter`, hold time chosen with the numbers
- [x] One manual netem run: one incident opens and resolves
- [x] Decision row in `docs/decisions.md`

### BE-10 · Contract v1.1
- [x] v1.1 draft reviewed by Abdaltwab (UI) and Raghad (AI) (D-085)
- [x] `analyzer.kind: manual` added to `contracts/ai/analysis-result.schema.json` with Raghad
- [x] The draft replaces `/contracts/openapi.yaml` only when JWT and the Phase 2 endpoints exist (D-055); then Prism mock serves v1.1 and contract tests are updated
- [ ] PR with the `contract-change` label

### BE-11 · Phase 2 tables
- [ ] `004` and `005` apply cleanly on an empty database after `001`–`003` (`006_sla.sql` comes with BE-19, Stage 3)
- [ ] Scaffold again; no hand edits in `Scaffolded`
- [ ] Partial unique index test passes
