# Back-end

PathLens back-end (ASP.NET Core, Clean Architecture). Owner: Omar.

Follow `/docs/architecture/PathLens Backend Implementation Guidelines.md`. The solution was created in task T-03.

## Layout

| Path | What |
|---|---|
| `PathLens.sln` | Solution: 4 source projects and 2 test projects |
| `src/PathLens.Domain` | Types and pure calculations |
| `src/PathLens.Application` | Services and interfaces for outside data |
| `src/PathLens.Infrastructure` | EF Core, Prometheus, Tempo, file reading |
| `src/PathLens.Api` | Controllers, DTOs, error mapping, `Program` |
| `tests/PathLens.UnitTests` | Domain and Application tests |
| `tests/PathLens.IntegrationTests` | API and database tests |
| `config/metric-catalog.json` | Metric catalogue (empty until DO-7) |
| `global.json` | Pins the .NET 10 SDK |
| `.config/dotnet-tools.json` | Local `dotnet-ef` tool (used from T-11) |

## Build, test, run

Run from `/backend`:

```
dotnet restore
dotnet build
dotnet test
dotnet run --project src/PathLens.Api
```

Container:

```
docker build -t pathlens-backend .
docker run --rm -p 8080:8080 pathlens-backend
```

`GET /healthz` returns 200 while the process runs.

## Metric catalogue

`config/metric-catalog.json` holds a `metrics` array. Each entry has the fields from Guidelines §9.2: `canonical`, `promql` (with `{selector}` and `{window}`), `window_s`, `scrape_interval_s`, and `labels` (label names for node, device, src_if, dst, name). Never guess a metric name.
