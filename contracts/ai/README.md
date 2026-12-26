# AI contracts (Phase 2)

Evidence-bundle and output JSON schemas (AI-1) and the scenario catalogue with ground-truth format (AI-3). Owner: Raghad.

## AI-1: what goes in and what comes out

```
incident ──► back-end builds an evidence bundle ──► analyzer (rules | AI) ──► analysis result
```

| File | What it is |
|---|---|
| `evidence-bundle.schema.json` | Everything an analyzer receives about one incident |
| `analysis-result.schema.json` | What every analyzer returns: layer, top-3 suspects, evidence, explanation |
| `examples/evidence-bundle.l3-delay.json` | Worked example: Fault 2 (`tc netem delay 200ms` on `R1:eth1`, link L3) |
| `examples/analysis-result.l3-delay.rules.json` | The answer the rule engine should give for it |
| `examples/analysis-result.insufficient-evidence.json` | The shape of a refusal |

JSON Schema draft 2020-12. Example values are illustrative, not lab results.

### Rules the schemas follow

- **Same names and units as `/contracts/openapi.yaml`.** `Path`, `Hop`, `TraceRecord` and `HealthReason` have the same shape; metric fields are the canonical names of `Metrics.md` R2 (`util_pct`, `loss_pct`, `latency_ms`, `cpu_pct`); units are in the field name.
- **Where a name differs from `Metrics.md` R2, on purpose,** so that every field carries its unit and a percent is a percent:

  | Bundle field | `Metrics.md` R2 | Why |
  |---|---|---|
  | `nodes[].mem_bytes` | `mem` (bytes) | unit in the name |
  | `service_probes.dns.lookup_ms` | `dns_lookup_s` (seconds) | milliseconds, like every other time in the bundle |
  | `service_probes.dns.success_pct` | none (DNS probe success) | percent of successful probes in the window |
  | `service_probes.http_uptime.success_pct` | `uptime_pct` (1 h window) | same probe, but over the bundle's windows, not 1 h |
  | `links[].qdisc_drops_per_s` | `qdisc_drops` (drops/s) | same name as `/contracts/openapi.yaml` |
- **Two windows.** Every metric is a `Signal`: `baseline` (mean before the incident), `current` (mean during it), `max` (highest during it) and a `status`. A change from normal is what an analyzer needs, so both windows are always sent.
- **Missing is `null` with a status, never 0** (Baseline §2, principle 5). `data_quality.missing` lists the JSON Pointer of every value whose status is not `ok`.
- **Closed candidate list.** `candidates` names every component an analyzer may blame, with its layer. A suspect that is not a candidate, or that has a different layer, makes the result invalid. Network faults are scored at link level (Proposal §8.4), so a network suspect is normally a link.
- **Evidence by pointer.** Each suspect cites the bundle values it rests on as JSON Pointers (for example `/links/1/probes/0/latency_ms`), so an explanation can be checked against the data.
- **One output shape for both analyzers.** `analyzer.kind` is `rules`, `ai` or `manual` (the hand diagnosis, D-053); `duration_ms` feeds the latency comparison; `status: insufficient_evidence` is the only allowed way to name no suspect.
- **No ground truth.** The bundle never contains `fault_log.json` or the injected fault. Every object has `additionalProperties: false`, so it cannot leak in by accident.

### Checking a file

```bash
pip install jsonschema==4.26.0 rfc3339-validator==0.1.4   # the second package makes format date-time checked
python3 scripts/ai_contracts.py bundle contracts/ai/examples/evidence-bundle.l3-delay.json
python3 scripts/ai_contracts.py result contracts/ai/examples/analysis-result.l3-delay.rules.json \
  contracts/ai/examples/evidence-bundle.l3-delay.json
```

The script runs the schema and the checks a schema cannot express (suspects are candidates with the same layer, ranks and confidences in order, pointers resolve, paths match their hops). The evaluation uses it to count invalid AI answers. Tests: `python3 -m unittest discover -s scripts/tests`.

### Open points for the team

1. **Who builds the bundle?** The back-end (Phase 2, "evidence builder"). Baseline and incident window lengths are left to that task.
2. **Fault 6 (database overload):** the bundle has database CPU and DB-call times; `postgres_exporter` statistics could be added once DO-6 finishes.
3. **Fault 8 (microburst):** a 1 to 2 s burst shows in `max`, not in the window mean. If that is not enough, add a `p99` or a short series to `Signal`.

## AI-3: scenario catalogue and ground truth

```
scenario-catalogue.json ──► fault runner injects a scenario ──► appends one run to fault_log.json
                                                                        │
analysis result (rules | AI) + its evidence bundle ──► evaluation ◄─────┘  (top-1, top-3, layer, detection time)
```

| File | What it is |
|---|---|
| `scenario-catalogue.json` | The 8 fault types of Proposal §8.4 (layer, allowed targets, how to inject and undo, expected signals) and 14 concrete scenarios |
| `scenario-catalogue.schema.json` | Its shape |
| `fault-log.schema.json` | The ground-truth format: `fault_log.json`, one entry per injected fault |
| `examples/fault-log.example.json` | Five illustrative runs; `run-0003` is the L3 delay of the AI-1 example, so the two can be scored together |

### The fault types

| # | `fault_type` | Layer | Target | Expected rank 1 | Scenarios |
|---|---|---|---|---|---|
| 1 | `link_loss` | network | `R1:eth0`, `R1:eth1` | link L2 / L3 | 5 % netem loss, 90 s |
| 2 | `link_delay` | network | `R1:eth0`, `R1:eth1` | link L2 / L3 | 200 ms netem delay, 90 s |
| 3 | `link_congestion` | network | `R1:eth0`, `R1:eth1` (10 Mbit only) | link L2 / L3 | iperf3 R1 → far end, 60 s |
| 4 | `link_down` | network | `R1:eth0`, `R1:eth1` | link L2 / L3 | `ip link set down`, 60 s |
| 5 | `dns_failure` | dns | `dns` | node dns | container stopped; slow DNS program (stands still for 0.3 s at a time) |
| 6 | `db_overload` | database | `database` | node database | 16 CPU-bound sessions in PostgreSQL, 90 s |
| 7 | `cpu_saturation` | application | `checkout` | node checkout | 8 busy loops in the checkout container, 90 s |
| 8 | `microburst` | network | `R1:eth0`, `R1:eth1` (10 Mbit only) | link L2 / L3 | 5 × 2 s iperf3 bursts, 13 s apart |

Faults 6 and 7 are the negative cases (`negative_case: true`): the network is fine, and an analyzer that blames it is wrong. Fault 7 is the hard one: a busy checkout CPU also raises `outside_db_ms`, because that time includes checkout's own driver work.

### Rules

- **Names come from the documents.** Layers and targets as in Baseline §4.7 and Metrics.md open item 2 (`db_overload` → `database`, `cpu_saturation` → `checkout`, `dns_failure` → `dns`); network targets are interface IDs of `topology.yaml`, and the link is derived from them.
- **What counts as correct.** Network faults are scored at link level (Proposal §8.4): the expected rank-1 suspect is `{kind: link, id: target_link}`. Other faults: `{kind: node, id: target, layer}`. This is the same `kind`/`id`/`layer` an analysis result uses, so scoring is a direct comparison.
- **Scenario = fault type + variant + target + parameters + duration.** A variant is one way to inject a fault (Fault 5 has `stop` and `delay`). Commands are templates; `{container}`, `{ifname}`, `{peer_container}`, `{peer_ip}`, `{duration_s}` and the variant's parameters are filled from `topology.yaml` and the `containers` map. The runner never writes commands by hand:

  ```bash
  python3 scripts/ai_contracts.py commands f2-delay-l3
  ```
- **The fault log records what was actually done.** Each run has the Proposal's fields (`start`, `fault_type`, `layer`, `target`, `target_link`, `end`) plus `run_id`, `scenario_id`, `repeat`, `variant`, `parameters`, `status` and the filled `commands`. The checker rejects a run whose fields or commands differ from its scenario, runs that overlap, and a run that starts less than `quiet_before_s` after the previous one (its baseline window would not be clean).
- **`aborted` runs stay in the log but are not scored.**
- **Times are UTC with `Z`**, as in the API contract.
- **Still never in the bundle.** Nothing here is read by an analyzer; `evidence-bundle.schema.json` cannot carry it (`additionalProperties: false`).

### Scoring

An incident belongs to a run if it opened after the run's `start` and no later than `end` + `match_grace_s`. For each analysis result:

| Measure | Definition |
|---|---|
| `detection_s` | `incident.opened_at` − run `start` |
| `layer_correct` | `layer.value` equals the run's `layer` |
| `top1` / `top3` | the expected suspect is rank 1 / among the first three |
| `valid` | the result passes `result` checks against its bundle (the AI's invalid answers) |

```bash
python3 scripts/ai_contracts.py fault-log contracts/ai/examples/fault-log.example.json
python3 scripts/ai_contracts.py score contracts/ai/examples/fault-log.example.json run-0003 \
  contracts/ai/examples/evidence-bundle.l3-delay.json contracts/ai/examples/analysis-result.l3-delay.rules.json
# {"run_id": "run-0003", ..., "scored": true, "detection_s": 7.0, "layer_correct": true, "top1": true, "top3": true, "valid": true}
```

False positives (incidents that belong to no run) and consistency across repeats are counted over all results by `scripts/evaluation/evaluate.py`, from these same per-result lines.

### Open points for the team

1. **George's NW-9 runs and this format.** `lab-runs.py` writes `runs.json` (phases with a free-text `where`). Its congestion and loss commands are the same as scenarios `f3-congestion-l2` and `f1-loss-l3` (tests check that), but the loss there was 10 %, not the catalogue's 5 %. The Phase 2 fault runner should write `fault_log.json` in this format directly.
2. **Values to agree** (`evaluation` in the catalogue): 2 repeats per scenario (28 runs ≥ 20), 420 s quiet before each run (agreed by Omar, D-069: the baseline window reaches about 345 s back), 60 s grace.
3. **Fault 5 (closed by NW-11, D-064).** checkout resolves the database through `dnsmasq` on every request and a DNS probe runs every second. The scenarios stop the container `dnsmasq` or slow its program; NW-14 confirmed the first one. Until D-089 the second one delayed `dns:eth0`, which is one end of L4.
4. **CPU limits for faults 6 and 7 (closed by NW-12, D-065).** `checkout` and `database` run with `cpus: 0.5`. NW-14 raised the defaults from 2 to 8 workers and from 4 to 16 sessions (D-071): with 2 workers the uptime probe sometimes saw nothing (5 ms, as without a fault), now it goes from 3 to 10 ms to about 80 to 300 ms.
5. **All 14 scenarios confirmed on the lab (closed by NW-14, D-071).** Each was injected by the fault runner and gave its expected signals from Prometheus (workflow "Fault runs", run 51105760199). `server_ms` and `outside_db_ms` were not checked there. 5 % loss on L2 made 19 % of the uptime probes time out, and with `dnsmasq` stopped every probe gets no answer, so `errors` was added to the expected symptoms of `link_loss` and `unavailable` to those of `dns_failure`; a microburst on L3 raises the probe's mean only from 3 to 8 ms.
6. **netem replaces tbf** on the target interface while loss or delay runs (as in NW-9), so that link is unshaped during the fault. Fine for loss and delay; to keep shaping, netem and tbf would have to be chained.
