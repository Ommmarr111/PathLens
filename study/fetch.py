"""Takes the results of a GitHub run out of its job logs:  python3 study/fetch.py <run id> <folder>

Writes <folder>/<network>-round-<number>.tar.xz for every job that printed its results. The artifacts of the run hold the same
files plus raw.json.gz, the one-second values of the whole batch, for 90 days. Needs `gh`, signed in.
"""
import base64
import json
import pathlib
import re
import subprocess
import sys

REPOSITORY = "Ommmarr111/PathLens"


def api(path):
    return subprocess.run(["gh", "api", f"repos/{REPOSITORY}/actions/{path}"], capture_output=True, text=True, check=True).stdout


def main(run, folder):
    folder.mkdir(parents=True, exist_ok=True)
    for job in json.loads(api(f"runs/{run}/jobs?per_page=100"))["jobs"]:
        if ", round " not in job["name"]:
            continue
        # Every line of a log starts with the time.
        lines = [re.sub(r"^\S+Z ", "", line) for line in api(f"jobs/{job['id']}/logs").splitlines()]
        begin = next((i for i, line in enumerate(lines) if line.startswith("BEGIN-RESULTS-")), None)
        if begin is None:
            print(f"{job['name']}: no results in the log ({job['conclusion']})")
            continue
        end = next(i for i, line in enumerate(lines) if i > begin and line.startswith("END-RESULTS-"))
        name = "{}-round-{}.tar.xz".format(*job["name"].split(", round "))
        (folder / name).write_bytes(base64.b64decode("".join(lines[begin + 1:end])))
        print(f"{job['name']}: {name}, job {job['conclusion']}")


if __name__ == "__main__":
    if len(sys.argv) != 3:
        sys.exit(__doc__)
    main(sys.argv[1], pathlib.Path(sys.argv[2]))
