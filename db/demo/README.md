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
`database` service in `ops/tracing/compose.checkout.yaml`; the lab's database needs the same settings
(George, with the lab Compose). Checked with real log lines on PostgreSQL 16 (local) and on the
`postgres:17-alpine` image in the CI job "Trace flow" (`.github/scripts/pg-log-check.sh`).

| Setting | Value | Why |
|---|---|---|
| `shared_preload_libraries` | `pg_stat_statements` | `pg_stat_statements` only collects data when loaded at server start (V7, V15) |
| `logging_collector` | `on` | Needed for `jsonlog` |
| `log_destination` | `jsonlog` | JSON log lines (PostgreSQL 15 or later) (V14) |
| `log_directory` | `/var/log/postgresql` | Volume `demo-db-log`, mounted read-only into the back-end at `/pg-log` (`ServerTime:PgLog:Directory`) |
| `log_filename` | `postgresql-%H.log` | PostgreSQL replaces `.log` with `.json` for the JSON log, so the files are `postgresql-00.json` … `postgresql-23.json` |
| `log_rotation_age`, `log_rotation_size`, `log_truncate_on_rotation` | `60`, `0`, `on` | A new file every hour, each overwritten a day later: at least 60 minutes are always kept (Baseline §7.3, criterion 3). Spike step S4 measures the size; if 24 hours do not fit the disk budget, this changes |
| `log_file_mode` | `0644` | The default `0600` lets only `postgres` read; the back-end runs as another user |
| `log_timezone` | `UTC` | One time zone for log times and span times (V19) |
| `log_min_duration_statement` | `${DEMO_DB_LOG_MIN_DURATION_MS}`, default `-1` (off) | `0` logs every statement with its duration (Proposal §7.1). Off for spike step S1, `0` for S2, and later only if B is chosen. CI sets `0` |

To switch statement logging on or off: set `DEMO_DB_LOG_MIN_DURATION_MS` in `.env`, then
`docker compose --profile no-lab up -d database`. The container is recreated, so the demo data starts
again from `001_demo.sql`; the log volume is kept.

What a log line looks like (PostgreSQL 16, local test, one line):

```json
{"timestamp":"2026-12-04 17:21:24.614 UTC","user":"checkout","dbname":"postgres","pid":264,"remote_host":"[local]","session_id":"6b12f694.108","line_num":1,"ps":"SELECT","session_start":"2026-12-04 17:21:24 UTC","vxid":"3/0","txid":0,"error_severity":"LOG","message":"duration: 10.630 ms  statement: /* pathlens trace_id=0af7651916cd43dd8448eb211c80319c span_id=b7ad6b7169203331 */ SELECT pg_sleep(0.01)","application_name":"psql","backend_type":"client backend","query_id":-11391618518959119}
```

Notes for T-17b (only if BE-3 passes):

- There is no separate statement or duration key: both are in `message`, as `duration: <ms> ms  statement: <SQL>`, and the trace comment is at the start of the SQL.
- `timestamp` has millisecond precision, so the "inside the span" check (Baseline §7.3, check 3) has a 1 ms tolerance (V19).
- `query_id` is filled because `pg_stat_statements` is loaded; it can join a log line to its `pg_stat_statements` row.
- `docker compose logs database` shows almost nothing: after start-up the server writes only to the JSON log.

The checkout app connects to `10.0.6.10` so that database traffic crosses R2, R1 and R3 (Baseline §4.5).
