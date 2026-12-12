# Scripts

Python helper scripts only, never a runtime service (Execution Plan §3).

| Script | What it does | Owner |
|---|---|---|
| `platform_seed.py` | Checks `/lab/topology.yaml` and generates `/db/platform/002_seed.sql` (D-021). Tests: `python3 -m unittest discover -s scripts/tests` | Omar |
| topology loader | Loads `topology.yaml` for the lab | George |
| synthetic span generator | Test spans for Tempo (not needed so far: CI uses real checkout spans) | — |
| `e2e/e2e.sh` | The end-to-end test (BE-7, D-039): starts the lab and the platform, then checks every Phase 1 item it can and prints `E2E OK`. Bash and Docker only; its Python part runs in the `e2e-check` container. See `docs/demo-script.md` | Omar |

`ai_contracts.py` checks the AI contracts: evidence bundles and analysis results (AI-1), the scenario catalogue and `fault_log.json` (AI-3); it also prints a scenario's commands and scores a result against its run. See `contracts/ai/README.md`.

Needs PyYAML, jsonschema and rfc3339-validator (`pip install PyYAML==6.0.2 jsonschema==4.26.0 rfc3339-validator==0.1.4`). `ai_contracts.py` (AI-1) needs the last two; without rfc3339-validator, date-time values are not checked.

## grafana_dashboard.py

Generates the Grafana links dashboard (`ops/grafana/dashboards/pathlens-links.json`) from `lab/topology.yaml`
and `backend/config/metric-catalog.json` (DO-8a, decisions.md D-029). See `ops/grafana/README.md`.

```bash
python3 scripts/grafana_dashboard.py lab/topology.yaml backend/config/metric-catalog.json \
  > ops/grafana/dashboards/pathlens-links.json
```

Tests: `scripts/tests/test_grafana_dashboard.py` (same command as above for all script tests).
