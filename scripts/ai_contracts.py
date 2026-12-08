"""Check evidence bundles and analysis results against the AI contracts (AI-1).

Usage, from the repository root:
    python3 scripts/ai_contracts.py bundle  <evidence-bundle.json>
    python3 scripts/ai_contracts.py result  <analysis-result.json> <evidence-bundle.json>

Exit code 0 and "OK" when valid, 1 and one line per problem otherwise.

The JSON schemas in /contracts/ai check the shape. This script adds the rules a schema cannot
express: references between fields and between the result and its bundle. The evaluation uses
it to count invalid AI answers.
"""
import json
import pathlib
import sys

from jsonschema import Draft202012Validator, FormatChecker

ROOT = pathlib.Path(__file__).resolve().parents[1]
CONTRACTS = ROOT / "contracts" / "ai"
BUNDLE_SCHEMA = json.loads((CONTRACTS / "evidence-bundle.schema.json").read_text())
RESULT_SCHEMA = json.loads((CONTRACTS / "analysis-result.schema.json").read_text())


def schema_errors(schema, document):
    validator = Draft202012Validator(schema, format_checker=FormatChecker())
    return [
        f"schema: {'/' + '/'.join(str(p) for p in e.absolute_path)}: {e.message}"
        for e in sorted(validator.iter_errors(document), key=lambda e: list(e.absolute_path))
    ]


def resolve(document, pointer):
    """Return (True, value) if the JSON Pointer resolves in document, else (False, None)."""
    current = document
    for raw in pointer.split("/")[1:]:
        token = raw.replace("~1", "/").replace("~0", "~")
        if isinstance(current, list):
            if not token.isdigit() or int(token) >= len(current):
                return False, None
            current = current[int(token)]
        elif isinstance(current, dict):
            if token not in current:
                return False, None
            current = current[token]
        else:
            return False, None
    return True, current


def bundle_errors(bundle):
    errors = schema_errors(BUNDLE_SCHEMA, bundle)
    if errors:
        return errors

    link_ids = [l["link_id"] for l in bundle["links"]]
    node_ids = [n["node_id"] for n in bundle["nodes"]]
    for name, ids in (("links", link_ids), ("nodes", node_ids)):
        duplicates = sorted({i for i in ids if ids.count(i) > 1})
        if duplicates:
            errors.append(f"{name}: duplicate ids {duplicates}")

    keys = [(c["kind"], c["id"]) for c in bundle["candidates"]]
    if len(keys) != len(set(keys)):
        errors.append("candidates: duplicate kind and id")
    for kind, cid in keys:
        if kind == "link" and cid not in link_ids:
            errors.append(f"candidates: link {cid} has no entry in links")
        if kind == "node" and cid not in node_ids:
            errors.append(f"candidates: node {cid} has no entry in nodes")

    for i, path in enumerate(bundle["paths"]):
        hop_links = [h["link_id"] for h in path["hops"]]
        if hop_links != path["links"]:
            errors.append(f"paths/{i}: links {path['links']} differ from the hops {hop_links}")
        if [h["hop_no"] for h in path["hops"]] != list(range(1, len(path["hops"]) + 1)):
            errors.append(f"paths/{i}: hop_no must be 1, 2, 3 ...")
        if path["hops"][0]["from_node"] != path["from"] or path["hops"][-1]["to_node"] != path["to"]:
            errors.append(f"paths/{i}: hops do not run from {path['from']} to {path['to']}")
        for lid in path["links"]:
            if lid not in link_ids:
                errors.append(f"paths/{i}: link {lid} has no entry in links")
            if ("link", lid) not in keys:
                errors.append(f"paths/{i}: link {lid} is not a candidate")

    windows = bundle["windows"]
    for name in ("baseline", "incident"):
        if windows[name]["start"] >= windows[name]["end"]:
            errors.append(f"windows/{name}: start must be before end")

    for pointer in bundle["data_quality"]["missing"]:
        found, value = resolve(bundle, pointer)
        if not found:
            errors.append(f"data_quality/missing: {pointer} does not exist in the bundle")
        elif isinstance(value, dict) and value.get("status") == "ok":
            errors.append(f"data_quality/missing: {pointer} has status ok")

    if bundle["db_calls"]["server_ms_source"] == "estimated":
        counts = bundle["db_calls"]["status_counts"]
        if counts["measured"] != 0:
            errors.append("db_calls: source estimated cannot have measured records")
        outside = bundle["db_calls"]["outside_db_ms"]
        if outside["baseline"]["count"] or outside["current"]["count"]:
            errors.append("db_calls/outside_db_ms: must be empty when the source is estimated")
    return errors


def result_errors(result, bundle):
    errors = schema_errors(RESULT_SCHEMA, result)
    if errors:
        return errors

    if result["bundle_id"] != bundle["bundle_id"]:
        errors.append(f"bundle_id {result['bundle_id']} does not match the bundle ({bundle['bundle_id']})")

    candidates = {(c["kind"], c["id"]): c["layer"] for c in bundle["candidates"]}
    suspects = result["suspects"]
    if [s["rank"] for s in suspects] != list(range(1, len(suspects) + 1)):
        errors.append("suspects: ranks must be 1, 2, 3 in order")
    confidences = [s["confidence"] for s in suspects]
    if confidences != sorted(confidences, reverse=True):
        errors.append("suspects: confidence must not increase with rank")
    seen = set()
    for s in suspects:
        key = (s["kind"], s["id"])
        if key in seen:
            errors.append(f"suspects: {s['kind']} {s['id']} appears twice")
        seen.add(key)
        if key not in candidates:
            errors.append(f"suspects: {s['kind']} {s['id']} is not a candidate of the bundle")
        elif candidates[key] != s["layer"]:
            errors.append(f"suspects: {s['id']} has layer {s['layer']}, the bundle says {candidates[key]}")
        for e in s["evidence"]:
            if not resolve(bundle, e["pointer"])[0]:
                errors.append(f"suspects: rank {s['rank']} evidence {e['pointer']} does not exist in the bundle")

    if suspects and result["layer"]["value"] != suspects[0]["layer"]:
        errors.append("layer: value must equal the layer of suspect rank 1")
    return errors


def main(argv):
    if len(argv) == 3 and argv[1] == "bundle":
        errors = bundle_errors(json.loads(pathlib.Path(argv[2]).read_text()))
    elif len(argv) == 4 and argv[1] == "result":
        errors = result_errors(
            json.loads(pathlib.Path(argv[2]).read_text()),
            json.loads(pathlib.Path(argv[3]).read_text()),
        )
    else:
        print(__doc__.strip(), file=sys.stderr)
        return 2
    for line in errors:
        print(line)
    if not errors:
        print("OK")
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
