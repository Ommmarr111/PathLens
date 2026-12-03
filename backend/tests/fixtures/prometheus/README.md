# Prometheus replies (test fixtures)

Real replies from Prometheus 3.13.5 (`prom/prometheus:v3.13.5`, scraping itself), recorded by the CI job
"Prometheus client" with `.github/scripts/record-prometheus-replies.py` on Dec 3, 2026. Saved exactly as sent.
Replace them with lab replies (Metrics.md R2 `samples/`) when George sends them.

| File | Query | What it shows |
|---|---|---|
| `query-up.json` | `up` | One series. The value's time is the **evaluation time**, not the sample time |
| `query-timestamp-up.json` | `timestamp(up)` | The real sample time, as the value. This is what the stale check needs (D-022, V17) |
| `query-nan.json` | `vector(0) / 0` | Value `"NaN"` |
| `query-inf.json` | `vector(1) / 0` | Value `"+Inf"` |
| `query-empty.json` | `up{job="no-such-job"}` | Empty result (edge case 4: `no_data`) |
| `query-bad-syntax.json` | `up{` | HTTP 400 with `"status": "error"` and `errorType` `bad_data` |
