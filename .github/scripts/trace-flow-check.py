"""End-to-end trace check (DO-4, V8, V10, V16): checkout -> Collector -> Tempo.

Sends known requests to checkout, waits until Tempo returns the traces, checks the DB CLIENT
spans against /contracts/span-attributes.md, and saves the real Tempo replies (they become the
back-end's test fixtures, Guidelines §9.3). Every reply is also printed between markers so it
can be read from the job log.

Usage: python3 -I trace-flow-check.py <output folder>
Environment: TEMPO_URL (default http://localhost:3200), CHECKOUT_URL (default http://localhost:8081),
EXPECTED_SERVER_ADDRESS (default "database", the no-lab alias; "10.0.6.10" in the lab)
"""
import base64
import json
import os
import pathlib
import secrets
import sys
import time
import urllib.error
import urllib.parse
import urllib.request

TEMPO = os.environ.get("TEMPO_URL", "http://localhost:3200")
CHECKOUT = os.environ.get("CHECKOUT_URL", "http://localhost:8081")
SERVER_ADDRESS = os.environ.get("EXPECTED_SERVER_ADDRESS", "database")
OUT = pathlib.Path(sys.argv[1])
OUT.mkdir(parents=True, exist_ok=True)

# Requests sent and the DB CLIENT spans each one must produce (Guidelines §14).
REQUESTS = [
    ("GET", "/products", None, 200, 1),
    ("GET", "/products", None, 200, 1),
    ("GET", "/products", None, 200, 1),
    ("POST", "/checkout", {"product_id": 1, "quantity": 2}, 201, 2),
    ("POST", "/checkout", {"product_id": 2, "quantity": 1}, 201, 2),
]
EXPECTED_DB_SPANS = sum(r[4] for r in REQUESTS)
SEARCH_QUERY = '{ resource.service.name = "checkout" }'


def http(method, url, body=None, accept="application/json"):
    data = json.dumps(body).encode() if body is not None else None
    req = urllib.request.Request(url, data=data, method=method)
    req.add_header("Accept", accept)
    if data is not None:
        req.add_header("Content-Type", "application/json")
    try:
        with urllib.request.urlopen(req, timeout=15) as resp:
            return resp.status, dict(resp.headers), resp.read().decode()
    except urllib.error.HTTPError as err:
        return err.code, dict(err.headers), err.read().decode()


def save(name, status, headers, body):
    record = {"status": status, "content_type": headers.get("Content-Type"), "body": body}
    (OUT / name).write_text(json.dumps(record, indent=2))
    print(f"===== BEGIN {name} =====")
    print(json.dumps(record, indent=2))
    print(f"===== END {name} =====")


def wait_until_ok(url, what, timeout_s=180):
    deadline = time.time() + timeout_s
    while time.time() < deadline:
        try:
            status, _, _ = http("GET", url)
            if status == 200:
                print(f"{what} is ready.")
                return
        except (urllib.error.URLError, ConnectionError, TimeoutError):
            pass
        time.sleep(2)
    sys.exit(f"{what} was not ready after {timeout_s}s ({url}).")


def attr_value(value):
    for key in ("stringValue", "intValue", "boolValue", "doubleValue"):
        if key in value:
            return value[key]
    return value


def span_id_hex(value):
    """Tempo may write IDs as hex or as base64 (protobuf JSON). Returns (hex, encoding)."""
    if len(value) in (16, 32) and all(c in "0123456789abcdefABCDEF" for c in value):
        return value.lower(), "hex"
    return base64.b64decode(value).hex(), "base64"


def spans_of(trace_json):
    trace = trace_json.get("trace", trace_json)
    for rs in trace.get("resourceSpans", trace.get("batches", [])):
        resource = {a["key"]: attr_value(a["value"]) for a in rs.get("resource", {}).get("attributes", [])}
        for ss in rs.get("scopeSpans", rs.get("instrumentationLibrarySpans", [])):
            for span in ss.get("spans", []):
                yield resource, ss.get("scope", {}).get("name"), span


def main():
    wait_until_ok(f"{TEMPO}/ready", "Tempo")
    wait_until_ok(f"{CHECKOUT}/health", "checkout")

    start = int(time.time()) - 5
    for method, path, body, expected_status, _ in REQUESTS:
        status, _, text = http(method, CHECKOUT + path, body)
        print(f"{method} {path} -> {status}")
        if status != expected_status:
            sys.exit(f"{method} {path} returned {status}, expected {expected_status}: {text}")

    # Search until all request traces are in Tempo (spans are batched by the SDK and the Collector).
    params = urllib.parse.urlencode({"q": SEARCH_QUERY, "start": start, "end": int(time.time()) + 60, "limit": 20})
    search_url = f"{TEMPO}/api/search?{params}"
    deadline = time.time() + 120
    while True:
        status, headers, text = http("GET", search_url)
        found = json.loads(text).get("traces", []) if status == 200 else []
        if len(found) >= len(REQUESTS) or time.time() > deadline:
            break
        time.sleep(3)
    save("search.json", status, headers, text)
    if len(found) < len(REQUESTS):
        sys.exit(f"Tempo search returned {len(found)} traces, expected {len(REQUESTS)}.")

    db_spans = []
    id_encodings = set()
    for i, entry in enumerate(found):
        trace_id = entry["traceID"]
        status, headers, text = http("GET", f"{TEMPO}/api/v2/traces/{trace_id}")
        save(f"trace-v2-{i}.json", status, headers, text)
        if i == 0:
            save("trace-v1-0.json", *http("GET", f"{TEMPO}/api/traces/{trace_id}"))
        if status != 200:
            sys.exit(f"Trace {trace_id} returned {status}.")
        for resource, scope, span in spans_of(json.loads(text)):
            attrs = {a["key"]: attr_value(a["value"]) for a in span.get("attributes", [])}
            hex_id, encoding = span_id_hex(span["spanId"])
            id_encodings.add(encoding)
            if span.get("kind") in ("SPAN_KIND_CLIENT", 3) and "db.system.name" in attrs:
                db_spans.append((resource, scope, span, attrs, hex_id))

    # V16: what Tempo answers for an unknown trace ID.
    unknown = secrets.token_hex(16)
    save("unknown-trace-v2.json", *http("GET", f"{TEMPO}/api/v2/traces/{unknown}"))
    save("unknown-trace-v1.json", *http("GET", f"{TEMPO}/api/traces/{unknown}"))

    print(f"ID encoding in trace replies: {sorted(id_encodings)}")
    print(f"DB CLIENT spans found: {len(db_spans)} (expected {EXPECTED_DB_SPANS})")
    problems = []
    if len(db_spans) != EXPECTED_DB_SPANS:
        problems.append(f"{len(db_spans)} DB CLIENT spans, expected {EXPECTED_DB_SPANS}")
    for resource, scope, span, attrs, hex_id in db_spans:
        if resource.get("service.name") != "checkout":
            problems.append(f"span {hex_id}: service.name is {resource.get('service.name')!r}")
        if attrs.get("db.system.name") != "postgresql":
            problems.append(f"span {hex_id}: db.system.name is {attrs.get('db.system.name')!r}")
        if attrs.get("server.address") != SERVER_ADDRESS:
            problems.append(f"span {hex_id}: server.address is {attrs.get('server.address')!r}")
        if not span.get("parentSpanId"):
            problems.append(f"span {hex_id}: no parent span")
        if int(span["endTimeUnixNano"]) <= int(span["startTimeUnixNano"]):
            problems.append(f"span {hex_id}: end is not after start")
    for p in problems:
        print(f"::error::{p}")
    if problems:
        sys.exit(1)
    print("Trace flow OK: every request produced the expected DB CLIENT spans in Tempo.")


if __name__ == "__main__":
    main()
