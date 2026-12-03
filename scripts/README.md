# Scripts

Python helper scripts only, never a runtime service (Execution Plan §3).

| Script | What it does | Owner |
|---|---|---|
| `platform_seed.py` | Checks `/lab/topology.yaml` and generates `/db/platform/002_seed.sql` (D-021). Tests: `python3 -m unittest discover -s scripts/tests` | Omar |
| topology loader | Loads `topology.yaml` for the lab | George |
| synthetic span generator | Test spans for Tempo (not needed so far: CI uses real checkout spans) | — |

Needs PyYAML (`pip install PyYAML==6.0.2`).
