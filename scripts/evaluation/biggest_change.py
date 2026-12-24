"""The simple comparison for the evaluation (D-086): blame whatever changed most. evaluate.py runs it on every bundle.

It stands for reading a list of metrics without knowing the system: no topology, no thresholds, no layers. An analyzer that
is not clearly better than this adds little. It is not a person's diagnosis, and the results must not call it one.

- Every metric that belongs to one component is compared with its own baseline: how many times higher is it now?
- Values below 1 (ms, % or packets/s) count as 1, so 0.2 to 0.4 ms is no change. This is the only number in it, and it was
  chosen before the evaluation batch: do not tune it on the results.
- Success is turned into failure (100 - success), so for every metric higher is worse.
- A component is as suspicious as its metric that changed most. The three highest are the suspects.
- What the client sees of checkout (http_uptime, client_ms) and the time outside the database belong to no component, so they
  are left out.
"""
import time
from datetime import datetime, timezone

NAME, VERSION = "biggest-change", "1"
FLOOR = 1


def metrics(bundle):
    """(kind, id, JSON Pointer, baseline, now) of every metric that has both values, higher is worse."""
    def signal(kind, name, pointer, value, turn=lambda v: v):
        if value["status"] == "ok" and value["baseline"] is not None and value["current"] is not None:
            yield kind, name, pointer, turn(value["baseline"]), turn(value["current"])

    failed = lambda success_pct: 100 - success_pct  # noqa: E731
    for i, link in enumerate(bundle["links"]):
        for j, direction in enumerate(link["utilisation"]):
            yield from signal("link", link["link_id"], f"/links/{i}/utilisation/{j}/util_pct", direction["util_pct"])
        for j, probe in enumerate(link["probes"]):
            for key in ("loss_pct", "latency_ms"):
                yield from signal("link", link["link_id"], f"/links/{i}/probes/{j}/{key}", probe[key])
        yield from signal("link", link["link_id"], f"/links/{i}/qdisc_drops_per_s", link["qdisc_drops_per_s"])
    for i, node in enumerate(bundle["nodes"]):
        yield from signal("node", node["node_id"], f"/nodes/{i}/cpu_pct", node["cpu_pct"])
        yield from signal("node", node["node_id"], f"/nodes/{i}/container_up", node["container_up"], lambda up: failed(100 * up))
    dns = bundle["service_probes"]["dns"]
    yield from signal("node", dns["target"], "/service_probes/dns/success_pct", dns["success_pct"], failed)
    yield from signal("node", dns["target"], "/service_probes/dns/lookup_ms", dns["lookup_ms"])
    calls = bundle["db_calls"]
    before, now = calls["server_ms"]["baseline"]["p95"], calls["server_ms"]["current"]["p95"]
    if before is not None and now is not None:
        yield "node", calls["to"], "/db_calls/server_ms/current/p95", before, now


def analyze(bundle):
    """An analysis result (contracts/ai/analysis-result.schema.json). Its kind is rules: it is one rule, without a model."""
    started = time.perf_counter()
    layers = {(c["kind"], c["id"]): c["layer"] for c in bundle["candidates"]}
    worst = {}
    for kind, name, pointer, before, now in metrics(bundle):
        times = max(now, FLOOR) / max(before, FLOOR)
        if times > 1 and (kind, name) in layers and times > worst.get((kind, name), (1,))[0]:
            worst[kind, name] = times, pointer, before, now
    # Equal changes stay in the order of the bundle's candidates.
    first = sorted((key for key in layers if key in worst), key=lambda key: -worst[key][0])[:3]
    total = sum(worst[key][0] for key in first)
    suspects = []
    for rank, key in enumerate(first, 1):
        times, pointer, before, now = worst[key]
        suspects.append({
            "rank": rank, "kind": key[0], "id": key[1], "layer": layers[key], "confidence": round(times / total, 3),
            "evidence": [{"pointer": pointer, "observation": f"From {before:.3g} to {now:.3g}, {times:.1f} times"}],
            "explanation": "One of its metrics changed more than those of the other components.",
        })
    return {
        "schema_version": "1.0", "bundle_id": bundle["bundle_id"],
        "analyzer": {"kind": "rules", "name": NAME, "version": VERSION, "model": None},
        "produced_at": datetime.now(timezone.utc).isoformat().replace("+00:00", "Z"),
        "duration_ms": round((time.perf_counter() - started) * 1000, 3),
        "status": "ok" if suspects else "insufficient_evidence",
        "layer": {"value": suspects[0]["layer"] if suspects else None, "confidence": suspects[0]["confidence"] if suspects else 0.0},
        "suspects": suspects,
        "summary": f"{suspects[0]['id']} changed most." if suspects else "No metric of a component rose.",
    }
