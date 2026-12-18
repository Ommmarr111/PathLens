-- PathLens platform database: users (Phase 2; P2 Baseline §4.1, §4.8; decisions.md D-054).
-- Plain SQL, no EF migrations. Runs after 003_topology_path.sql.
-- Named app_user because "user" is a reserved word in PostgreSQL.
-- Rows are created by the back-end at start-up from environment variables when the table is empty.

BEGIN;

CREATE TABLE app_user (
    username      text PRIMARY KEY CHECK (username <> ''),
    password_hash text NOT NULL CHECK (password_hash <> ''),
    role          text NOT NULL CHECK (role IN ('admin', 'viewer')),
    created_at    timestamptz NOT NULL DEFAULT now()
);

COMMIT;
