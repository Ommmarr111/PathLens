#!/usr/bin/env python3
"""1 s against 5 min (NW-15): what the microburst runs of a fault log look like at each resolution.

    python3 scripts/faults/burst_resolution.py <fault_log.json> <output folder> [--prometheus URL]

Both readings come from the same 1 s samples in Prometheus (P2 Technical Baseline §4.10), so both see the
same traffic. "1 s" is the utilisation from one sample to the next. "5 min" is the average over the last
five minutes, which is what a poller that reads the interface counter every five minutes reports; the
script takes the highest one of every possible polling moment, so the comparison favours the poller.

Writes burst-resolution.json (the numbers) and burst-resolution.svg (the chart), and prints a table.
Only completed runs count. Run it within Prometheus' 7 days of retention.
"""
import argparse
import json
import pathlib
import sys
import urllib.parse
import urllib.request
from datetime import datetime
from html import escape

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[1]))
import ai_contracts  # noqa: E402

POLL_S = 300
BUSY_PCT = 95
CHART_BEFORE_S, CHART_AFTER_S = 60, 60

# Chart colours: blue for 1 s, orange for 5 min.
ONE_S, FIVE_MIN, INK, MUTED, GRID = "#257de0", "#f47230", "#191919", "#666666", "#e6e6e6"
WIDTH, PANEL, LEFT, RIGHT, TOP, GAP = 860, 170, 56, 150, 74, 62


def read(prometheus, promql, start, end):
    """[(Unix time, value)] of a single series, one per second."""
    params = urllib.parse.urlencode({"query": promql, "start": start, "end": end, "step": 1})
    with urllib.request.urlopen(f"{prometheus}/api/v1/query_range?{params}", timeout=30) as resp:
        series = json.load(resp)["data"]["result"]
    if len(series) != 1:
        raise SystemExit(f"{promql}: {len(series)} series in Prometheus, expected 1")
    return [(float(t), float(v)) for t, v in series[0]["values"]]


def summarise(run, capacity_mbps, one_s, five_min, probe_ms, probe_ms_5min):
    """The numbers of one run. one_s and probe_ms cover the run; the 5 min series cover every polling
    moment whose five minutes contain at least part of it."""
    return {
        "run_id": run["run_id"], "scenario_id": run["scenario_id"], "link": run["target_link"],
        "capacity_mbps": capacity_mbps,
        "util_peak_1s_pct": round(max(v for _, v in one_s), 1),
        "util_peak_5min_pct": round(max(v for _, v in five_min), 1),
        "seconds_at_least_95_pct": sum(v >= BUSY_PCT for _, v in one_s),
        "checkout_peak_1s_ms": round(max(v for _, v in probe_ms), 1),
        "checkout_peak_5min_ms": round(max(v for _, v in probe_ms_5min), 1),
    }


def path(points, start, end, top):
    """SVG path of (time, percent) points inside one panel."""
    plot = WIDTH - LEFT - RIGHT
    return "M" + "L".join(f"{LEFT + (t - start) / (end - start) * plot:.1f} "
                          f"{top + PANEL * (1 - min(v, 100) / 100):.1f}" for t, v in points if start <= t <= end)


def chart(panels):
    """One panel per run: (summary, run start, run end, 1 s points, 5 min points)."""
    height = TOP + len(panels) * (PANEL + GAP)
    text = f'font-family="system-ui, sans-serif" font-size="12" fill="{MUTED}"'
    out = [f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {WIDTH} {height}" role="img" '
           'aria-label="Link utilisation during microbursts, read every second and every five minutes">',
           f'<rect width="{WIDTH}" height="{height}" fill="#ffffff"/>',
           f'<text x="{LEFT}" y="24" {text.replace(MUTED, INK).replace("12", "16")} font-weight="600">'
           'Microbursts: seen every second, hidden at five minutes</text>',
           f'<text x="{LEFT}" y="44" {text}>Link utilisation, % of capacity. Time in seconds from the first burst\'s start command.</text>']
    for index, (summary, run_start, run_end, one_s, five_min) in enumerate(panels):
        top = TOP + index * (PANEL + GAP) + 14
        start, end = run_start - CHART_BEFORE_S, run_end + CHART_AFTER_S
        plot = WIDTH - LEFT - RIGHT
        out.append(f'<text x="{LEFT}" y="{top - 8}" {text.replace(MUTED, INK)} font-weight="600">'
                   f'{escape(summary["link"])} ({summary["capacity_mbps"]} Mbit/s)</text>')
        for pct in (0, 50, 100):
            y = top + PANEL * (1 - pct / 100)
            out.append(f'<line x1="{LEFT}" x2="{LEFT + plot}" y1="{y}" y2="{y}" stroke="{GRID}"/>'
                       f'<text x="{LEFT - 8}" y="{y + 4}" text-anchor="end" {text}>{pct}</text>')
        for second in range(-CHART_BEFORE_S, int(end - run_start) + 1, 30):
            x = LEFT + (second + CHART_BEFORE_S) / (end - start) * plot
            out.append(f'<text x="{x:.1f}" y="{top + PANEL + 18}" text-anchor="middle" {text}>{second}</text>')
        for points, colour in ((one_s, ONE_S), (five_min, FIVE_MIN)):
            out.append(f'<path d="{path(points, start, end, top)}" fill="none" stroke="{colour}" '
                       'stroke-width="2" stroke-linejoin="round"/>')
        shown = [v for t, v in five_min if start <= t <= end]
        for name, value, colour, y in (
                ("Every second", summary["util_peak_1s_pct"], ONE_S, top + 6),
                ("5-minute average", summary["util_peak_5min_pct"], FIVE_MIN,
                 top + PANEL * (1 - shown[-1] / 100) - 14)):
            x = LEFT + plot + 12
            out.append(f'<line x1="{x}" x2="{x + 14}" y1="{y}" y2="{y}" stroke="{colour}" stroke-width="2"/>'
                       f'<text x="{x + 20}" y="{y + 4}" {text.replace(MUTED, INK)}>{name}</text>'
                       f'<text x="{x + 20}" y="{y + 19}" {text}>peak {value:.0f} %</text>')
    return "\n".join(out + ["</svg>"]) + "\n"


def main():
    parser = argparse.ArgumentParser(description="Compare the microburst runs of a fault log at 1 s and at 5 min.")
    parser.add_argument("fault_log")
    parser.add_argument("output")
    parser.add_argument("--prometheus", default="http://localhost:9090")
    args = parser.parse_args()

    topology = ai_contracts.load_topology()
    runs = [run for run in json.loads(pathlib.Path(args.fault_log).read_text())["runs"]
            if run["fault_type"] == "microburst" and run["status"] == "completed"]
    if not runs:
        raise SystemExit(f"{args.fault_log} has no completed microburst run")

    summaries, panels = [], []
    for run in runs:
        start, end = (datetime.fromisoformat(run[key].replace("Z", "+00:00")).timestamp() for key in ("start", "end"))
        capacity = topology.links[run["target_link"]]["capacity_mbps"]
        node, device = run["target"].split(":")
        sent = f'node_network_transmit_bytes_total{{job="node-exporter-fast",node="{node}",device="{device}"}}'
        percent = f"* 8 / {capacity * 10**6} * 100"
        probe = 'probe_duration_seconds{job="uptime_checkout"}'
        one_s = read(args.prometheus, f"irate({sent}[3s]) {percent}", start - CHART_BEFORE_S, end + CHART_AFTER_S)
        five_min = read(args.prometheus, f"rate({sent}[{POLL_S}s]) {percent}", start - CHART_BEFORE_S, end + POLL_S)
        probe_ms = read(args.prometheus, f"{probe} * 1000", start, end)
        probe_5min = read(args.prometheus, f"avg_over_time({probe}[{POLL_S}s]) * 1000", start, end + POLL_S)
        summary = summarise(run, capacity, [p for p in one_s if start <= p[0] <= end],
                            [p for p in five_min if p[0] >= start], probe_ms, probe_5min)
        summaries.append(summary)
        panels.append((summary, start, end, one_s, five_min))

    output = pathlib.Path(args.output)
    output.mkdir(parents=True, exist_ok=True)
    (output / "burst-resolution.json").write_text(json.dumps(summaries, indent=2) + "\n")
    (output / "burst-resolution.svg").write_text(chart(panels))
    print(f"{'run':10} {'link':5} {'util 1 s':>9} {'util 5 min':>11} {'s at >= 95 %':>13} {'checkout 1 s':>13} {'5 min':>9}")
    for s in summaries:
        print(f"{s['run_id']:10} {s['link']:5} {s['util_peak_1s_pct']:7.1f} % {s['util_peak_5min_pct']:9.1f} % "
              f"{s['seconds_at_least_95_pct']:13} {s['checkout_peak_1s_ms']:10.1f} ms {s['checkout_peak_5min_ms']:6.1f} ms")


if __name__ == "__main__":
    main()
