# Platform database

Numbered plain-SQL scripts, applied in this order on an empty database (Baseline §4.1, §6). No EF migrations.

| Script | Contents |
|---|---|
| `001_schema.sql` | Tables `node`, `interface`, `link`, `service`, `alias`, `monitoring`, `topology_meta`, with the constraints of Baseline §6 and the OpenAPI ID formats |
| `002_seed.sql` | **Generated** from `/lab/topology.yaml` by `/scripts/platform_seed.py`. Do not edit by hand |
| `003_topology_path.sql` | `topology_path(src_node, dst_node)`: the ordered hops of the shortest path; only routers are transit nodes; no loops |
| `004_users.sql` | Phase 2: table `app_user` (D-054) |
| `005_incidents.sql` | Phase 2: tables `incident` (at most one open per service), `evidence_bundle` (one per incident), `analysis` (every answer, invalid AI answers too) |
| `006_sla.sql` | Phase 2: table `sla_daily`, one row per UTC day and service (BE-19, D-075) |

Regenerate the seed after any change to `topology.yaml` or the generator:

```
python3 scripts/platform_seed.py lab/topology.yaml > db/platform/002_seed.sql
```

The generator and the seed both fail on the Baseline §4.1 errors (duplicate ID, IP or alias; interface ID not `node:ifname`; IP outside its link subnet; `interfaces[].link` not matching `links[].a/b`; an interface used by two links), and also when a link's `a` end is not a router interface or `monitoring` names something that is not in the file. The back-end checks a file with the same rules (`TopologyFileCheck`).

CI (job "Platform database") checks that the seed is up to date and that `backend/src/PathLens.Infrastructure/Persistence/Scaffolded` is exactly what `dotnet ef dbcontext scaffold` generates from these scripts.

The back-end replaces the topology tables as a whole, in one transaction, when it loads another topology file (`TopologyStore`, D-091); nothing else writes them. It also writes the Phase 2 tables (004 to 006; Phase 2 Addendum §4). Written by Omar on Dec 3 (decisions.md D-021); Phase 2 tables added Dec 18 (BE-11, D-057).

## An existing database

After a script change, a running stack needs a new database volume: `docker compose down -v`, then up again. To keep the stored incidents and SLA days, run the script of the change in `upgrades/` instead (safe to run twice). For a database made before D-091:

```
docker compose exec platform-db psql -U platform -d platform -v ON_ERROR_STOP=1 -f /docker-entrypoint-initdb.d/upgrades/any-network.sql
```

A new script that only adds tables can also be run as it is. For `006_sla.sql`:

```
docker compose exec platform-db psql -U platform -d platform -v ON_ERROR_STOP=1 -f /docker-entrypoint-initdb.d/006_sla.sql
```
