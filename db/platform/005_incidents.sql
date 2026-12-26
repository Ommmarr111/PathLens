-- PathLens platform database: incidents, evidence bundles, analyses (Phase 2; P2 Baseline §4.1,
-- §4.3; Guidelines Phase 2 Addendum §4). Plain SQL, no EF migrations. Runs after 004_users.sql.
-- The back-end writes these tables.

BEGIN;

CREATE TABLE incident (
    incident_id         text PRIMARY KEY CHECK (incident_id ~ '^[A-Za-z0-9._-]{1,64}$'),  -- OpenAPI IncidentId
    affected_service    text NOT NULL,  -- no foreign key: an incident outlives the network it was on (D-091)
    symptom_kind        text NOT NULL CHECK (symptom_kind IN ('slow', 'errors', 'unavailable')),
    symptom_description text NOT NULL,
    status              text NOT NULL CHECK (status IN ('open', 'resolved')),
    opened_at           timestamptz NOT NULL,
    resolved_at         timestamptz,
    detector            text NOT NULL CHECK (detector IN ('static', 'dynamic')),           -- OpenAPI Detector.name
    detector_version    text NOT NULL,
    -- resolved_at is null while open, and later than opened_at once resolved.
    CHECK ((status = 'open' AND resolved_at IS NULL)
        OR (status = 'resolved' AND resolved_at IS NOT NULL AND resolved_at > opened_at))
);

-- At most one open incident per service, enforced by the database (Addendum §4).
-- status is in the key on purpose: with affected_service alone, EF scaffolding reads the index as
-- "one incident per service" and generates a one-to-one navigation. Same rule, since the filter
-- keeps only status = 'open'.
CREATE UNIQUE INDEX incident_one_open_per_service ON incident (affected_service, status) WHERE status = 'open';

-- Incident list and MTTR filter on opened_at / resolved_at.
CREATE INDEX incident_opened_at ON incident (opened_at);
CREATE INDEX incident_resolved_at ON incident (resolved_at);

-- The bundle exactly as sent to the analyzers. One per incident (P2 Baseline §4.3).
CREATE TABLE evidence_bundle (
    bundle_id   text PRIMARY KEY CHECK (bundle_id <> ''),
    incident_id text NOT NULL UNIQUE REFERENCES incident (incident_id),
    created_at  timestamptz NOT NULL,
    body        jsonb NOT NULL
);

-- Every answer of every analyzer, including invalid AI answers (P2 Baseline §1 principle 5).
CREATE TABLE analysis (
    analysis_id      text PRIMARY KEY CHECK (analysis_id <> ''),
    incident_id      text NOT NULL REFERENCES incident (incident_id),
    bundle_id        text NOT NULL REFERENCES evidence_bundle (bundle_id),
    analyzer_kind    text NOT NULL CHECK (analyzer_kind IN ('rules', 'ai', 'manual')),
    analyzer_name    text,
    analyzer_version text,
    model            text,
    valid            boolean NOT NULL,
    errors           jsonb NOT NULL DEFAULT '[]'::jsonb,   -- check failures; empty when valid
    raw_output       text,                                 -- the raw answer when it is not JSON
    status           text CHECK (status IN ('ok', 'insufficient_evidence')),
    layer            text CHECK (layer IN ('application', 'database', 'dns', 'network')),
    duration_ms      double precision CHECK (duration_ms >= 0),
    produced_at      timestamptz,
    stored_at        timestamptz NOT NULL DEFAULT now(),
    body             jsonb,                                -- null only when the answer could not be parsed
    CHECK (valid = false OR body IS NOT NULL),
    CHECK (body IS NOT NULL OR raw_output IS NOT NULL)
);

CREATE INDEX analysis_incident ON analysis (incident_id, stored_at);

COMMIT;
