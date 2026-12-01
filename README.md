# PathLens

Network-aware application monitoring and root cause analysis (graduation project 2026-2027).
PathLens correlates application traces with network telemetry on one topology graph and measures its diagnostic accuracy with fault injection.

**Status (Dec 1, 2026):** Phase 1 has started. This commit contains the repository structure and the planning documents only. No application code is implemented yet.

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
| `/docs` | Project documents, decision log, verification results | Omar |
| `/compose.yaml` | Top-level `docker compose up` (to be added in DO-9) | Ali |

## Sources of truth

- **`/lab/topology.yaml`** is fixed and reflects the built lab. It exists only here. Do not copy or edit it.
- **`/contracts/openapi.yaml`** is the API contract. It is a v1.0 candidate until the freeze on Thu Dec 3, 2026. After the freeze, changes need the `contract-change` label, an architect decision and Omar's approval.
- **`/docs/decisions.md`** records every technical decision.
- **`/docs/verification.md`** records lab and infrastructure checks (V1-V20).
- **`/docs/architecture`** holds snapshots of the Technical Baseline and the Backend Implementation Guidelines.
- **Live task tracking** happens on the GitHub Project board.

## Working rules (Execution Plan §6)

- One purpose per PR, about 300 changed lines at most, reviewed within 24 hours.
- CODEOWNERS decide who reviews which folder (`.github/CODEOWNERS`).
- If you are blocked for more than a day, say so in the group and name who you are waiting for.
- Never commit secrets, `.env` files or real credentials. Use `.env.example`.

## How to run

Not available yet. The Phase 1 target is a single `docker compose up` from the repository root (DO-9).

## Team

Omar Ahmed (back-end lead, integrator) · Raghad Soliman (data, contracts, AI) · Abdaltwab Sayed (front-end) · George Amged (network, lab) · Ali Mohamed (network, DevOps)
