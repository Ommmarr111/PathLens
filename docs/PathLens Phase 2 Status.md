# PathLens — Phase 2 Status

**Updated: Fri Dec 25, 2026**

Live task tracking is on the GitHub Project board. Decisions are in `/docs/decisions.md`. This file is a short weekly snapshot.

## Summary

| Item | State |
|---|---|
| Phase 1 | Closed Dec 12: every goal met [Confirmed, decisions D-040 to D-044] |
| Stage | All Must items are built and evaluated. Left: rehearse the demo on the demo machine |
| Deadline | Jan 1, 2027 (D-084) |
| Phase 2 documents | Approved by Omar Dec 15, merged to `main` (PR #40): Execution Plan v1.0, Technical Baseline v1.0, Guidelines addendum v1.0, contract v1.1 (official since Dec 24, D-085), decisions D-045 to D-050; D-051 to D-054 added Dec 18 |
| Code | Everything of Execution Plan §1.1 is on `main` (Dec 24). The additions A1 to A4 are not built |
| Evaluation | Done Dec 24: 26 of 28 faults detected; first suspect right: rules 26, AI 26, simple comparison 25 of 26 ([results](evaluation/phase2-results/README.md)) |
| Lab checks V21 to V30 | V21 to V24 passed on the CI lab, V25 on a local lab (Dec 22) |

## Gates

| Stage | Gate | State |
|---|---|---|
| 0. Kickoff | End of week 7 | Documents approved by Omar; team walkthrough not done |
| 1. Incidents | End of week 9 | Done Dec 22 |
| 2. Engine on network faults | End of week 11 | Done Dec 22; AI answers Dec 24 |
| 3. All Must items | End of week 13 | Done Dec 24; manual sessions replaced (D-086) |
| 4. Additions | End of week 15 | Not started, not required |
| 5. Freeze and demo | Jan 1, 2027 | Rehearsal on the demo machine open |

## Before kickoff

| Item | Owner | State |
|---|---|---|
| Review and approve the Phase 2 documents | Omar | Done (Dec 15) |
| Walk the team through the Phase 2 book | Omar | Not started |
| Agree the deadline with the team | Omar, team | Jan 1, 2027 (Omar, Dec 24; D-084) |
| Network tasks (NW-10 to NW-16) | George, Ali | Done, by Claude for George and Ali |
| AI model shortlist (AI-2) | Raghad | Done (Dec 24, D-081) |
| Merge branch `omar` into `main` | Omar | Done (PR #40, Dec 15) |

## Working choices to confirm at kickoff

Used in the Phase 2 documents as [Assumption]. Each becomes a D-row when confirmed. Confirmed Dec 18: D-051 (error codes), D-052 (`POST /api/analysis` body), D-053 (`analyzer.kind: manual`, made with Raghad), D-054 (`app_user`).

| Proposal | Where |
|---|---|
| Additions A1 dynamic baselines, A2 evidence trail UI, A3 impact view, A4 auto postmortem; alerting and SSE moved to a later phase | Execution Plan §1.2, §1.3 |
| Detection is symptom-based from the HTTP uptime probe (Prometheus), not from traces | P2 Baseline §4.2 |
| HTTP uptime probe joins the 1 s scrape set | P2 Baseline §2 row 7 |
| Back-end writes Phase 2 tables with EF Core (still database-first, no migrations); two background loops | P2 Baseline §2 rows 1 to 3 |
| `sla_daily` table: one SLA row per day, because Prometheus keeps 7 days | P2 Baseline §4.1, §4.7 |
| Invalid AI answers are stored and not retried | P2 Baseline §4.6 |

## Risks

| Risk | Action |
|---|---|
| Fault 5 (DNS) cannot be evaluated: checkout uses the DB IP | Closed: NW-11 done Dec 22 (D-064); NW-14 confirmed the scenarios |
| No HTTP uptime probe: uptime, SLA and detection depend on it | Closed: NW-10 done Dec 22 (D-063) |
| Faults 6 and 7 without CPU limits | Closed: 0.5 CPU each, NW-12 done Dec 22 (D-065, approved by Omar) |
| `quiet_before_s` shorter than the bundle baseline | Closed: 420 s (D-069) |
| AI model not chosen | Closed: `gemini-3.5-flash-lite` (D-081) |
| The detection values fit the GitHub machine, not the demo machine | Rehearse there; if incidents open without a fault, repeat the calibration (D-070) |

*Next update: after the rehearsal.*
