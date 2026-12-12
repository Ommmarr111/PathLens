"""Check the AI contracts (AI-1, AI-3) and score analysis results against the ground truth.

Usage, from the repository root:
    python3 scripts/ai_contracts.py bundle     <evidence-bundle.json>
    python3 scripts/ai_contracts.py result     <analysis-result.json> <evidence-bundle.json>
    python3 scripts/ai_contracts.py catalogue  [<scenario-catalogue.json>]
    python3 scripts/ai_contracts.py fault-log  <fault_log.json> [<scenario-catalogue.json>]
    python3 scripts/ai_contracts.py commands   <scenario_id> [<scenario-catalogue.json>]
    python3 scripts/ai_contracts.py score      <fault_log.json> <run_id> <evidence-bundle.json> <analysis-result.json>

Exit code 0 and "OK" when valid, 1 and one line per problem otherwise. "commands" prints the
inject and undo commands of a scenario with every placeholder filled; "score" prints one JSON
line. The catalogue defaults to contracts/ai/scenario-catalogue.json; topology.yaml is
lab/topology.yaml.

The JSON schemas in /contracts/ai check the shape. This script adds the rules a schema cannot
express: references between fields, between a result and its bundle, and between the catalogue,
the fault log and topology.yaml. The evaluation uses it to count invalid AI answers and to score
every analyzer the same way.
"""
import json
import pathlib
import string
import sys
from datetime import datetime

import yaml
from jsonschema import Draft202012Validator, FormatChecker

ROOT = pathlib.Path(__file__).resolve().parents[1]
CONTRACTS = ROOT / "contracts" / "ai"
TOPOLOGY_FILE = ROOT / "lab" / "topology.yaml"
CATALOGUE_FILE = CONTRACTS / "scenario-catalogue.json"
BUNDLE_SCHEMA = json.loads((CONTRACTS / "evidence-bundle.schema.json").read_text())
RESULT_SCHEMA = json.loads((CONTRACTS / "analysis-result.schema.json").read_text())
CATALOGUE_SCHEMA = json.loads((CONTRACTS / "scenario-catalogue.schema.json").read_text())
FAULT_LOG_SCHEMA = json.loads((CONTRACTS / "fault-log.schema.json").read_text())

# Placeholders every command may use; the rest are the variant's parameters.
INTERFACE_PLACEHOLDERS = {"container", "ifname", "peer_container", "peer_ip", "duration_s"}
NODE_PLACEHOLDERS = {"container", "duration_s"}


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


# ---------------------------------------------------------------- AI-3: catalogue and ground truth


class Topology:
    """The parts of topology.yaml the catalogue and the fault log refer to."""

    def __init__(self, document):
        self.nodes = {n["id"] for n in document["nodes"]}
        self.interfaces = {}
        for node in document["nodes"]:
            for itf in node["interfaces"]:
                self.interfaces[itf["id"]] = {"node": node["id"], "ip": str(itf["ip"]), "link": itf["link"]}
        self.links = {l["id"]: l for l in document["links"]}

    def link_of(self, interface_id):
        return self.interfaces[interface_id]["link"]

    def peer_of(self, interface_id):
        link = self.links[self.link_of(interface_id)]
        return link["b"] if link["a"] == interface_id else link["a"]


def load_topology(path=TOPOLOGY_FILE):
    return Topology(yaml.safe_load(pathlib.Path(path).read_text()))


def placeholders(command):
    return {name for _, name, _, _ in string.Formatter().parse(command) if name}


def parse_time(value):
    return datetime.fromisoformat(value.replace("Z", "+00:00"))


def find(items, key, value):
    return next((item for item in items if item[key] == value), None)


def catalogue_errors(catalogue, topology):
    errors = schema_errors(CATALOGUE_SCHEMA, catalogue)
    if errors:
        return errors

    for node in catalogue["containers"]:
        if node not in topology.nodes:
            errors.append(f"containers: {node} is not a node of topology.yaml")

    faults = catalogue["fault_types"]
    for key in ("fault_no", "fault_type"):
        values = [f[key] for f in faults]
        duplicates = sorted({v for v in values if values.count(v) > 1}, key=str)
        if duplicates:
            errors.append(f"fault_types: duplicate {key} {duplicates}")

    for fault in faults:
        name = fault["fault_type"]
        for target in fault["allowed_targets"]:
            if fault["target_kind"] == "interface":
                if target not in topology.interfaces:
                    errors.append(f"{name}: target {target} is not an interface of topology.yaml")
                    continue
                nodes = [topology.interfaces[target]["node"], topology.interfaces[topology.peer_of(target)]["node"]]
                limit = fault["max_link_capacity_mbps"]
                capacity = topology.links[topology.link_of(target)]["capacity_mbps"]
                if limit is not None and capacity > limit:
                    errors.append(f"{name}: target {target} is on a {capacity} Mbit link, the limit is {limit}")
            else:
                if target not in topology.nodes:
                    errors.append(f"{name}: target {target} is not a node of topology.yaml")
                    continue
                nodes = [target]
            for node in nodes:
                if node not in catalogue["containers"]:
                    errors.append(f"{name}: target {target} needs a container for node {node}")

        allowed = INTERFACE_PLACEHOLDERS if fault["target_kind"] == "interface" else NODE_PLACEHOLDERS
        for vname, variant in fault["variants"].items():
            for pname, p in variant["parameters"].items():
                if not p["min"] <= p["default"] <= p["max"]:
                    errors.append(f"{name}/{vname}: parameter {pname} default is outside min and max")
            known = allowed | set(variant["parameters"])
            for command in variant["inject"] + variant["undo"]:
                for unknown in sorted(placeholders(command) - known):
                    errors.append(f"{name}/{vname}: placeholder {{{unknown}}} cannot be filled: {command}")

    ids = [s["scenario_id"] for s in catalogue["scenarios"]]
    duplicates = sorted({i for i in ids if ids.count(i) > 1})
    if duplicates:
        errors.append(f"scenarios: duplicate scenario_id {duplicates}")
    for s in catalogue["scenarios"]:
        sid = s["scenario_id"]
        fault = find(faults, "fault_type", s["fault_type"])
        if fault is None:
            errors.append(f"{sid}: fault_type {s['fault_type']} is not in the catalogue")
            continue
        if s["target"] not in fault["allowed_targets"]:
            errors.append(f"{sid}: target {s['target']} is not allowed for {fault['fault_type']}")
        variant = fault["variants"].get(s["variant"])
        if variant is None:
            errors.append(f"{sid}: variant {s['variant']} is not a variant of {fault['fault_type']}")
            continue
        if set(s["parameters"]) != set(variant["parameters"]):
            errors.append(f"{sid}: parameters {sorted(s['parameters'])} differ from the variant's "
                          f"{sorted(variant['parameters'])}")
        for pname, value in s["parameters"].items():
            p = variant["parameters"].get(pname)
            if p and not p["min"] <= value <= p["max"]:
                errors.append(f"{sid}: parameter {pname} = {value} is outside {p['min']} to {p['max']}")

    covered = {s["fault_type"] for s in catalogue["scenarios"]}
    for fault in faults:
        if fault["fault_type"] not in covered:
            errors.append(f"{fault['fault_type']}: no scenario uses this fault type")
    evaluation = catalogue["evaluation"]
    planned = len(catalogue["scenarios"]) * evaluation["repeats_per_scenario"]
    if planned < evaluation["min_runs"]:
        errors.append(f"evaluation: {planned} planned runs, fewer than min_runs {evaluation['min_runs']}")
    return errors


def scenario_context(catalogue, topology, scenario):
    """The fault type, the variant and the placeholder values of a scenario."""
    fault = find(catalogue["fault_types"], "fault_type", scenario["fault_type"])
    variant = fault["variants"][scenario["variant"]]
    values = {"duration_s": scenario["duration_s"], **scenario["parameters"]}
    target = scenario["target"]
    if fault["target_kind"] == "interface":
        itf = topology.interfaces[target]
        peer = topology.interfaces[topology.peer_of(target)]
        values.update(container=catalogue["containers"][itf["node"]], ifname=target.split(":", 1)[1],
                      peer_container=catalogue["containers"][peer["node"]], peer_ip=peer["ip"])
    else:
        values["container"] = catalogue["containers"][target]
    return fault, variant, values


def render_commands(catalogue, topology, scenario):
    """The inject and undo commands of a scenario, every placeholder filled."""
    _, variant, values = scenario_context(catalogue, topology, scenario)
    as_text = {k: (int(v) if isinstance(v, float) and v.is_integer() else v) for k, v in values.items()}
    return {phase: [command.format(**as_text) for command in variant[phase]] for phase in ("inject", "undo")}


def expected_suspect(run):
    """What a correct analyzer names first: the link for network faults (Proposal §8.4), else the node."""
    if run["layer"] == "network":
        return {"kind": "link", "id": run["target_link"], "layer": "network"}
    return {"kind": "node", "id": run["target"], "layer": run["layer"]}


def fault_log_errors(log, catalogue, topology):
    errors = schema_errors(FAULT_LOG_SCHEMA, log)
    if errors:
        return errors
    if log["catalogue_version"] != catalogue["catalogue_version"]:
        errors.append(f"catalogue_version {log['catalogue_version']} differs from the catalogue "
                      f"({catalogue['catalogue_version']})")

    run_ids = [r["run_id"] for r in log["runs"]]
    duplicates = sorted({i for i in run_ids if run_ids.count(i) > 1})
    if duplicates:
        errors.append(f"runs: duplicate run_id {duplicates}")
    repeats = [(r["scenario_id"], r["repeat"]) for r in log["runs"]]
    for sid, repeat in sorted({k for k in repeats if repeats.count(k) > 1}):
        errors.append(f"runs: {sid} repeat {repeat} appears twice")

    quiet = catalogue["evaluation"]["quiet_before_s"]
    previous = None
    for run in log["runs"]:
        rid = run["run_id"]
        scenario = find(catalogue["scenarios"], "scenario_id", run["scenario_id"])
        if scenario is None:
            errors.append(f"{rid}: scenario {run['scenario_id']} is not in the catalogue")
            continue
        fault, _, _ = scenario_context(catalogue, topology, scenario)
        expected = {
            "fault_no": fault["fault_no"], "fault_type": fault["fault_type"], "variant": scenario["variant"],
            "layer": fault["layer"], "target": scenario["target"], "parameters": scenario["parameters"],
            "target_link": topology.link_of(scenario["target"]) if fault["layer"] == "network" else None,
        }
        for field, value in expected.items():
            if run[field] != value:
                errors.append(f"{rid}: {field} is {run[field]!r}, scenario {scenario['scenario_id']} says {value!r}")
        if run["commands"] != render_commands(catalogue, topology, scenario):
            errors.append(f"{rid}: commands differ from the catalogue's for {scenario['scenario_id']}")

        start, end = parse_time(run["start"]), parse_time(run["end"])
        if start >= end:
            errors.append(f"{rid}: start must be before end")
        if previous is not None:
            gap = (start - parse_time(previous["end"])).total_seconds()
            if gap < 0:
                errors.append(f"{rid}: starts before {previous['run_id']} ended (runs must not overlap)")
            elif gap < quiet:
                errors.append(f"{rid}: starts {gap:.0f} s after {previous['run_id']} ended; "
                              f"quiet_before_s is {quiet}")
        previous = run
    return errors


def score(run, bundle, result, grace_s):
    """Score one analysis result against the run it answers. Aborted runs are not scored."""
    opened = parse_time(bundle["incident"]["opened_at"])
    start, end = parse_time(run["start"]), parse_time(run["end"])
    # The incident belongs to the run if it opened after the fault started and at most grace_s after it ended.
    matched = start <= opened and (opened - end).total_seconds() <= grace_s
    expected = expected_suspect(run)
    named = [(s["kind"], s["id"]) for s in result["suspects"]]
    key = (expected["kind"], expected["id"])
    return {
        "run_id": run["run_id"],
        "bundle_id": bundle["bundle_id"],
        "analyzer": result["analyzer"]["kind"],
        "scored": run["status"] == "completed" and matched,
        "detection_s": round((opened - start).total_seconds(), 3) if matched else None,
        "layer_correct": result["layer"]["value"] == run["layer"],
        "top1": named[:1] == [key],
        "top3": key in named[:3],
        "valid": not result_errors(result, bundle),
    }


def main(argv):
    command, args = (argv[1], argv[2:]) if len(argv) > 1 else (None, [])
    read = lambda path: json.loads(pathlib.Path(path).read_text())  # noqa: E731
    if command == "bundle" and len(args) == 1:
        errors = bundle_errors(read(args[0]))
    elif command == "result" and len(args) == 2:
        errors = result_errors(read(args[0]), read(args[1]))
    elif command == "catalogue" and len(args) <= 1:
        errors = catalogue_errors(read(args[0] if args else CATALOGUE_FILE), load_topology())
    elif command == "fault-log" and 1 <= len(args) <= 2:
        catalogue = read(args[1] if len(args) == 2 else CATALOGUE_FILE)
        topology = load_topology()
        errors = catalogue_errors(catalogue, topology) or fault_log_errors(read(args[0]), catalogue, topology)
    elif command == "commands" and 1 <= len(args) <= 2:
        catalogue = read(args[1] if len(args) == 2 else CATALOGUE_FILE)
        topology = load_topology()
        errors = catalogue_errors(catalogue, topology)
        scenario = find(catalogue["scenarios"], "scenario_id", args[0]) if not errors else None
        if not errors and scenario is None:
            errors = [f"scenario {args[0]} is not in the catalogue"]
        if not errors:
            print(json.dumps(render_commands(catalogue, topology, scenario), indent=2))
            return 0
    elif command == "score" and len(args) == 4:
        log, bundle, result = read(args[0]), read(args[2]), read(args[3])
        run = find(log["runs"], "run_id", args[1])
        if run is None:
            errors = [f"run {args[1]} is not in the fault log"]
        else:
            grace = read(CATALOGUE_FILE)["evaluation"]["match_grace_s"]
            print(json.dumps(score(run, bundle, result, grace)))
            return 0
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
