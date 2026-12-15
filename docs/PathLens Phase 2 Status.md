# PathLens — Phase 2 Status

**Updated: Tue Dec 15, 2026 · Updated at every Thursday gate**

Live task tracking is on the GitHub Project board. Decisions are in `/docs/decisions.md`. This file is a short weekly snapshot.

## Summary

| Item | State |
|---|---|
| Phase 1 | Closed Dec 12: every goal met [Confirmed, decisions D-040 to D-044] |
| Stage | Before Phase 2 kickoff (Stage 0) |
| Deadline | [Pending], weeks 7 to 16 (Proposal §5) |
| Phase 2 documents | Approved by Omar Dec 15, in `docs/` on branch `omar`: Execution Plan v1.0, Technical Baseline v1.0, Guidelines addendum v1.0, `/contracts/openapi-v1.1-draft.yaml` (validated as OpenAPI 3.0.3), decisions D-045 to D-050 |
| Code | None for Phase 2 |
| Lab checks V21 to V30 | None done |

## Gates

| Stage | Gate | State |
|---|---|---|
| 0. Kickoff | End of week 7 | Documents approved by Omar; team walkthrough not done |
| 1. Incidents | End of week 9 | — |
| 2. Engine on network faults | End of week 11 | — |
| 3. All Must items | End of week 13 | — |
| 4. Additions | End of week 15 | — |
| 5. Freeze and demo | Week 16 | — |

## Before kickoff

| Item | Owner | State |
|---|---|---|
| Review and approve the Phase 2 documents | Omar | Done (Dec 15) |
| Walk the team through the Phase 2 book | Omar | Not started |
| Agree the deadline with the team | Omar, team | [Pending] |
| Split NW tasks between George and Ali | George, Ali | [Pending] |
| AI model shortlist (AI-2) | Raghad | Not started |
| Merge branch `omar` into `main` | Omar | Pushed Dec 15, waiting for merge |

## Working choices to confirm at kickoff

Used in the Phase 2 documents as [Assumption]. Each becomes a D-row when confirmed.


| Proposal | Where |
|---|---|
| Additions A1 dynamic baselines, A2 evidence trail UI, A3 impact view, A4 auto postmortem; alerting and SSE moved to a later phase | Execution Plan §1.2, §1.3 |
| Detection is symptom-based from the HTTP uptime probe (Prometheus), not from traces | P2 Baseline §4.2 |
| HTTP uptime probe joins the 1 s scrape set | P2 Baseline §2 row 7 |
| Back-end writes Phase 2 tables with EF Core (still database-first, no migrations); two background loops | P2 Baseline §2 rows 1 to 3 |
| `sla_daily` table: one SLA row per day, because Prometheus keeps 7 days | P2 Baseline §4.1, §4.7 |
| `app_user` instead of `users` (reserved word) | P2 Baseline §4.1 |
| `analyzer.kind: manual` in `contracts/ai/analysis-result.schema.json` | P2 Baseline §4.6; Execution Plan §3 |
| Invalid AI answers are stored and not retried | P2 Baseline §4.6 |
| `quiet_before_s` 300 → 420 (or a 240 s baseline) | P2 Baseline §4.9 |
| New error codes `unauthorized`, `forbidden`, `unknown_incident`, `evidence_not_ready` | P2 Baseline §5; `/contracts/openapi-v1.1-draft.yaml` |
| `POST /api/analysis` takes `{incident_id, analyzer}` instead of a bundle | `/contracts/openapi-v1.1-draft.yaml`; the v1.0 placeholder said "evidence bundle in, ranked suspects out" |

## Risks

| Risk | Action |
|---|---|
| Fault 5 (DNS) cannot be evaluated: checkout uses the DB IP | NW-11 in Stage 1 |
| No HTTP uptime probe: uptime, SLA and detection depend on it | NW-10 in Stage 0 |
| Faults 6 and 7 without CPU limits | NW-12 |
| `quiet_before_s` shorter than the bundle baseline | Decide in Stage 0 (P2 Baseline §4.9) |
| AI model not chosen | AI-2 in Stage 0 |

*Next update: at the kickoff gate.*
