-- PathLens platform database: schema (Baseline §4.1, §6; decisions.md D-021).
-- Plain SQL, no EF migrations. Run order: 001_schema.sql, 002_seed.sql, 003_topology_path.sql.
-- The back-end reads these tables only (EF Core database-first, Guidelines §9.1).

BEGIN;

CREATE TABLE node (
    id   text PRIMARY KEY CHECK (id ~ '^[A-Za-z0-9._-]{1,64}$'),   -- OpenAPI NodeId
    type text NOT NULL CHECK (type IN ('router', 'host'))
);

CREATE TABLE interface (
    id      text PRIMARY KEY,
    node_id text NOT NULL REFERENCES node (id),
    ifname  text NOT NULL CHECK (ifname ~ '^[A-Za-z0-9._-]+$'),
    ip      inet NOT NULL UNIQUE,
    UNIQUE (node_id, ifname),
    CHECK (id = node_id || ':' || ifname)                          -- OpenAPI InterfaceId
);

CREATE TABLE link (
    id             text PRIMARY KEY CHECK (id ~ '^L[0-9]+$'),       -- OpenAPI LinkId
    a_interface_id text NOT NULL UNIQUE REFERENCES interface (id),
    b_interface_id text NOT NULL UNIQUE REFERENCES interface (id),
    capacity_mbps  integer NOT NULL CHECK (capacity_mbps > 0),
    subnet         cidr,
    CHECK (a_interface_id <> b_interface_id)
);

CREATE TABLE service (
    name    text PRIMARY KEY,
    node_id text NOT NULL REFERENCES node (id)
);

-- The only way to turn an outside name (container name, IP, peer address) into a node ID.
-- Exact and case-sensitive (Baseline §4.1).
CREATE TABLE alias (
    alias   text PRIMARY KEY,
    node_id text NOT NULL REFERENCES node (id)
);

-- One row per seed.
CREATE TABLE topology_meta (
    version_label text,
    source_hash   text NOT NULL,
    loaded_at     timestamptz NOT NULL DEFAULT now()
);

COMMIT;
