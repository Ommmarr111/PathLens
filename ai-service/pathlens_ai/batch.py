"""Run the AI on stored bundles, without Docker or the lab (Phase 2 Baseline §4.6, V28).

Usage, from the folder ai-service:
    python -m pathlens_ai.batch <folder>

For every <name>.bundle.json in the folder it writes <name>.ai.json: valid, errors, result and raw_output, as
POST /v1/analyze returns them. A bundle that has its answer is skipped, so an interrupted batch continues with the same
command and no answer is ever asked for twice. After a rate limit or an outage it waits and tries again: those are not
answers. The settings (AI_MODEL_API_KEY ...) come from the environment, else from .env in the repository root.
Exit code 0 when every bundle has an answer, 1 when some are missing, 2 for wrong arguments or no key.
"""
import json
import os
import pathlib
import sys
import time

from .analyzer import PROMPT_VERSION, analyze
from .config import configured_model
from .contracts import bundle_errors
from .model import ModelError, ModelRateLimited, ModelTimeout, ModelUnavailable

ENV_FILE = pathlib.Path(__file__).resolve().parents[2] / ".env"
WAITS_S = (15, 30, 60)


def env_file_settings(path):
    """The AI_* lines of an .env file."""
    if not path.is_file():
        return {}
    pairs = (line.split("=", 1) for line in path.read_text(encoding="utf-8-sig").splitlines()
             if line.startswith("AI_") and "=" in line)
    return {key.strip(): value.strip().strip("\"'") for key, value in pairs}


def ask(bundle, model, sleep):
    for wait_s in (*WAITS_S, None):
        try:
            return analyze(bundle, model)
        except (ModelRateLimited, ModelUnavailable, ModelTimeout) as e:
            if wait_s is None:
                raise
            print(f"    {type(e).__name__}, trying again in {wait_s} s", flush=True)
            sleep(wait_s)


def other_analyzer(folder, model):
    """An answer in the folder by another model or prompt, if any: one batch is one model and one prompt."""
    for path in sorted(folder.glob("*.ai.json")):
        result = json.loads(path.read_text(encoding="utf-8"))["result"]
        if result and (result["analyzer"]["model"], result["analyzer"]["version"]) != (model.name, PROMPT_VERSION):
            return f"{path.name} is by {result['analyzer']['model']}, {result['analyzer']['version']}"
    return None


def run(folder, model, sleep=time.sleep):
    """Returns the number of bundles without an answer."""
    missing = 0
    for path in sorted(folder.glob("*.bundle.json")):
        name = path.name.removesuffix(".bundle.json")
        target = folder / f"{name}.ai.json"
        if target.exists():
            print(f"SKIP  {name}: has an answer")
            continue
        bundle = json.loads(path.read_text(encoding="utf-8"))
        errors = bundle_errors(bundle)
        if errors:
            print(f"FAIL  {name}: the bundle is not valid: {errors[0]}")
            missing += 1
            continue
        try:
            answer = ask(bundle, model, sleep)
        except ModelError as e:
            print(f"FAIL  {name}: {type(e).__name__}" + (f" (HTTP {e.status})" if e.status else ""), flush=True)
            missing += 1
            if e.status in (400, 401, 402, 403, 404):
                print("The provider refuses the request: check the key and the model name. Stopped.")
                return missing
            continue
        # Written in one step, so a stopped batch never leaves half an answer.
        part = target.with_suffix(".part")
        part.write_text(json.dumps(answer, indent=1, ensure_ascii=False), encoding="utf-8")
        part.replace(target)
        if answer["valid"]:
            first = next(iter(answer["result"]["suspects"]), None)
            said = f"{first['kind']} {first['id']}" if first else "insufficient evidence"
            print(f"OK    {name}: {said}, {answer['result']['duration_ms'] / 1000:.1f} s", flush=True)
        else:
            print(f"BAD   {name}: invalid answer: {answer['errors'][0]}", flush=True)
    return missing


def main(argv):
    if len(argv) != 2 or not pathlib.Path(argv[1]).is_dir():
        print(__doc__.strip(), file=sys.stderr)
        return 2
    folder = pathlib.Path(argv[1])
    if not any(folder.glob("*.bundle.json")):
        print(f"No *.bundle.json in {folder}", file=sys.stderr)
        return 2
    model = configured_model({**env_file_settings(ENV_FILE), **os.environ})
    if model is None:
        print(f"AI_MODEL_API_KEY is not set: put it in {ENV_FILE}", file=sys.stderr)
        return 2
    other = other_analyzer(folder, model)
    if other:
        print(f"{other}. Copy the bundles to a new folder for {model.name}, {PROMPT_VERSION}: both results are kept.", file=sys.stderr)
        return 2
    print(f"Model {model.name}, {PROMPT_VERSION}")
    missing = run(folder, model)
    print(f"{missing} bundles without an answer" if missing else "Every bundle has an answer")
    return 1 if missing else 0


if __name__ == "__main__":
    # A Windows console may not know every character a model writes.
    sys.stdout.reconfigure(errors="replace")
    sys.exit(main(sys.argv))
