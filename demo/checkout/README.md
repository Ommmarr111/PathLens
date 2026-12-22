# Checkout demo app

The application under test: a small ASP.NET Core API with PostgreSQL (Guidelines §14). Owner: Omar. Its database calls cross R2, R1 and R3, so PathLens can measure them.

| Method | Path | Body | SQL statements |
|---|---|---|---|
| GET | `/products` | none | 1 (`SELECT`) |
| POST | `/checkout` | `{ "product_id": 1, "quantity": 2 }` | 2 (`SELECT` product, `INSERT` order) |
| GET | `/health` | none | none |

`POST /checkout` returns `201` with the order, `404` for an unknown product, and `400` when `product_id` is missing or `quantity` is not above 0.

- **Database:** schema from `/db/demo/001_demo.sql`. No EF migrations.
- **One statement per command:** EF Core batching is off (`MaxBatchSize(1)`). The `Microsoft.EntityFrameworkCore.Database.Command` log shows each statement, to check V20.
- **Tracing:** one DB CLIENT span per SQL statement and a comment at the start of each statement, `/* pathlens trace_id=… span_id=… */`. Names and format: `/contracts/span-attributes.md`.
- **No login.**

## Configuration

| Key | Environment variable | Note |
|---|---|---|
| `ConnectionStrings:Demo` | `ConnectionStrings__Demo` | Required. The host is a name, `database`: the lab's `dns` node resolves it on every request (NW-11, D-064). For example `Host=database;Port=5432;Database=…;Username=…;Password=…` |
| — | `OTEL_EXPORTER_OTLP_ENDPOINT` | The OTel Collector address (V9, from Ali) |
| — | `OTEL_EXPORTER_OTLP_PROTOCOL` | `grpc` or `http/protobuf`, matching the Collector (V9) |

The two `OTEL_*` variables are the standard OpenTelemetry SDK settings (general knowledge: check against the OpenTelemetry .NET docs when V9 is known).

## Build, test, run

From `/demo/checkout`:

```
dotnet test
docker build -t pathlens-checkout .
docker run --rm -p 8080:8080 -e ConnectionStrings__Demo="<connection string>" pathlens-checkout
```

The tests start a real PostgreSQL container and are skipped when Docker is not running.

## Handover

The image goes to George for NW-7. NW-7 and V6 pass when the traffic counters on L2, L3 and L6 rise under load.
