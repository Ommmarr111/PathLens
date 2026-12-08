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
- **One output shape for both analyzers.** `analyzer.kind` is `rules` or `ai`; `duration_ms` feeds the latency comparison; `status: insufficient_evidence` is the only allowed way to name no suspect.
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

Not written yet.
