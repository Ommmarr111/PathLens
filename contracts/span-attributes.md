# Span attributes (checkout)

What the checkout app sends to Tempo, and what the PathLens back-end reads from it (Guidelines §9.3, §14). The back-end takes the attribute names from configuration (`Tempo:Attributes:*`), not from code.

**Status:** written from the checkout code and confirmed on real checkout traces in Tempo 2.10.1 (V10, CI job "Trace flow", Dec 3). On the lab, recheck that `server.address` is `10.0.6.10`.

## Resource

| Attribute | Value |
|---|---|
| `service.name` | `checkout` (the service name in `topology.yaml`) |

## Spans

| Span | Kind | Created by | Used by the back-end |
|---|---|---|---|
| HTTP request (`GET /products`, `POST /checkout`) | `SERVER` | ASP.NET Core instrumentation | No |
| One SQL statement | `CLIENT` | checkout's EF Core command interceptor (source `Checkout.Database`) | Yes: one trace record per span |

`GET /health` is not traced.

## DB CLIENT span

One span per SQL statement. `GET /products` makes one, `POST /checkout` makes two (`SELECT`, then `INSERT`), both children of the HTTP request span. The span starts just before the statement is sent and ends when its results have been read.

| Attribute | Example | Meaning | Back-end use |
|---|---|---|---|
| `db.system.name` | `postgresql` | Database system | Picks the DB CLIENT spans |
| `db.namespace` | `checkout` | Database name | None |
| `db.operation.name` | `SELECT`, `INSERT` | First keyword of the statement | None |
| `db.query.text` | `SELECT p.id, … FROM products …` | The statement, without the trace comment and without parameter values | None |
| `server.address` | `10.0.6.10` | Database host from the connection string | Peer (`to`), resolved through the alias table to `database` |
| `server.port` | `5432` | Database port | None |
| `error.type` | `Npgsql.PostgresException` | Only when the statement failed | None |

Names follow the OpenTelemetry database span conventions (stable). Span status is `ERROR` when the statement failed.

`client_ms` is the span duration (end − start).

## SQL comment

Every statement starts with:

```
/* pathlens trace_id=<32 hex> span_id=<16 hex> */
```

`trace_id` and `span_id` are the DB CLIENT span's own IDs, so a PostgreSQL log entry matches exactly one span (Baseline §4.2, §7.3 check 1). V13 confirms this on the lab.

## Configuration of the back-end (`Tempo:Attributes:*`)

| Key | Value |
|---|---|
| `Tempo:Attributes:DbSystem` | `db.system.name` |
| `Tempo:Attributes:PeerAddress` | `server.address` |

The key names are a proposal for the Tempo reader task and are decided there.

**Back-end settings (D-024):** `Tempo:Attributes:DbSystem` = `db.system.name`, `Tempo:Attributes:PeerAddress` = `server.address` (in `backend/src/PathLens.Api/appsettings.json`).
