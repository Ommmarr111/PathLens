# Demo database

The checkout app's own PostgreSQL instance. Owner: Omar. The PathLens back-end never connects to it (Baseline §4.2).

`001_demo.sql` creates:

- `products` (`id`, `name`, `price`) with five seed products
- `orders` (`id`, `product_id`, `quantity`, `unit_price`, `created_at`)
- the `pg_stat_statements` extension

It runs once on an empty database (for example from `docker-entrypoint-initdb.d` in Compose). There are no EF migrations.

The test `DemoDatabaseScriptTests` (back-end integration tests) runs the script on a real PostgreSQL container. It is skipped when Docker is not running.

## Server settings for the database-time spike (DO-6, decisions.md D-026)

These are PostgreSQL server settings, not SQL in the script. In the no-lab Compose they are set on the
`database-nolab` service in `ops/tracing/compose.checkout.yaml`; the lab's database needs the same settings
(George, with the lab Compose). Checked with real log lines on PostgreSQL 16 (local) and on the
`postgres:17-alpine` image in the CI job "Trace flow" (`.github/scripts/pg-log-check.sh`).

| Setting | Value | Why |
|---|---|---|
| `shared_preload_libraries` | `pg_stat_statements` | `pg_stat_statements` only collects data when loaded at server start (V7, V15) |
| `logging_collector` | `on` | Needed for `jsonlog` |
| `log_destination` | `jsonlog` | JSON log lines (PostgreSQL 15 or later) (V14) |
| `log_directory` | `/var/log/postgresql` | Volume `demo-db-log`, mounted read-only into the back-end at `/pg-log` (`ServerTime:PgLog:Directory`) |
| `log_filename` | `postgresql-%H.log` | PostgreSQL replaces `.log` with `.json` for the JSON log, so the files are `postgresql-00.json` … `postgresql-23.json` |
| `log_rotation_age`, `log_rotation_size`, `log_truncate_on_rotation` | `60`, `0`, `on` | A new file every hour. The `database-log-cleanup` service deletes files last written more than 125 minutes ago, so 2 to 3 hours are kept (at most 4 files): always at least 60 minutes (Baseline §7.3, criterion 3), and about 244 MB at 5 checkout requests per second (BE-3, `docs/be-3-server-ms.md`) |
| `log_parameter_max_length` | `0` | No parameter values in the log: smaller, and no order data in it |
| `log_file_mode` | `0644` | The default `0600` lets only `postgres` read; the back-end runs as another user |
| `log_timezone` | `UTC` | One time zone for log times and span times (V19) |
| `log_min_duration_statement` | `${DEMO_DB_LOG_MIN_DURATION_MS}`, default `-1` (off) | `0` logs every statement with its duration (Proposal §7.1). BE-3 kept C (D-027), so it stays off; `0` only for a spike re-run. The CI check sets `0` |

To switch statement logging on or off: set `DEMO_DB_LOG_MIN_DURATION_MS` in `.env`, then
`docker compose --profile no-lab up -d database-nolab`. The container is recreated, so the demo data starts
again from `001_demo.sql`; the log volume is kept.

What a real checkout log line looks like (`postgres:17-alpine`, PostgreSQL 17.12, CI run 47386392661, one line):

```json
{"timestamp":"2026-12-04 17:24:25.869 UTC","user":"checkout","dbname":"checkout","pid":141,"remote_host":"172.19.0.7","remote_port":32918,"session_id":"6b12f749.8d","line_num":28,"ps":"INSERT","session_start":"2026-12-04 17:24:25 UTC","vxid":"10/15","txid":753,"error_severity":"LOG","message":"duration: 0.178 ms  execute <unnamed>: /* pathlens trace_id=c093c6ec9ce6dcea32906ebf86bf9ffc span_id=a73c6432919c36b1 */ INSERT INTO orders (product_id, quantity, unit_price)\nVALUES ($1, $2, $3)\nRETURNING id, created_at","detail":"Parameters: $1 = '2', $2 = '1', $3 = '19.99'","backend_type":"client backend","query_id":8167701210673771348}
```

Notes for T-17b (only if BE-3 passes):

- There is no separate statement or duration key: both are in `message`. checkout uses Npgsql's extended protocol, so the line reads `duration: <ms> ms  execute <unnamed>: <SQL>` (a simple query from `psql` reads `statement:` instead), and the trace comment is at the start of the SQL. **Each checkout statement gives three lines with the same trace comment: `parse`, `bind` and `execute`, each with its own duration** (CI run 47387015027: 0.158, 0.032 and 0.145 ms, all three stamped `17:27:39.057`). Baseline §7.3 check 2 expects exactly one entry per span, so the spike (BE-3) must decide what B counts as `server_ms` (only `execute`, or the sum of the three) before T-17b. Open question, not decided here.
- The example line above still has `detail` with the parameter values; `log_parameter_max_length=0` (added after it) removes them.
- `pg_stat_statements` keeps the first statement text it saw, trace comment included, but groups all calls of the same statement in one row.
- `timestamp` has millisecond precision, so the "inside the span" check (Baseline §7.3, check 3) has a 1 ms tolerance (V19).
- `query_id` is filled because `pg_stat_statements` is loaded; it can join a log line to its `pg_stat_statements` row.
- `docker compose logs database-nolab` shows almost nothing: after start-up the server writes only to the JSON log.

The checkout app connects to `10.0.6.10` so that database traffic crosses R2, R1 and R3 (Baseline §4.5).
