-- PathLens platform database: one SLA row per UTC day and service (Phase 2, BE-19; P2 Baseline §4.1, §4.7).
-- Prometheus keeps 7 days, so a longer SLA period needs these rows. Runs after 005_incidents.sql.
-- The back-end writes this table once a day; a row does not change afterwards.

BEGIN;

CREATE TABLE sla_daily (
    day                date NOT NULL,                       -- UTC day
    service            text NOT NULL,                       -- no foreign key, as in incident (D-091)
    uptime_pct         double precision CHECK (uptime_pct BETWEEN 0 AND 100),
    uptime_status      text NOT NULL CHECK (uptime_status IN ('ok', 'no_data')),
    probe_samples      bigint NOT NULL CHECK (probe_samples >= 0),
    incidents_opened   integer NOT NULL CHECK (incidents_opened >= 0),
    incidents_resolved integer NOT NULL CHECK (incidents_resolved >= 0),
    mttr_s             double precision CHECK (mttr_s >= 0),
    computed_at        timestamptz NOT NULL,
    PRIMARY KEY (day, service),
    -- A day without probes has no uptime, never 0 %.
    CHECK ((uptime_status = 'ok' AND uptime_pct IS NOT NULL AND probe_samples > 0)
        OR (uptime_status = 'no_data' AND uptime_pct IS NULL AND probe_samples = 0)),
    -- MTTR is the mean over the incidents resolved that day.
    CHECK ((mttr_s IS NULL) = (incidents_resolved = 0))
);

COMMIT;
