# PathLens demo script (BE-7, FE-7)

The end-to-end test and the walkthrough for the demo, Phase 1 first (steps 1 to 6), then Phase 2 (step 7). Part 1 is run before the
audience arrives. Part 2 is what is shown, about 20 minutes.

## Part 1: before the demo (about 10 minutes, unattended)

Needs Docker with Compose v2 and bash (Git Bash on Windows). From the repository root:

```bash
cp .env.example .env     # first time only, then set the passwords, AUTH_JWT_SIGNING_KEY and AI_MODEL_API_KEY in .env
bash scripts/e2e/e2e.sh --fresh
```

`--fresh` removes this project's containers and volumes first, so the run starts like a clean machine.
Leave it out to keep what is already running. The script prints PASS or FAIL for five steps and ends
with `E2E OK` or `E2E NOT OK`:

| Step | Phase 1 item (Execution Plan §1) | What is checked |
|---|---|---|
| 1 | 1 | `docker compose --profile lab up -d --build` starts everything; every service running, nothing unhealthy |
| 2 | 2 | `lab/lab-check.sh`: interfaces, IPs, tbf, paths, iperf3 on every link (`LAB OK`) |
| 3 | 4 | the demo load from `client`: about 5 `POST /checkout` per second (D-028, D-038) |
| 4 | 3, 4, 5, 6, 7, 9 | in the `e2e-check` container: `/api/health`, the checkout → database path, metrics for every link, topology health, trace records with `server_ms` from `pg_log` (D-036); every Prometheus target up and the one-second metrics really arriving every second; the UI pages and `/api` through the UI; the login; Grafana with the `PathLens: links` dashboard; the Phase 2 endpoints |
| 5 | Phase 2 | one fault, one incident, one analysis: link L2 goes down for 60 s, then exactly one incident with its evidence and one rules analysis that names L2 (D-076) |

Items 8 and 10 are not about the running machine. Check them on GitHub before the demo:

- **Item 8:** CI green on `main`. The plan also asks for a protected repo; `main` stays unprotected by
  Omar's decision (D-042), so say so when this item comes up.
- **Item 10:** AI-1 schemas are merged (`contracts/ai`). AI-3 (scenario catalogue) is Raghad's.

If `E2E NOT OK`: the FAIL lines say which step. `docker compose --profile lab logs <service>` shows why.
Tempo needs 1 to 2 minutes after start, so a health check that fails right after a fresh start can be
run again with `bash scripts/e2e/e2e.sh` (without `--fresh`).

## Part 2: the walkthrough

Open http://localhost:4173 (`FRONTEND_PORT`) and Grafana http://localhost:3000 (`GRAFANA_PORT`) in two
tabs. The demo load is already running.

### 1. Log in and take the tour (3 minutes)

Log in with `AUTH_ADMIN_USERNAME` and `AUTH_ADMIN_PASSWORD` from `.env`. The field is an e-mail field,
so the user name must look like an e-mail (`admin@pathlens.local` in `.env.example`). There are two roles:
`viewer` reads everything, `admin` can also run an analysis.

Press **Tour** in the top bar. It walks through: dependency health, link and node health, the demo
path, utilisation per direction, the topology map and the inside of each call.

### 2. The path and the links (3 minutes)

- **Topology:** the map from `topology.yaml`. The glowing path is checkout → R2 → R1 → R3 → database,
  links L5, L2, L3, L6. Select L3: utilisation per direction, loss and latency from the hop probes.
- Colours come only from the back-end's rules. Without data a link is grey (unknown), never green.

### 3. Inside each call (2 minutes)

- **Traces:** one record per checkout → database call: `client_ms` (what checkout waited),
  `server_ms` (what PostgreSQL spent, from its log, `server_ms_source` `pg_log`) and
  `outside_db_ms` = `client_ms` − `server_ms`.
- Say clearly: `outside_db_ms` is derived, not a direct network measurement, and it includes a small
  logging cost (0.04–0.34 ms, D-036).

### 4. Live congestion on L2 (2 minutes)

In a terminal:

```bash
docker exec -d pathlens-r2 iperf3 -s -1
docker exec -d pathlens-r1 iperf3 -c 10.0.2.2 -t 60
```

Within about 10 seconds L2 turns red (critical, reason `utilisation`) in the UI, and the L2 panels in
Grafana's `PathLens: links` dashboard go up to the 10 Mbit capacity. After 60 seconds iperf3 stops and
L2 goes back to ok. (CI run 48862109290: L2 critical in all 6 readings, D-038.)

### 5. Live fault on L3 (2 minutes)

```bash
docker exec pathlens-r1 tc qdisc replace dev eth1 root netem loss 10%
```

L3 turns red with reason `loss`. Put the link back:

```bash
docker exec pathlens-r1 sh /lab/apply-tbf.sh
```

L3 is ok again within about 20 seconds. (CI run 48862109290: L3 critical in all 9 readings, D-038.)

### 6. No data is not good news (1 minute)

```bash
docker stop pathlens-node-exporter-r2
```

L5 is measured at R2, so within a few seconds the back-end reports it as `no_data` instead of ok: no
data is never shown as green (V17, 0.7 s in CI). Start it again:

```bash
docker start pathlens-node-exporter-r2
```

### 7. Phase 2: an incident from start to end (6 minutes)

Steps 4 and 5 opened incidents too, so there is something to look at while the new one builds up. Wait about
two minutes after step 6, so that everything is quiet again. Then start the congestion of step 4 once more:

```bash
docker exec -d pathlens-r2 iperf3 -s -1
docker exec -d pathlens-r1 iperf3 -c 10.0.2.2 -t 60
```

| When | What to show |
|---|---|
| After 5 to 10 s | **Incidents:** a new open incident for `checkout`, symptom slow |
| After about a minute | Open it: the evidence is collected, and the rule engine names L2 with the values behind it |
| A few seconds later | The AI's answer on the same evidence, next to the rules. If Google is busy it can take some minutes: show the answer of an earlier incident, or press **Run** as admin |
| About a minute after the end of the congestion | The incident is resolved |

Then:

- **Uptime / MTTR:** the uptime of checkout and the mean time to resolve, now with this incident.
- **SLA:** the daily report and the CSV export. A day appears a few minutes after it ends (UTC), so a machine
  that was started today has no day to show yet: start it the day before.
- **Results:** the tables of `evaluation/phase2-results/README.md`. Say the limits as well: the faults are clear,
  the AI was not more accurate than the rules, and no person was measured.

## If the lab cannot run on the day

Open http://localhost:4173/?demo=1. Demo mode shows the contract's example responses with a banner on
every page, so nobody mistakes them for lab results. The live faults of steps 4 to 7 cannot be shown in demo mode.

## After the demo

```bash
docker compose --profile lab down       # add -v to remove the data as well
```
