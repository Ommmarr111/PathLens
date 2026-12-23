"""BE-9 calibration (P2 Technical Baseline §4.2): what the HTTP uptime probe reads with no fault, and how each
fault of a fault log looks through the detector's window.

Reads the raw 1 s samples of job uptime_checkout from Prometheus. Then, every INTERVAL_S seconds, takes the
mean duration of the answered probes (HTTP status not 0) and the share of failed probes of the last WINDOW_S
seconds, as the detector does, and prints
  quiet   spread of the samples and of the window means; for each candidate SlowMs, how often a symptom would
          have opened (OPEN_AFTER evaluations in a row)
  faults  for each run: the highest window mean, the highest failed share, and seconds from the fault's start
          to the opening for each candidate SlowMs ("-" = never)
A measurement, not a gate: it always exits 0 when it could read the samples.
Usage: python3 -I detection-calibration.py QUIET_START QUIET_END [fault_log.json]   (Unix seconds)
"""
import json
import os
import statistics
import sys
import urllib.parse
import urllib.request
from datetime import datetime

PROMETHEUS = os.environ.get("PROMETHEUS_URL", "http://localhost:9090")
INTERVAL_S, WINDOW_S, OPEN_AFTER = 5, 15, 2
ERRORS_PCT = [5, 10, 20, 30, 50]
SLOW_MS = [10, 15, 20, 25, 30, 40, 50, 75, 100]


def raw(metric, start, end):
    """{sample time: value} of the probe between two times (a range selector returns the stored samples)."""
    params = {"query": f'{metric}{{job="uptime_checkout"}}[{int(end - start)}s]', "time": end}
    with urllib.request.urlopen(f"{PROMETHEUS}/api/v1/query?" + urllib.parse.urlencode(params), timeout=60) as resp:
        result = json.load(resp)["data"]["result"]
    return {float(t): float(v) for t, v in result[0]["values"]} if result else {}


def windows(start, end):
    """(evaluation time, mean ms of the answered probes, failed share in %) every INTERVAL_S."""
    duration, success, status = (raw(m, start - WINDOW_S, end) for m in
                                 ("probe_duration_seconds", "probe_success", "probe_http_status_code"))
    found, at = [], start
    while at <= end:
        ms = [v * 1000 for t, v in duration.items() if at - WINDOW_S < t <= at and status.get(t)]
        ok = [v for t, v in success.items() if at - WINDOW_S < t <= at]
        if ok:
            found.append((at, statistics.mean(ms) if ms else 0, 100 * (1 - statistics.mean(ok))))
        at += INTERVAL_S
    return found


def openings(points, symptom):
    """Times at which a symptom has been true OPEN_AFTER evaluations in a row (first of each streak)."""
    streak, times = 0, []
    for point in points:
        streak = streak + 1 if symptom(point) else 0
        if streak == OPEN_AFTER:
            times.append(point[0])
    return times


def spread(values):
    ordered = sorted(values)
    at = lambda p: ordered[min(len(ordered) - 1, int(p * len(ordered)))]  # noqa: E731
    return f"mean {statistics.mean(ordered):.1f}, p50 {at(.5):.1f}, p95 {at(.95):.1f}, p99 {at(.99):.1f}, max {ordered[-1]:.1f}"


quiet_start, quiet_end = float(sys.argv[1]), float(sys.argv[2])
samples = [v * 1000 for v in raw("probe_duration_seconds", quiet_start, quiet_end).values()]
failures = sum(v == 0 for v in raw("probe_success", quiet_start, quiet_end).values())
points = windows(quiet_start + WINDOW_S, quiet_end)
print(f"quiet: {(quiet_end - quiet_start) / 60:.0f} min, {len(samples)} probes, {failures} failed")
print(f"  probe ms        {spread(samples)}")
print(f"  {WINDOW_S} s mean ms    {spread([p[1] for p in points])}")
print(f"  {WINDOW_S} s failed %   max {max(p[2] for p in points):.1f}")
for slow in SLOW_MS:
    print(f"  SlowMs {slow:>3}: {sum(p[1] >= slow for p in points):>3} windows over, "
          f"{len(openings(points, lambda p: p[1] >= slow))} false openings")

if len(sys.argv) > 3:
    print(f"\nfaults: seconds from the start of the fault to the opening, by SlowMs {SLOW_MS}; then by ErrorsPct {ERRORS_PCT}")
    for run in json.load(open(sys.argv[3]))["runs"]:
        start, end = (datetime.fromisoformat(run[k].replace("Z", "+00:00")).timestamp() for k in ("start", "end"))
        points = windows(start, end + 30)
        late = []
        for symptom in [lambda p, s=slow: p[1] >= s for slow in SLOW_MS] + [lambda p, e=share: p[2] >= e for share in ERRORS_PCT]:
            times = openings(points, symptom)
            late.append(f"{times[0] - start:.0f}" if times else "-")
        print(f"  {run['scenario_id']:18} max mean {max(p[1] for p in points):6.1f} ms, max failed {max(p[2] for p in points):5.1f} %: "
              f"{' '.join(late[:len(SLOW_MS)])}; {' '.join(late[len(SLOW_MS):])}")
