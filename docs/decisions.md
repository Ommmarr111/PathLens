# Decision log

One row per decision. The detailed technical decisions are in `architecture/PathLens Phase 1 Technical Baseline.md`. This log records decisions and later changes.

| ID | Date | Decision | Why | Reference |
|---|---|---|---|---|
| D-001 | 2026-12-01 | The Technical Baseline v1.2 is the technical reference for Phase 1 | One agreed basis for all work | `architecture/PathLens Phase 1 Technical Baseline.md` |
| D-002 | 2026-12-01 | One monorepo with the layout in `README.md` | One `docker compose up`, one contract, one CI | Proposal §4, §7; Execution Plan DO-1 |
| D-003 | 2026-12-01 | API contract v1.0 agreed. Changes need a `contract-change` PR approved by the back-end lead | Front-end and back-end build against the same contract | `/contracts/openapi.yaml`; Execution Plan §6 |
| D-004 | 2026-12-01 | Proposal v2.1, Execution Plan v1.1 and Metrics.md in `/docs` are the current versions | The repository is the team's source of truth | `/docs` |
| D-005 | 2026-12-01 | `topology.yaml` lives only in `/lab` and is never edited | It matches the built lab | Technical Baseline §1 |
| D-009 | 2026-12-02 | One copy of each document at the paths in `README.md`. Branches are `<name>/<TaskID>-short-name`; only Omar merges into `main` after one approval | The v1.2 docs merge had left a second copy under `/docs/docs`, `/docs/contracts` and `/docs/.github`, with older branch rules | `README.md`; Execution Plan §6; Backend Implementation Guidelines §4, §15 |
