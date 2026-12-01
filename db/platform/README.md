# Platform database

Numbered plain-SQL scripts (`001_topology.sql`, `002_topology_path.sql`, ...). Applied in order by the top-level Compose: schema, then seed, then path function. No EF migrations. Owner: Raghad.

Phase 1 tables: node, interface, link, service, alias, topology_meta (Technical Baseline §6). users and incidents are added in Phase 2.
