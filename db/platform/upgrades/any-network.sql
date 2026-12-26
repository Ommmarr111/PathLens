-- Brings a platform database made before D-091 to the scripts of today, and keeps its incidents and SLA days.
-- Running it twice does no harm. The back-end then loads /lab/topology.yaml by itself. From the repository root:
--   docker compose exec platform-db psql -U platform -d platform -v ON_ERROR_STOP=1 -f /docker-entrypoint-initdb.d/upgrades/any-network.sql
-- A new volume does not need it: the scripts of the folder above make everything, and this folder is not read then.

BEGIN;

-- 001_schema.sql
CREATE TABLE IF NOT EXISTS monitoring (
    service       text PRIMARY KEY REFERENCES service (name),
    client_node   text NOT NULL REFERENCES node (id),
    database_node text REFERENCES node (id),
    dns_node      text REFERENCES node (id)
);
ALTER TABLE topology_meta ADD COLUMN IF NOT EXISTS source text NOT NULL DEFAULT 'file' CHECK (source IN ('file', 'upload'));

-- 005_incidents.sql and 006_sla.sql: incidents and SLA days outlive the network they were on.
ALTER TABLE incident DROP CONSTRAINT IF EXISTS incident_affected_service_fkey;
ALTER TABLE sla_daily DROP CONSTRAINT IF EXISTS sla_daily_service_fkey;

COMMIT;

\ir ../003_topology_path.sql
