-- PathLens platform database: schema (Baseline §4.1, §6; decisions.md D-021).
-- Plain SQL, no EF migrations. Run order: 001_schema.sql, 002_seed.sql, 003_topology_path.sql.
-- The back-end writes these tables in one place only, when it loads another topology file (D-091).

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

-- What PathLens watches in this network: the `monitoring` section of the file (D-091). No row = nothing is watched.
CREATE TABLE monitoring (
    service       text PRIMARY KEY REFERENCES service (name),
    client_node   text NOT NULL REFERENCES node (id),              -- the users' side: the HTTP probe starts here
    database_node text REFERENCES node (id),                       -- null: the service calls no database
    dns_node      text REFERENCES node (id)                        -- null: the network has no resolver
);

-- One row per load; the newest one describes the topology that is stored now.
CREATE TABLE topology_meta (
    version_label text,
    source_hash   text NOT NULL,
    loaded_at     timestamptz NOT NULL DEFAULT now(),
    source        text NOT NULL DEFAULT 'file' CHECK (source IN ('file', 'upload'))
);

COMMIT;
