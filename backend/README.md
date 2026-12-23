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
docker run --rm -p 8080:8080 \
  -e ConnectionStrings__Platform="<connection string>" \
  -e Prometheus__BaseUrl="<url>" \
  -e Tempo__BaseUrl="<url>" \
  pathlens-backend
```

`GET /healthz` returns 200 while the process runs.

## Configuration

All keys and defaults are in Guidelines §10. Defaults live in the option classes (`src/PathLens.Application/Options`); URLs and secrets come from environment variables (`:` becomes `__`). Every option class is validated at startup, so a missing required value stops the app.

| Key | Required | Environment variable |
|---|---|---|
| `ConnectionStrings:Platform` | yes | `ConnectionStrings__Platform` |
| `Prometheus:BaseUrl` | yes | `Prometheus__BaseUrl` |
| `Tempo:BaseUrl` | yes | `Tempo__BaseUrl` |
| `Cors:AllowedOrigins` | no (none allowed if empty) | `Cors__AllowedOrigins__0`, `Cors__AllowedOrigins__1`, … |
| `Auth:Jwt:SigningKey` | yes (at least 32 bytes; never put it in the repo) | `Auth__Jwt__SigningKey` |
| `Auth:Jwt:Issuer` / `Audience` / `LifetimeMinutes` | no (`pathlens` / `pathlens` / `480`) | `Auth__Jwt__Issuer`, … |
| `Auth:InitialAdmin:Username` / `Password` | yes (created only when `app_user` is empty) | `Auth__InitialAdmin__Username`, `Auth__InitialAdmin__Password` |
| `Auth:InitialViewer:Username` / `Password` | yes (same) | `Auth__InitialViewer__Username`, `Auth__InitialViewer__Password` |

`Properties/launchSettings.json` sets local placeholder values for the required keys so the API starts from Visual Studio.

## Metric catalogue

`config/metric-catalog.json` holds a `metrics` array. Each entry has the fields from Guidelines §9.2: `canonical`, `promql` (with `{selector}` and `{window}`), `window_s`, `scrape_interval_s`, and `labels` (label names for node, device, src_if, dst, name). Never guess a metric name.
