"""Generate the Grafana link dashboard from lab/topology.yaml and the metric catalogue (DO-8a, D-029).

One panel per signal the network team looks at during a fault or congestion run (NW-9):
  - link utilisation per direction (%), measured at the link's a-end router interface (Metrics.md R2)
  - queue drops per router interface (packets/s)
  - probe loss per hop (%) and probe RTT per hop (ms), for the 8 hop probes (Metrics.md R3)

The PromQL comes from backend/config/metric-catalog.json, filled in the same way the back-end
fills it ({selector}, {window}), so the dashboard and /api/links/metrics show the same numbers.
Queue drops have no catalogue query yet (V5); QDISC_DROPS below is the assumed node_exporter name.

Usage (from the repository root):
  python3 scripts/grafana_dashboard.py lab/topology.yaml backend/config/metric-catalog.json \\
      > ops/grafana/dashboards/pathlens-links.json
Needs PyYAML.
"""
import argparse
import json
import pathlib

import yaml

DATASOURCE = {"type": "prometheus", "uid": "prometheus"}
# Assumption until V5 (Metrics.md R2): node_exporter's qdisc collector, labels as the interface series.
QDISC_DROPS = "rate(node_qdisc_drops_total{selector}[{window}])"
# Map colours (Baseline §4.3, D-015): warning from 80 % utilisation or any loss, critical from 95 % or 5 % loss.
UTIL_WARNING, UTIL_CRITICAL, LOSS_CRITICAL = 80, 95, 5


def catalogue(path):
    return {m["canonical"]: m for m in json.loads(pathlib.Path(path).read_text())["metrics"]}


def query(template, entry, values, windows):
    """Fill a catalogue template like the back-end's MetricCatalog.BuildQuery, for one target."""
    pairs = list(entry["matchers"].items()) + [(entry["labels"][role], value) for role, value in values.items()]
    selector = "{" + ",".join(f'{name}="{value}"' for name, value in pairs) + "}"
    window = {"rate": f"{windows['rate']}s", "loss": f"{windows['loss']}s", None: ""}[entry["window"]]
    return template.replace("{selector}", selector).replace("{window}", window)


def links(topology):
    interfaces = {i["id"]: i for n in topology["nodes"] for i in n.get("interfaces", [])}
    node_type = {n["id"]: n["type"] for n in topology["nodes"]}
    for link in topology["links"]:
        a, b = interfaces[link["a"]], interfaces[link["b"]]
        a_node, b_node = link["a"].split(":")[0], link["b"].split(":")[0]
        yield link, a, b, a_node, b_node, node_type[b_node] == "router"


def router_interfaces(topology):
    for n in topology["nodes"]:
        if n["type"] == "router":
            for i in n.get("interfaces", []):
                yield n["id"], i


def probes(topology):
    """The a-end probe of every link, plus the reverse probe when the b end is a router (D-023)."""
    for link, a, b, a_node, b_node, b_is_router in links(topology):
        yield link["id"], a_node, a["id"], b_node
        if b_is_router:
            yield link["id"], b_node, b["id"], a_node


def target(expr, legend, ref):
    return {"datasource": DATASOURCE, "expr": expr, "legendFormat": legend, "refId": ref, "range": True}


def ref_id(i):
    return chr(ord("A") + i) if i < 26 else f"A{i}"


def panel(pid, title, description, unit, targets, grid, thresholds=None, decimals=None):
    defaults = {"unit": unit, "min": 0,
                "custom": {"drawStyle": "line", "lineWidth": 1, "fillOpacity": 0, "showPoints": "never",
                           "spanNulls": False}}
    if decimals is not None:
        defaults["decimals"] = decimals
    if thresholds:
        defaults["thresholds"] = {"mode": "absolute", "steps": thresholds}
        defaults["custom"]["thresholdsStyle"] = {"mode": "line+area"}
    return {
        "id": pid, "type": "timeseries", "title": title, "description": description,
        "datasource": DATASOURCE, "gridPos": grid, "targets": targets,
        "fieldConfig": {"defaults": defaults, "overrides": []},
        "options": {"legend": {"displayMode": "table", "placement": "right", "calcs": ["lastNotNull", "max"]},
                    "tooltip": {"mode": "multi", "sort": "desc"}},
    }


def dashboard(topology, metrics, windows):
    util_targets = []
    for link, a, b, a_node, b_node, _ in links(topology):
        capacity = link["capacity_mbps"]
        for canonical, src, dst in (("tx_bps", a_node, b_node), ("rx_bps", b_node, a_node)):
            entry = metrics[canonical]
            bps = query(entry["promql"], entry, {"node": a_node, "device": a["id"].split(":", 1)[1]}, windows)
            util_targets.append(target(f"{bps} / ({capacity} * 1e6) * 100",
                                       f"{link['id']} {src}→{dst}", ref_id(len(util_targets))))

    drops_targets = []
    entry = metrics["qdisc_drops"]
    for node_id, i in router_interfaces(topology):
        expr = query(QDISC_DROPS, entry, {"node": node_id, "device": i["id"].split(":", 1)[1]}, windows)
        drops_targets.append(target(expr, f"{i['id']} ({i['link']})", ref_id(len(drops_targets))))

    loss_targets, rtt_targets = [], []
    for link_id, src, src_if, dst in probes(topology):
        legend = f"{src_if} → {dst} ({link_id})"
        loss, rtt = metrics["loss_pct"], metrics["latency_ms"]
        loss_targets.append(target(query(loss["promql"], loss, {"src_if": src_if, "dst": dst}, windows),
                                   legend, ref_id(len(loss_targets))))
        rtt_targets.append(target(query(rtt["promql"], rtt, {"src_if": src_if, "dst": dst}, windows),
                                  legend, ref_id(len(rtt_targets))))

    green, yellow, red = "green", "#EAB839", "red"
    panels = [
        panel(1, "Link utilisation (%)",
              "Per direction, at the link's a-end router interface: a→b = transmit, b→a = receive, "
              f"over capacity_mbps (Metrics.md R2). Rate window {windows['rate']} s, as the back-end. "
              f"Lines at {UTIL_WARNING} % (warning) and {UTIL_CRITICAL} % (critical), the map colours.",
              "percent", util_targets, {"x": 0, "y": 0, "w": 24, "h": 10},
              [{"color": green, "value": None}, {"color": yellow, "value": UTIL_WARNING},
               {"color": red, "value": UTIL_CRITICAL}], 1),
        panel(2, "Queue drops (packets/s)",
              "Packets dropped by the queue (tc) on each router interface, rate over "
              f"{windows['rate']} s. Metric name assumed until lab check V5.",
              "pps", drops_targets, {"x": 0, "y": 10, "w": 24, "h": 8}, decimals=1),
        panel(3, "Probe loss per hop (%)",
              "ICMP hop probes (Metrics.md R3): loss over the last "
              f"{windows['loss']} s, as the back-end. Any loss is a warning, {LOSS_CRITICAL} % is critical.",
              "percent", loss_targets, {"x": 0, "y": 18, "w": 12, "h": 9},
              [{"color": green, "value": None}, {"color": yellow, "value": 0.001},
               {"color": red, "value": LOSS_CRITICAL}], 1),
        panel(4, "Probe RTT per hop (ms)",
              "ICMP hop probes (Metrics.md R3): round-trip time of the last probe.",
              "ms", rtt_targets, {"x": 12, "y": 18, "w": 12, "h": 9}, decimals=2),
    ]
    return {
        "uid": "pathlens-links",
        "title": "PathLens: links",
        "description": "Generated by scripts/grafana_dashboard.py from lab/topology.yaml and "
                       "backend/config/metric-catalog.json. Do not edit by hand.",
        "tags": ["pathlens"],
        "editable": False,
        "timezone": "utc",
        "time": {"from": "now-15m", "to": "now"},
        "refresh": "5s",
        "schemaVersion": 39,
        "version": 1,
        "panels": panels,
        "templating": {"list": []},
        "annotations": {"list": []},
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("topology")
    parser.add_argument("catalogue")
    # Same defaults as Metrics:RateWindowSeconds and Metrics:LossWindowSeconds (MetricsOptions).
    parser.add_argument("--rate-window", type=int, default=5)
    parser.add_argument("--loss-window", type=int, default=30)
    args = parser.parse_args()
    topology = yaml.safe_load(pathlib.Path(args.topology).read_text())
    result = dashboard(topology, catalogue(args.catalogue), {"rate": args.rate_window, "loss": args.loss_window})
    print(json.dumps(result, indent=2, ensure_ascii=False))


if __name__ == "__main__":
    main()
