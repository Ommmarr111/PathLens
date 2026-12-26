# Scripts

Python helper scripts only, never a runtime service (Execution Plan §3).

| Script | What it does | Owner |
|---|---|---|
| `platform_seed.py` | Checks `/lab/topology.yaml` and generates `/db/platform/002_seed.sql` (D-021). Tests: `python3 -m unittest discover -s scripts/tests` | Omar |
| `network_files.py` | Turns any topology file into a lab that runs (D-092): Compose, Prometheus, blackbox and dnsmasq files. `lab/network.sh` runs it in a container: see [`lab/README.md`](../lab/README.md#another-network) | Omar |
| `faults/fault_runner.py` | Fault runner (NW-13, D-067): injects catalogue scenarios on the running lab and appends each run to a `fault_log.json` | George, Ali |
| `faults/burst_resolution.py` | 1 s against 5 min (NW-15): numbers and chart of the microburst runs of a `fault_log.json`, read at both resolutions | George, Ali |
| `evaluation/collect.py` | Saves the incidents of a batch with their bundles and rules results from the running back-end (AI-6) | Raghad |
| `evaluation/evaluate.py` | Scores a whole batch: rules, AI and the simple comparison, detection, false positives, consistency (AI-6, AI-7) | Raghad |
| `evaluation/biggest_change.py` | The simple comparison in the evaluation: blame whatever changed most (D-086). `evaluate.py` runs it | Omar |
| topology loader | Loads `topology.yaml` for the lab | George |
| synthetic span generator | Test spans for Tempo (not needed so far: CI uses real checkout spans) | — |
| `e2e/e2e.sh` | The end-to-end test (BE-7, D-039): starts the lab and the platform, then checks every Phase 1 item it can, takes link L2 down for a minute to check one incident and its analysis (BE-20), and prints `E2E OK`. Bash and Docker only; its Python part runs in the `e2e-check` container. See `docs/demo-script.md` | Omar |

`ai_contracts.py` checks the AI contracts: evidence bundles and analysis results (AI-1), the scenario catalogue and `fault_log.json` (AI-3); it also prints a scenario's commands and scores a result against its run. See `contracts/ai/README.md`.

Needs PyYAML, jsonschema and rfc3339-validator (`pip install PyYAML==6.0.2 jsonschema==4.26.0 rfc3339-validator==0.1.4`). `ai_contracts.py` (AI-1) needs the last two; without rfc3339-validator, date-time values are not checked.

## Evaluation of a batch

On GitHub, the workflow **Evaluation batch (NW-16)** runs the batch on one runner, scores the rules and keeps everything; then **AI model trial** with that run's ID adds the AI. By hand, on a lab host:

After the fault runner has finished, in this order:

```bash
python3 scripts/evaluation/collect.py <fault_log.json> <batch folder>       # incidents, bundles, rules results
(cd ai-service && python3 -m pathlens_ai.batch <batch folder>)              # the AI's answers; give an absolute path
python3 scripts/evaluation/evaluate.py <fault_log.json> <batch folder>      # results.md and results.json
```

`evaluate.py` answers every bundle itself with the simple comparison, so that column needs no file. How everything is counted is in the first lines of `evaluate.py`. After a new prompt or model, copy the bundles and rules results to a new folder, so both results are kept.

## grafana_dashboard.py

Generates the Grafana links dashboard (`ops/grafana/dashboards/pathlens-links.json`) from `lab/topology.yaml`
and `backend/config/metric-catalog.json` (DO-8a, decisions.md D-029). See `ops/grafana/README.md`.

```bash
python3 scripts/grafana_dashboard.py lab/topology.yaml backend/config/metric-catalog.json \
  > ops/grafana/dashboards/pathlens-links.json
```

Tests: `scripts/tests/test_grafana_dashboard.py` (same command as above for all script tests).

## faults/fault_runner.py

Injects scenarios of `contracts/ai/scenario-catalogue.json` on the running lab and logs each run (NW-13).
Run it on the lab host, with the whole lab up:

```bash
python3 scripts/faults/fault_runner.py --log my-batch/fault_log.json f1-loss-l3 f2-delay-l3
python3 scripts/faults/fault_runner.py --log my-batch/fault_log.json --all --dry-run   # what a full batch does
python3 scripts/faults/fault_runner.py --log my-batch/fault_log.json --all             # about 4 hours
```

- Before each run it waits `quiet_before_s` (from the catalogue) and checks that all 10 probes are healthy. It does
  not start a fault on a lab that is not.
- Ctrl+C removes the fault, logs the run as `aborted` and stops. The same `--all` command later does only the
  runs still missing. If the runner or the machine dies during a run, start it again with the same `--log`: it
  removes that fault first.
- Do nothing else on the lab host during a batch.
