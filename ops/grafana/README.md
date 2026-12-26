# Grafana (DO-8a)

Grafana as code: nothing is set up by hand, and the dashboard cannot be changed in the UI.
Image `grafana/grafana:13.3.1`, service `grafana` in `/compose.yaml` (decisions.md D-029).

| Path | What |
|---|---|
| `provisioning/datasources/prometheus.yaml` | The Prometheus data source, uid `prometheus`, URL from `PROMETHEUS_URL` in `.env` |
| `provisioning/datasources/tempo.yaml` | The Tempo data source, uid `tempo` (DO-10): Explore → Tempo → TraceQL, for example `{ resource.service.name = "checkout" && duration > 200ms }`. Traces of the last 24 h |
| `provisioning/dashboards/pathlens.yaml` | Loads every JSON file in `dashboards/` into the folder "PathLens", read-only |
| `dashboards/pathlens-links.json` | The links dashboard. **Generated**: do not edit by hand |

Open http://localhost:3000 (or `GRAFANA_PORT`), user `admin`, password `GRAFANA_ADMIN_PASSWORD` from `.env`.
Without the lab there is no Prometheus, so the panels are empty and the data source shows an error.
Grafana does not download its own extra plugins at the start (`GF_PLUGINS_PREINSTALL_DISABLED`, D-094). Prometheus and Tempo are in the image.

## The links dashboard

Four panels, for the netem fault run and the congestion run (NW-9):

| Panel | Series | Source |
|---|---|---|
| Link utilisation (%) | 12: both directions of the 6 links, at each link's a-end router interface | `tx_bps` / `rx_bps` from the metric catalogue over `capacity_mbps` (Metrics.md R2) |
| Queue drops (packets/s) | 8: every router interface | `node_qdisc_drops_total`: **assumed name**, until lab check V5 |
| Probe loss per hop (%) | 8 hop probes | `loss_pct` from the catalogue (Metrics.md R3) |
| Probe RTT per hop (ms) | 8 hop probes | `latency_ms` from the catalogue |

The queries come from `backend/config/metric-catalog.json`, filled in the same way as the back-end
(same label filters, rate window 5 s, loss window 30 s), so Grafana and `/api/links/metrics` show the
same numbers. Threshold lines are the map colours (Baseline §4.3, D-015).

Labels are the Metrics.md R2 names (`node`, `device`, `src_if`, `dst`) until lab checks V1 and V2. If
the lab differs, change the catalogue (and `QDISC_DROPS` in the generator for V5), then regenerate:

```bash
python3 scripts/grafana_dashboard.py lab/topology.yaml backend/config/metric-catalog.json \
  > ops/grafana/dashboards/pathlens-links.json
```

CI checks that the committed file is what the generator makes (`scripts/tests`), and the job
"Grafana as code" starts Grafana from `/compose.yaml` with a real Prometheus fed by
`.github/scripts/fake-lab-exporter.py` (the Metrics.md names and labels): the data source must be
healthy, the dashboard provisioned, and every panel query must return one series.
