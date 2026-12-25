"""The exact versions behind a run: every image by its digest, because a tag such as postgres:17-alpine can move.

    python3 study/versions.py show              prints the digests that the tags point to today, as JSON
    python3 study/versions.py check             compares them with study/versions.json: a run with other images does not count

Covers the images that the lab and the platform run, and the images that our own Dockerfiles build on. Needs docker with buildx.
"""
import json
import pathlib
import re
import subprocess
import sys
import time
from concurrent.futures import ThreadPoolExecutor

import yaml

ROOT = pathlib.Path(__file__).resolve().parents[1]
FROZEN = ROOT / "study/versions.json"
COMPOSE = ("compose.yaml", "ops/tracing/compose.yaml", "lab/compose.yaml")
DOCKERFILES = ("backend/Dockerfile", "ai-service/Dockerfile", "frontend/Dockerfile", "demo/checkout/Dockerfile")


def images():
    names = set()
    for path in COMPOSE:
        services = yaml.safe_load((ROOT / path).read_text(encoding="utf-8"))["services"].values()
        names |= {s["image"] for s in services if "image" in s}
    for path in DOCKERFILES:
        names |= {n for n in re.findall(r"^FROM (\S+)", (ROOT / path).read_text(encoding="utf-8"), re.M) if ":" in n}
    return sorted(names)


def digest(image):
    """What the registry gives for the tag now. The images of all processor types hang on this one digest."""
    for pause in (5, 20, 0):
        reply = subprocess.run(["docker", "buildx", "imagetools", "inspect", image], capture_output=True, text=True)
        if reply.returncode == 0:
            return re.search(r"^Digest:\s+(sha256:\w+)", reply.stdout, re.M)[1]
        time.sleep(pause)
    raise SystemExit(f"{image}: {reply.stderr.strip()}")


def digests():
    names = images()
    with ThreadPoolExecutor(8) as pool:
        return dict(zip(names, pool.map(digest, names)))


def main(argv):
    if argv[1:] == ["show"]:
        print(json.dumps(digests(), indent=1))
        return 0
    if argv[1:] != ["check"]:
        sys.exit(__doc__)
    frozen = json.loads(FROZEN.read_text(encoding="utf-8"))
    today = digests()
    other = sorted(image for image in {*frozen, *today} if frozen.get(image) != today.get(image))
    print(f"FAIL  not the frozen images: {other}" if other else f"PASS  all {len(frozen)} images are the frozen ones")
    return 1 if other else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
