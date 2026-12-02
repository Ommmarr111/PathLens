# PathLens

Network-aware application monitoring and root cause analysis (graduation project 2026-2027).
PathLens correlates application traces with network telemetry on one topology graph and measures its diagnostic accuracy with fault injection.

**Status:** Phase 1 has started (deadline Jan 1, 2027). The repository holds the structure and the planning documents. Application code is added task by task.

## Repository layout

| Path | Contents | Owner |
|---|---|---|
| `/backend` | PathLens back-end (ASP.NET Core) | Omar |
| `/demo/checkout` | Checkout demo app (ASP.NET Core + PostgreSQL) | Omar |
| `/frontend` | React UI | Abdaltwab |
| `/contracts` | `openapi.yaml` (API contract), `span-attributes.md`, `/ai` (Phase 2 AI contracts) | Omar (`/ai`: Raghad) |
| `/db/platform` | Platform PostgreSQL schema scripts (numbered) | Raghad |
| `/db/demo` | Demo database script | Omar |
| `/lab` | Lab Compose, shaping, lab-check, `topology.yaml` | George |
| `/ops` | OTel Collector, Tempo, Prometheus config, Grafana as code | Ali, George |
| `/scripts` | Python helpers: topology loader, seed, synthetic span generator | George, Raghad |
| `/docs` | Project documents, decision log, lab-check results | Omar |
| `/compose.yaml` | Top-level `docker compose up` (added in DO-9) | Ali |

## Where to find things

| What | Where |
|---|---|
| Lab topology (fixed, never edited) | `/lab/topology.yaml` |
| API contract v1.0 | `/contracts/openapi.yaml` |
| Technical decisions | `/docs/architecture/PathLens Phase 1 Technical Baseline.md` |
| Back-end coding rules | `/docs/architecture/PathLens Backend Implementation Guidelines.md` |
| Scope, plan, network answers | `/docs/PathLens Proposal.md`, `/docs/PathLens Phase 1 Execution Plan.md`, `/docs/Metrics.md` |
| Decision log | `/docs/decisions.md` |
| Lab-check results | `/docs/verification.md` |
| Tasks | GitHub Project board |

## How we work

- **Never push to `main`.**
- **Branches:** one per task, named `<name>/<TaskID>-short-name`. Back-end work stays on one branch, `omar`.
  - Names: `omar`, `raghad`, `abdaltwab`, `george`, `ali`.
  - Example: `abdaltwab/FE-1-react-skeleton`.
- **Merging:** only Omar merges into `main`, after one approval from another team member. Back-end work (Omar) needs no approval.
- **Pull requests:**
  - one purpose each
  - about 300 changed lines at most
  - reviewed within 24 hours
  - CODEOWNERS decides who reviews
- **API contract changes:** a PR with the `contract-change` label, approved by the back-end lead.
- **Secrets:** never commit secrets or `.env` files. Use `.env.example`.
- **Blocked for more than a day?** Say so in the group and name who you are waiting for.

## How to run

Not available yet. The Phase 1 target is one `docker compose up` from the repository root.

## Team

Omar Ahmed (back-end lead, integrator) · Raghad Soliman (data, contracts, AI) · Abdaltwab Sayed (front-end) · George Amged (network, lab) · Ali Mohamed (network, DevOps)
