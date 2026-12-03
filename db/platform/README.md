# Platform database

Numbered plain-SQL scripts, applied in this order on an empty database (Baseline §4.1, §6). No EF migrations.

| Script | Contents |
|---|---|
| `001_schema.sql` | Tables `node`, `interface`, `link`, `service`, `alias`, `topology_meta`, with the constraints of Baseline §6 and the OpenAPI ID formats |
| `002_seed.sql` | **Generated** from `/lab/topology.yaml` by `/scripts/platform_seed.py`. Do not edit by hand |
| `003_topology_path.sql` | `topology_path(src_node, dst_node)`: the ordered hops of the shortest path; only routers are transit nodes; no loops |

Regenerate the seed after any change to the generator (topology.yaml itself is fixed, D-005):

```
python3 scripts/platform_seed.py lab/topology.yaml --version-label v6 > db/platform/002_seed.sql
```

The generator and the seed both fail on the Baseline §4.1 errors (duplicate ID, IP or alias; interface ID not `node:ifname`; IP outside its link subnet; `interfaces[].link` not matching `links[].a/b`; an interface used by two links), and also when a link's `a` end is not a router interface.

CI (job "Platform database") checks that the seed is up to date and that `backend/src/PathLens.Infrastructure/Persistence/Scaffolded` is exactly what `dotnet ef dbcontext scaffold` generates from these scripts.

Phase 1 tables only. `users` and `incidents` are added in Phase 2. Written by Omar on Dec 3 (decisions.md D-021).
