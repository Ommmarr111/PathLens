# Decision log

One entry per decision. Format: **ID · date · decision · why · decided by · reference**.
Detailed technical decisions DEC-01..DEC-49 live in `architecture/PathLens Phase 1 Technical Baseline.md`. This log records the decisions themselves and any later changes.

| ID | Date | Decision | Why | Decided by | Reference |
|---|---|---|---|---|---|
| D-001 | 2026-12-01 | Adopt the Phase 1 Technical Baseline v1.1 (DEC-01..DEC-49, FC-1..FC-6) as the technical reference | One agreed basis for implementation | Architect; direction approved by Omar | `architecture/PathLens Phase 1 Technical Baseline.md` |
| D-002 | 2026-12-01 | One monorepo with the layout in `README.md` | One `docker compose up`, one contract, one CI | Architect | Proposal §4, §7; Plan DO-1, §6 |
| D-003 | 2026-12-01 | OpenAPI v1.0 authored by the architect; Raghad and Abdaltwab review compatibility; freeze Thu Dec 3 | Contract-first; fixed freeze date | Architect; ownership approved by Omar | `/contracts/openapi.yaml`; Baseline FC-5 |
| D-004 | 2026-12-01 | Proposal v2.1, Execution Plan v1.1 and Metrics.md (updated per the Doc Sync checklist) are the master copies in `/docs` | The repository is the team's source of truth | Architect; Omar | `/docs` |
| D-005 | 2026-12-01 | `topology.yaml` lives only in `/lab` and is never edited | It reflects the built lab | Omar | Baseline §1 |
