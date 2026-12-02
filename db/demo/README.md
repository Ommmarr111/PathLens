# Demo database

The checkout app's own PostgreSQL instance. Owner: Omar. The PathLens back-end never connects to it (Baseline §4.2).

`001_demo.sql` creates:

- `products` (`id`, `name`, `price`) with five seed products
- `orders` (`id`, `product_id`, `quantity`, `unit_price`, `created_at`)
- the `pg_stat_statements` extension

It runs once on an empty database (for example from `docker-entrypoint-initdb.d` in Compose). There are no EF migrations.

The test `DemoDatabaseScriptTests` (back-end integration tests) runs the script on a real PostgreSQL container. It is skipped when Docker is not running.

## Server settings for the database-time spike (for Ali: DO-6, V7, V14, V15)

These are PostgreSQL server settings for the demo instance, not SQL in the script. They are general PostgreSQL knowledge, not lab results: **check each one against the PostgreSQL docs for the version installed (V7)**, and record the real values in `/docs/verification.md`.

| Setting | Value | Why |
|---|---|---|
| `shared_preload_libraries` | `'pg_stat_statements'` | `pg_stat_statements` only collects data when loaded at server start (V7, V15). Needs a restart |
| `logging_collector` | `on` | Writes log files that the back-end can read |
| `log_destination` | `'jsonlog'` | JSON log lines (PostgreSQL 15 or later) (V14) |
| `log_min_duration_statement` | `0` | Logs every statement with its duration (Proposal §7.1). Turn on for spike step S2 and later only if B is chosen |
| `log_directory`, `log_filename` | to be agreed | The directory is mounted read-only into the back-end (`ServerTime:PgLog:Directory`) |
| `log_rotation_age`, `log_rotation_size`, `log_truncate_on_rotation` | to be measured in spike step S4 | Rotation must keep at least 60 minutes of log within the disk budget (Baseline §7.3, criterion 3) |
| `log_timezone` | `'UTC'` | Assumption: one time zone for log times and span times (V19) |

The checkout app connects to `10.0.6.10` so that database traffic crosses R2, R1 and R3 (Baseline §4.5).
