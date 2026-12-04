# Tracing: OTel Collector and Tempo

Standalone Compose for traces (Execution Plan DO-4, decisions.md D-018). The top-level `/compose.yaml` (DO-9) will include it.

| Service | Image | Ports | Used by |
|---|---|---|---|
| `otel-collector` | `otel/opentelemetry-collector:0.163.1` | 4317 OTLP gRPC, 4318 OTLP HTTP | checkout sends spans here (V9) |
| `tempo` | `grafana/tempo:2.10.1` | 3200 HTTP API | the back-end reads traces here (`Tempo__BaseUrl`) |

Both run on the `pathlens-management` network, which is not part of the topology graph (Baseline §3, §4.5).

## Run

From the repository root:

```
docker compose --project-directory . -f ops/tracing/compose.yaml up -d
```

With the checkout app and its demo database, to see real checkout spans without the lab:

```
DEMO_DB_PASSWORD=<any> docker compose --project-directory . -f ops/tracing/compose.yaml -f ops/tracing/compose.checkout.yaml --profile no-lab up -d --build
curl http://localhost:8081/products
curl "http://localhost:3200/api/search?q=%7B%20resource.service.name%20%3D%20%22checkout%22%20%7D"
```

The whole platform (with the back-end and its platform database) runs from the top-level `/compose.yaml` (DO-9), which includes these files.

## Settings for checkout (V9)

| Variable | Value |
|---|---|
| `OTEL_EXPORTER_OTLP_ENDPOINT` | `http://otel-collector:4317` |
| `OTEL_EXPORTER_OTLP_PROTOCOL` | `grpc` |

## Checked in CI

The CI job "Trace flow" starts this stack with checkout, sends known requests, and checks that every SQL statement arrives in Tempo as one DB CLIENT span with the attributes in `/contracts/span-attributes.md`. It also runs the back-end's Tempo reader against it. The real Tempo replies are kept as test fixtures in `backend/tests/fixtures/tempo`.
