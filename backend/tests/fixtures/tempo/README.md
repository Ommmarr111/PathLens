# Tempo replies (test fixtures)

Real replies from Tempo 2.10.1, recorded by the CI job "Trace flow" (run 47177185619, Dec 3, 2026)
with `.github/scripts/trace-flow-check.py`. The bodies are saved exactly as Tempo sent them.
Do not edit them by hand: record new ones the same way if Tempo or checkout changes.

| File | Request | What it shows |
|---|---|---|
| `search-checkout.json` | `GET /api/search?q={ resource.service.name = "checkout" }&start=…&end=…&limit=20` | Five traces. The first `traceID` has 31 hex digits: Tempo drops leading zeros |
| `trace-v2-post-checkout.json` | `GET /api/v2/traces/0178606d23d05897322ff122e95c8e6e` | `POST /checkout`: one SERVER span and two DB CLIENT spans (`SELECT`, `INSERT`) |
| `trace-v2-get-products.json` | `GET /api/v2/traces/4334a2fd6ec963ed06dec33b56ce3f71` | `GET /products`: one SERVER span and one DB CLIENT span |
| `trace-v2-unknown.json` | `GET /api/v2/traces/<random ID>` | Unknown trace: status 200 with an empty `trace` (V16). `/api/traces/<id>` (v1) answers 404 with an empty body |

In these replies `traceId`, `spanId` and `parentSpanId` are base64, not hex. In the CI run checkout
reached its database by the name `demo-db`; in the lab `server.address` is `10.0.6.10`.
