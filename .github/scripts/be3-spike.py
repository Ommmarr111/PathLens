"""BE-3 spike: can server_ms come from PostgreSQL's JSON log (option B)? (Baseline §7.3)

Runs on the Compose (checkout, its demo database, Collector, Tempo, back-end; on the lab since D-034), already up
with statement logging off. Phases, each a fresh demo database and 100 POST /checkout calls
after a warm-up, alternating so that drift on the runner cancels out:

  S1  logging off   baseline client_ms                                      (ROUNDS + 1 phases)
  S2  logging on    client_ms with logging, log lines, pg_stat_statements   (ROUNDS phases)

Order: S1, S2, S1, S2, ... S1. Overhead = median of the S2 phase medians against the median of
the S1 phase medians. Then S3 (match every S2 DB span to its log lines and run the four timing checks), S4 (log bytes
per checkout request), S5 (time to read 60 minutes of log at the assumed demo load) and S6 (mean
of B against the pg_stat_statements mean). Prints a summary and writes all numbers to
<out>/be3-results.json. Exits non-zero only when the run itself breaks, not when B fails a
criterion: the numbers decide, in /docs/be-3-server-ms.md.

Usage:   python3 -I be3-spike.py <output folder>
Env:     COMPOSE (docker compose command with --profile lab or no-lab), TEMPO_URL, CHECKOUT_URL, DB_SERVICE,
         DEMO_LOAD_RPS (assumed demo load, checkout requests per second),
         DISK_BUDGET_MB (assumed budget for the log volume)
"""
import base64
import json
import os
import pathlib
import re
import shlex
import statistics
import subprocess
import sys
import tempfile
import time
import urllib.error
import urllib.parse
import urllib.request
from datetime import datetime, timezone

COMPOSE = shlex.split(os.environ["COMPOSE"])
TEMPO = os.environ.get("TEMPO_URL", "http://localhost:3200")
CHECKOUT = os.environ.get("CHECKOUT_URL", "http://localhost:8081")
# Compose service of the demo database: database-nolab without the lab, database-app on the lab (D-034).
DB_SERVICE = os.environ.get("DB_SERVICE", "database-nolab")
DEMO_LOAD_RPS = float(os.environ.get("DEMO_LOAD_RPS", "5"))
DISK_BUDGET_MB = float(os.environ.get("DISK_BUDGET_MB", "1024"))
CALLS = 100
ROUNDS = int(os.environ.get("ROUNDS", "3"))
WARMUP = 30
PRECISION_MS = 1.0  # jsonlog timestamps have millisecond precision (V19)
OUT = pathlib.Path(sys.argv[1])
OUT.mkdir(parents=True, exist_ok=True)

COMMENT = re.compile(r"/\* pathlens trace_id=([0-9a-f]{32}) span_id=([0-9a-f]{16}) \*/")
STEP = re.compile(r"^duration: ([0-9.]+) ms  (parse|bind|execute) [^:]*: ")


# ---------- helpers ----------

def http(method, url, body=None, timeout=15):
    data = json.dumps(body).encode() if body is not None else None
    req = urllib.request.Request(url, data=data, method=method)
    req.add_header("Accept", "application/json")
    if data is not None:
        req.add_header("Content-Type", "application/json")
    try:
        with urllib.request.urlopen(req, timeout=timeout) as resp:
            return resp.status, resp.read().decode()
    except urllib.error.HTTPError as err:
        return err.code, err.read().decode()
    except (urllib.error.URLError, ConnectionError, TimeoutError) as err:
        return 0, str(err)


def compose(*args, env=None, capture=True):
    full_env = dict(os.environ, **(env or {}))
    result = subprocess.run(COMPOSE + list(args), env=full_env, check=True,
                            capture_output=capture, text=True)
    return result.stdout


def db_sql(sql):
    return compose("exec", "-T", DB_SERVICE, "psql", "-U", "checkout", "-d", "checkout", "-Atc", sql).strip()


def wait_for(what, check, timeout_s=180):
    deadline = time.time() + timeout_s
    while time.time() < deadline:
        if check():
            return
        time.sleep(2)
    sys.exit(f"{what} not ready after {timeout_s}s")


def checkout_call(i):
    return http("POST", CHECKOUT + "/checkout", {"product_id": 1 + i % 5, "quantity": 1})


def attr_value(value):
    for key in ("stringValue", "intValue", "boolValue", "doubleValue"):
        if key in value:
            return value[key]
    return value


def to_hex(value):
    if len(value) in (16, 32) and all(c in "0123456789abcdefABCDEF" for c in value):
        return value.lower()
    return base64.b64decode(value).hex()


def db_spans(trace_json):
    trace = trace_json.get("trace", trace_json)
    for rs in trace.get("resourceSpans", trace.get("batches", [])):
        for ss in rs.get("scopeSpans", []):
            for span in ss.get("spans", []):
                attrs = {a["key"]: attr_value(a["value"]) for a in span.get("attributes", [])}
                if span.get("kind") in ("SPAN_KIND_CLIENT", 3) and "db.system.name" in attrs:
                    yield {
                        "trace_id": to_hex(span["traceId"]).rjust(32, "0"),
                        "span_id": to_hex(span["spanId"]).rjust(16, "0"),
                        "start_ns": int(span["startTimeUnixNano"]),
                        "end_ns": int(span["endTimeUnixNano"]),
                        "query": attrs.get("db.query.text", ""),
                    }


def round3(x):
    # Same rounding as the back-end (Rounding.Round3: away from zero).
    from decimal import Decimal, ROUND_HALF_UP
    return float(Decimal(repr(x)).quantize(Decimal("0.001"), rounding=ROUND_HALF_UP))


def log_time_ns(text):
    # "2026-12-04 17:24:25.869 UTC"
    dt = datetime.strptime(text.removesuffix(" UTC"), "%Y-%m-%d %H:%M:%S.%f").replace(tzinfo=timezone.utc)
    return int(dt.timestamp() * 1000) * 1_000_000


# ---------- phases ----------

def fresh_database(log_min_ms):
    """Recreates only the demo database with the given log_min_duration_statement."""
    compose("up", "-d", "--force-recreate", "--no-deps", DB_SERVICE,
            env={"DEMO_DB_LOG_MIN_DURATION_MS": str(log_min_ms)})
    wait_for("demo database", lambda: subprocess.run(
        # Over TCP: the image's init server listens on the socket only, so this waits for the real one.
        COMPOSE + ["exec", "-T", DB_SERVICE, "pg_isready", "-h", "127.0.0.1", "-U", "checkout", "-d", "checkout"],
        capture_output=True).returncode == 0)
    setting = db_sql("SHOW log_min_duration_statement;")
    expected = "-1" if log_min_ms < 0 else "0"
    if setting != expected:
        sys.exit(f"log_min_duration_statement is {setting}, expected {expected}")


def warm_up():
    # checkout's pooled connections broke with the old database container: the first calls may fail.
    ok_in_a_row = 0
    for i in range(WARMUP * 4):
        status, _ = checkout_call(i)
        ok_in_a_row = ok_in_a_row + 1 if status == 201 else 0
        if i >= WARMUP and ok_in_a_row >= 10:
            return
        time.sleep(0.05)
    sys.exit("checkout did not recover after the database restart")


def run_calls():
    t0_ns = time.time_ns()
    statuses = [checkout_call(i)[0] for i in range(CALLS)]
    t1_ns = time.time_ns()
    bad = [s for s in statuses if s != 201]
    if bad:
        sys.exit(f"{len(bad)} of {CALLS} checkout calls failed: {sorted(set(bad))}")
    return t0_ns, t1_ns


def spans_between(t0_ns, t1_ns):
    """All DB CLIENT spans of the checkout traces that started in [t0, t1]."""
    params = urllib.parse.urlencode({
        "q": '{ resource.service.name = "checkout" }',
        "start": t0_ns // 1_000_000_000 - 1, "end": t1_ns // 1_000_000_000 + 2, "limit": 1000})
    deadline = time.time() + 180
    while True:
        status, text = http("GET", f"{TEMPO}/api/search?{params}", timeout=30)
        traces = [t for t in (json.loads(text).get("traces", []) if status == 200 else [])
                  if t0_ns <= int(t["startTimeUnixNano"]) <= t1_ns]
        if len(traces) >= CALLS or time.time() > deadline:
            break
        time.sleep(5)
    if len(traces) != CALLS:
        sys.exit(f"Tempo has {len(traces)} traces for the run, expected {CALLS}")
    time.sleep(10)  # let late spans of the last traces arrive
    spans = []
    for t in traces:
        trace_id = t["traceID"].rjust(32, "0")
        status, text = http("GET", f"{TEMPO}/api/v2/traces/{trace_id}", timeout=30)
        if status != 200:
            sys.exit(f"trace {trace_id}: HTTP {status}")
        spans.extend(db_spans(json.loads(text)))
    for s in spans:
        s["client_ms"] = round3((s["end_ns"] - s["start_ns"]) / 1e6)
    if len(spans) != 2 * CALLS:
        sys.exit(f"{len(spans)} DB spans, expected {2 * CALLS} (two statements per checkout call)")
    return spans


def phase(name, log_min_ms):
    print(f"\n=== {name}: log_min_duration_statement = {log_min_ms}")
    fresh_database(log_min_ms)
    warm_up()
    db_sql("SELECT pg_stat_statements_reset();")
    t0, t1 = run_calls()
    pgss = None
    if log_min_ms == 0:
        row = db_sql("SELECT sum(calls), sum(total_exec_time) FROM pg_stat_statements "
                     "WHERE query ILIKE '%pathlens trace_id=%';")
        calls, total = row.split("|")
        pgss = {"calls": int(calls), "mean_exec_ms": float(total) / int(calls)}
    spans = spans_between(t0, t1)
    medians = statistics.median(s["client_ms"] for s in spans)
    print(f"{name}: {len(spans)} DB spans, median client_ms {medians:.3f}, run {(t1 - t0) / 1e9:.1f}s")
    return {"name": name, "t0_ns": t0, "t1_ns": t1, "spans": spans, "median_client_ms": medians, "pgss": pgss}


# ---------- S3 to S6 ----------

def read_log():
    """The JSON log as the back-end sees it: through its read-only mount."""
    raw = compose("exec", "-T", "backend", "sh", "-c", "cat /pg-log/*.json")
    path = OUT / "s2-pg-log.json"
    path.write_text(raw)
    return raw.splitlines()


def match(spans, lines):
    steps = {}
    for raw in lines:
        if "pathlens trace_id=" not in raw:
            continue
        entry = json.loads(raw)
        msg = entry.get("message", "")
        comment, step = COMMENT.search(msg), STEP.match(msg)
        if not comment or not step:
            continue
        key = (comment.group(1), comment.group(2))
        steps.setdefault(key, []).append({
            "step": step.group(2), "ms": float(step.group(1)), "ts_ns": log_time_ns(entry["timestamp"]),
            "bytes": len(raw.encode()) + 1})
    results = []
    for s in spans:
        found = steps.get((s["trace_id"], s["span_id"]), [])
        kinds = [f["step"] for f in found]
        r = {"span_id": s["span_id"], "client_ms": s["client_ms"], "lines": len(found), "steps": kinds}
        if not found:
            r["status"] = "unmatched"
        elif kinds.count("execute") != 1 or kinds.count("parse") > 1 or kinds.count("bind") > 1:
            r["status"] = "ambiguous"  # check 2: one statement per span
        else:
            total = round3(sum(f["ms"] for f in found))
            execute = round3(next(f["ms"] for f in found if f["step"] == "execute"))
            start_ns = min(f["ts_ns"] - int(f["ms"] * 1e6) for f in found)
            end_ns = max(f["ts_ns"] for f in found)
            tol = int(PRECISION_MS * 1e6)
            inside = s["start_ns"] - tol <= start_ns and end_ns <= s["end_ns"] + tol  # check 3
            sized = 0 < total <= s["client_ms"]  # check 4
            r.update(server_ms_sum=total, server_ms_execute=execute,
                     status="measured" if inside and sized else "out_of_bounds",
                     inside=inside, sized=sized)
        results.append(r)
    return results, steps


def read_time(lines, bytes_per_request):
    """S5: write 60 minutes of log at the assumed demo load from the real lines, then time a read."""
    hour_bytes = bytes_per_request * DEMO_LOAD_RPS * 3600
    body = ("\n".join(lines) + "\n").encode()
    path = pathlib.Path(tempfile.gettempdir()) / "be3-hour.json"
    with path.open("wb") as f:
        written = 0
        while written < hour_bytes:
            f.write(body)
            written += len(body)
    started = time.perf_counter()
    found = 0
    with path.open("rb") as f:
        for raw in f:
            if b"pathlens trace_id=" in raw:
                entry = json.loads(raw)
                if COMMENT.search(entry["message"]) and STEP.match(entry["message"]):
                    found += 1
    seconds = time.perf_counter() - started
    size = path.stat().st_size
    path.unlink()
    return {"bytes": size, "seconds": seconds, "lines_parsed": found, "mb_per_s": size / 1e6 / seconds}


def main():
    phases = [phase("S1-1", -1)]
    for i in range(1, ROUNDS + 1):
        phases += [phase(f"S2-{i}", 0), phase(f"S1-{i + 1}", -1)]
    off = [p for p in phases if p["pgss"] is None]
    on = [p for p in phases if p["pgss"] is not None]
    baseline = statistics.median(p["median_client_ms"] for p in off)
    with_logging = statistics.median(p["median_client_ms"] for p in on)
    overhead_pct = (with_logging - baseline) / baseline * 100
    pooled_off = statistics.median(s["client_ms"] for p in off for s in p["spans"])
    pooled_on = statistics.median(s["client_ms"] for p in on for s in p["spans"])

    on_spans = [s for p in on for s in p["spans"]]
    lines = read_log()
    results, steps = match(on_spans, lines)
    measured = [r for r in results if r["status"] == "measured"]
    match_pct = len(measured) / len(results) * 100

    run_keys = {(s["trace_id"], s["span_id"]) for s in on_spans}
    run_bytes = sum(f["bytes"] for k, v in steps.items() if k in run_keys for f in v)
    bytes_per_request = run_bytes / (CALLS * len(on))
    mb_per_hour = bytes_per_request * DEMO_LOAD_RPS * 3600 / 1e6
    # database-log-cleanup keeps at most 4 hourly files: the current one and 3 finished ones (D-026).
    files_kept_mb = mb_per_hour * 4
    max_rps_budget = DISK_BUDGET_MB * 1e6 / (bytes_per_request * 3600 * 4)
    s5 = read_time([line for line in lines if line.strip()], bytes_per_request)
    max_rps_read = DEMO_LOAD_RPS / s5["seconds"]

    b_mean_execute = statistics.mean(r["server_ms_execute"] for r in measured) if measured else None
    b_mean_sum = statistics.mean(r["server_ms_sum"] for r in measured) if measured else None
    pgss_calls = sum(p["pgss"]["calls"] for p in on)
    pgss_mean = sum(p["pgss"]["mean_exec_ms"] * p["pgss"]["calls"] for p in on) / pgss_calls
    agreement_pct = abs(b_mean_execute - pgss_mean) / pgss_mean * 100 if measured else None

    statuses, shapes = {}, {}
    for r in results:
        statuses[r["status"]] = statuses.get(r["status"], 0) + 1
        shape = "+".join(r["steps"]) or "none"
        shapes[shape] = shapes.get(shape, 0) + 1

    summary = {
        "calls_per_phase": CALLS, "db_spans_per_phase": 2 * CALLS, "rounds": ROUNDS,
        "assumptions": {"demo_load_rps": DEMO_LOAD_RPS, "disk_budget_mb": DISK_BUDGET_MB},
        "S1_phase_medians_client_ms": [p["median_client_ms"] for p in off],
        "S2_phase_medians_client_ms": [p["median_client_ms"] for p in on],
        "S1_median_of_medians": baseline, "S2_median_of_medians": with_logging,
        "S1_pooled_median": pooled_off, "S2_pooled_median": pooled_on,
        # Criterion 2 (Baseline §7.3): at most 10 %. Not met reliably on the lab; B is used anyway as a
        # documented deviation (D-036). The absolute overhead is reported too.
        "C2_logging_overhead_pct": overhead_pct, "C2_pass": overhead_pct <= 10,
        "C2_logging_overhead_ms": with_logging - baseline,
        "C2_pooled_overhead_pct": (pooled_on - pooled_off) / pooled_off * 100,
        "S3_statuses": statuses, "S3_log_line_shapes": shapes,
        "C1_measured_pct": match_pct, "C1_pass": match_pct >= 95,
        "S4_bytes_per_checkout_request": bytes_per_request, "S4_mb_per_hour": mb_per_hour,
        "S4_mb_kept_max_4_files": files_kept_mb, "C3_pass": files_kept_mb <= DISK_BUDGET_MB,
        "C3_max_rps_within_budget": max_rps_budget,
        "S5_hour_file_mb": s5["bytes"] / 1e6, "S5_read_seconds": s5["seconds"],
        "S5_read_mb_per_s": s5["mb_per_s"], "C4_pass": s5["seconds"] <= 1.0,
        "C4_max_rps_for_1s_read": max_rps_read,
        "S6_B_mean_execute_ms": b_mean_execute, "S6_B_mean_parse_bind_execute_ms": b_mean_sum,
        "S6_pg_stat_statements_mean_exec_ms": pgss_mean, "S6_pg_stat_statements_calls": pgss_calls,
        "C5_difference_pct": agreement_pct, "C5_pass": agreement_pct is not None and agreement_pct <= 20,
        "B_mean_client_ms_measured": statistics.mean(r["client_ms"] for r in measured) if measured else None,
    }
    summary["B_passes_all"] = all(summary[k] for k in ("C1_pass", "C2_pass", "C3_pass", "C4_pass", "C5_pass"))
    (OUT / "be3-results.json").write_text(json.dumps(
        {"summary": summary, "S3_per_span": results,
         "phases": [{k: v for k, v in p.items() if k != "spans"} | {"client_ms": [s["client_ms"] for s in p["spans"]]}
                    for p in phases]}, indent=2))
    print("\n===== BEGIN be3-summary =====")
    print(json.dumps(summary, indent=2))
    print("===== END be3-summary =====")


if __name__ == "__main__":
    main()
