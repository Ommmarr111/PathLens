# PathLens — Phase 2 Status

**Updated: Tue Dec 22, 2026 · Updated at every Thursday gate**

Live task tracking is on the GitHub Project board. Decisions are in `/docs/decisions.md`. This file is a short weekly snapshot.

## Summary

| Item | State |
|---|---|
| Phase 1 | Closed Dec 12: every goal met [Confirmed, decisions D-040 to D-044] |
| Stage | Stage 0 to 2: back-end work that needs no lab change is done first |
| Deadline | Jan 1, 2027 (D-084) |
| Phase 2 documents | Approved by Omar Dec 15, merged to `main` (PR #40): Execution Plan v1.0, Technical Baseline v1.0, Guidelines addendum v1.0, `/contracts/openapi-v1.1-draft.yaml` (validated as OpenAPI 3.0.3), decisions D-045 to D-050; D-051 to D-054 added Dec 18 |
| Code | On `omar`: BE-11 tables (D-057), BE-14 JWT login (D-058), BE-15 evidence builder (D-060), BE-16 rule engine v1 (D-061), BE-17 `POST /api/analysis` for `rules` (D-062; `ai` waits on AI-4), BE-9 detection values (D-070), BE-12 detector and `GET /api/incidents` (D-072), BE-13 uptime and MTTR (D-073), BE-18 rule engine v2 (D-074), BE-19 daily SLA job, report and CSV export (D-075), BE-20 end-to-end test with one fault (D-076). BE-10 waits on the review by Abdaltwab and Raghad. NW-10 HTTP uptime probe (D-063) and NW-11 DNS on the request path with its probe (D-064), NW-12 CPU limits (D-065), NW-13 fault runner (D-067), DO-10 Tempo in Grafana (D-068); NW-14 all 14 scenarios confirmed (D-071), NW-15 first result in `docs/evaluation/burst-resolution` (repeat on the NW-16 batch) |
| Lab checks V21 to V30 | V21 to V24 passed on the CI lab, V25 on a local lab (Dec 22) |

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
| Agree the deadline with the team | Omar, team | Jan 1, 2027 (Omar, Dec 24; D-084) |
| Split NW tasks between George and Ali | George, Ali | [Pending] |
| AI model shortlist (AI-2) | Raghad | Not started |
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
| AI model not chosen | AI-2 in Stage 0 |

*Next update: at the kickoff gate.*
