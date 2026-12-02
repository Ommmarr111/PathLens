# Decision log

One row per decision. The detailed technical decisions are in `architecture/PathLens Phase 1 Technical Baseline.md`. This log records decisions and later changes.

| ID | Date | Decision | Why | Reference |
|---|---|---|---|---|
| D-001 | 2026-12-01 | The Technical Baseline v1.2 is the technical reference for Phase 1 | One agreed basis for all work | `architecture/PathLens Phase 1 Technical Baseline.md` |
| D-002 | 2026-12-01 | One monorepo with the layout in `README.md` | One `docker compose up`, one contract, one CI | Proposal §4, §7; Execution Plan DO-1 |
| D-003 | 2026-12-01 | API contract v1.0 agreed. Changes need a `contract-change` PR approved by the back-end lead | Front-end and back-end build against the same contract | `/contracts/openapi.yaml`; Execution Plan §6 |
| D-004 | 2026-12-01 | Proposal v2.1, Execution Plan v1.1 and Metrics.md in `/docs` are the current versions | The repository is the team's source of truth | `/docs` |
| D-005 | 2026-12-01 | `topology.yaml` lives only in `/lab` and is never edited | It matches the built lab | Technical Baseline §1 |
| D-006 | 2026-12-02 | `UtilisationCalculator` and `ValueStatus` (Domain) are built in T-03 instead of T-15 | T-03 needs one Domain unit test and the Domain is otherwise empty; the formula is fully specified, so the scope does not change | Backend Implementation Guidelines §8, §17; Technical Baseline §4.3 |
| D-007 | 2026-12-02 | Tests use xUnit v3 3.2.2 through VSTest (`Microsoft.NET.Test.Sdk` 18.0.2, `xunit.runner.visualstudio` 3.1.5). xUnit 4.x is not used in Phase 1 | Matches "xUnit + test runner + Microsoft.NET.Test.Sdk"; 4.x changes how `dotnet test` runs on the .NET 10 SDK | Backend Implementation Guidelines §5 |
| D-008 | 2026-12-02 | Back-end images `sdk:10.0.404-alpine3.24` (build) and `aspnet:10.0.15-alpine3.24` (runtime); `global.json` pins the .NET 10 SDK (`10.0.100`, `latestFeature`) | Pinned tags; Alpine's BusyBox has `wget` for the `/healthz` HEALTHCHECK without extra packages | Backend Implementation Guidelines §13; Technical Baseline §4.6 |
| D-009 | 2026-12-02 | One copy of each document at the paths in `README.md`. Branches are `<name>/<TaskID>-short-name`; only Omar merges into `main` after one approval | The v1.2 docs merge had left a second copy under `/docs/docs`, `/docs/contracts` and `/docs/.github`, with older branch rules | `README.md`; Execution Plan §6; Backend Implementation Guidelines §4, §15 |
| D-010 | 2026-12-02 | Back-end work stays on one branch, `omar`, merged into `main` with a merge commit and no approval. Commit messages describe the change without task IDs. Other members keep one branch per task with one approval | Omar owns the back-end; one branch is simpler and nobody waits on back-end reviews | Backend Implementation Guidelines §4, §15; Execution Plan §6; `README.md` |
| D-011 | 2026-12-02 | `PathLens.Infrastructure` uses `<FrameworkReference Include="Microsoft.AspNetCore.App" />` for options, configuration, DI and later `HttpClient` extensions | It is the ASP.NET Core shared framework, not a NuGet package, so the §5 package list does not change | Backend Implementation Guidelines §3, §5 |
