# Metric catalogue (`metric-catalog.json`)

Maps each canonical metric to its PromQL (Guidelines §9.2, Execution Plan DO-7, decisions.md D-020).
Defaults come from Metrics.md R2. The file is copied into the image and can be replaced with a volume.

| Field | Meaning |
|---|---|
| `canonical` | Name used in the code (`tx_bps`, `loss_pct`, …) |
| `promql` | Template. `{selector}` becomes the full label selector, braces included. `{window}` becomes the window. `null` = metric name not confirmed yet: the value is reported as `not_available` |
| `sample_promql` | The raw series behind the metric, for example `probe_success{selector}`. The back-end asks for `timestamp(...)` of it to know how old the newest sample is (stale check, D-023). Required when `promql` is set |
| `window` | Which configured window the template uses: `rate` (`Metrics:RateWindowSeconds`), `loss` (`Metrics:LossWindowSeconds`) or `null` (instant value). The durations live only in configuration |
| `scrape_interval_s` | Scrape interval of the metric; a sample older than `Metrics:StaleFactor × scrape_interval_s` is `stale` |
| `matchers` | Fixed label filters always added to the selector, for example `{"phase": "rtt"}` |
| `labels` | Prometheus label name for each role: `node`, `device`, `src_if`, `dst`, `name` |

Label values in the selector come only from the platform database, escaped and quoted by the back-end.

| Metric | Status |
|---|---|
| `tx_bps`, `rx_bps`, `loss_pct`, `latency_ms`, `cpu_pct` | From Metrics.md R2. Lab label and container-name checks passed (V1, V2, V3) |
| `mem` | Empty until V3 confirms the cAdvisor metric name |
| `qdisc_drops` | Active: `node_qdisc_drops_total` from node_exporter's qdisc collector (`--collector.qdisc`) on R1, R2 and R3, root qdisc only; labels `node` (from `lab/prometheus.yml`), `device`, `kind` (V5, D-032) |

`container_up`, `dns_lookup_s`, `uptime_pct` and `carrier` (Metrics.md R2) are not used by any Phase 1 endpoint and are not in the catalogue yet.
