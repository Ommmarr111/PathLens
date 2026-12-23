"""Fault runner (NW-13): injects scenarios of the catalogue on the running lab, one at a time, and
appends each run to fault_log.json, the ground truth of the evaluation.

Usage, from the repository root, on the machine that runs the lab:
    python3 scripts/faults/fault_runner.py --log <fault_log.json> <scenario_id> [<scenario_id> ...]
    python3 scripts/faults/fault_runner.py --log <fault_log.json> --all
    python3 scripts/faults/fault_runner.py --log <fault_log.json> --all --dry-run

For each run: waits until the lab has been quiet for the catalogue's quiet_before_s, checks in
Prometheus that every probe is healthy, runs the inject commands, waits duration_s, runs the undo
commands and writes the run. --all does what is still missing until every scenario has
repeats_per_scenario completed runs, in shuffled order, so an interrupted batch continues with the
same command.

Ctrl+C removes the fault, logs the run as aborted and stops. If the runner is killed, the run it was
in stays in <log>.running, and the next start removes that fault first. The commands come only from
the catalogue (scripts/ai_contracts.py); the runner has none of its own.

Exit code 0 when every run completed, 1 when a run was aborted or the lab was not healthy, 2 for wrong
arguments. Needs docker and the packages of scripts/README.md.
"""
import argparse
import json
import os
import pathlib
import random
import shlex
import signal
import subprocess
import sys
import time
import urllib.parse
import urllib.request
from datetime import datetime, timezone

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[1]))
import ai_contracts  # noqa: E402

PROBE_JOBS = "blackbox-icmp|uptime_checkout|dns_lookup"
PROBE_SERIES = 10           # 8 hop probes, the HTTP uptime probe, the DNS probe
HEALTHY_SHARE = 0.9         # of the last 30 probes of every series
SELF_ENDING_MARGIN_S = 1    # a fault without undo ends by itself; its command starts a moment after us


class Stop(Exception):
    """The batch cannot go on; the message says why."""


def iso(moment):
    return moment.strftime("%Y-%m-%dT%H:%M:%S.") + f"{moment.microsecond // 1000:03d}Z"


class Lab:
    """Everything the runner does to the outside world; the tests replace it."""

    def __init__(self, prometheus):
        self.prometheus = prometheus

    def now(self):
        return datetime.now(timezone.utc)

    def sleep(self, seconds):
        time.sleep(seconds)

    def execute(self, command):
        """Runs one catalogue command without a shell, so it works the same on Windows."""
        # Its own process group: Ctrl+C must reach the runner, not a docker command in progress.
        apart = {"creationflags": subprocess.CREATE_NEW_PROCESS_GROUP} if os.name == "nt" else {"start_new_session": True}
        try:
            done = subprocess.run(shlex.split(command), capture_output=True, text=True, timeout=60, **apart)
        except (OSError, subprocess.TimeoutExpired) as err:
            return str(err)
        return None if done.returncode == 0 else f"exit code {done.returncode}: {(done.stderr or done.stdout).strip()}"

    def unhealthy(self):
        """Why the lab is not ready for a fault, or None."""
        query = f'avg_over_time(probe_success{{job=~"{PROBE_JOBS}"}}[30s])'
        url = f"{self.prometheus}/api/v1/query?" + urllib.parse.urlencode({"query": query})
        try:
            with urllib.request.urlopen(url, timeout=10) as resp:
                series = json.loads(resp.read().decode())["data"]["result"]
        except (OSError, ValueError) as err:
            return f"Prometheus did not answer at {self.prometheus}: {err}"
        if len(series) != PROBE_SERIES:
            return f"{len(series)} probe series in Prometheus, expected {PROBE_SERIES}"
        bad = [f"{s['metric']['src']} -> {s['metric']['dst']} ({s['metric']['job']}) {float(s['value'][1]):.0%}"
               for s in series if float(s["value"][1]) < HEALTHY_SHARE]
        return "probes failing: " + ", ".join(bad) if bad else None


class Runner:
    def __init__(self, log_path, catalogue, topology, lab, say=print):
        self.path = pathlib.Path(log_path)
        self.running = self.path.with_name(self.path.name + ".running")
        self.catalogue, self.topology, self.lab, self.say = catalogue, topology, lab, say
        self.quiet_s = catalogue["evaluation"]["quiet_before_s"]
        self.quiet_since = lab.now()
        if self.path.exists():
            self.log = json.loads(self.path.read_text(encoding="utf-8"))
            errors = ai_contracts.fault_log_errors(self.log, catalogue, topology)
            if errors:
                raise Stop(f"{self.path} is not a valid fault log:\n" + "\n".join(errors))
        else:
            self.log = {"schema_version": "1.0", "catalogue_version": catalogue["catalogue_version"], "runs": []}

    # ---------- the log
    def _write(self, path, document):
        """Whole file or nothing, so a crash never leaves half a log."""
        path.parent.mkdir(parents=True, exist_ok=True)
        temporary = path.with_name(path.name + ".tmp")
        temporary.write_text(json.dumps(document, indent=2) + "\n", encoding="utf-8")
        os.replace(temporary, path)

    def _append(self, run):
        self.log["runs"].append(run)
        self._write(self.path, self.log)
        self.running.unlink(missing_ok=True)
        self.quiet_since = self.lab.now()

    def missing(self, repeats):
        """The scenario IDs still to run, once per missing completed run."""
        done = [r["scenario_id"] for r in self.log["runs"] if r["status"] == "completed"]
        ids = [s["scenario_id"] for s in self.catalogue["scenarios"]]
        return [sid for sid in ids for _ in range(repeats - done.count(sid))]

    # ---------- one run
    def _undo(self, commands):
        """Every undo command, also after one fails. Returns the failures."""
        failures = []
        for command in commands:
            error = self.lab.execute(command)
            if error:
                failures.append(f"undo '{command}' failed: {error}")
        return failures

    def recover(self):
        """Removes the fault of a run that was killed before it was logged."""
        if not self.running.exists():
            return
        run = json.loads(self.running.read_text(encoding="utf-8"))
        self.say(f"{run['run_id']} ({run['scenario_id']}) was cut off; removing its fault first.")
        failures = self._undo(run["commands"]["undo"])
        run.update(end=iso(self.lab.now()), status="aborted",
                   notes="; ".join(["the runner was killed during this run"] + failures))
        self._append(run)
        if failures:
            raise Stop(f"{run['run_id']}: {'; '.join(failures)}. Repair the lab before the next run.")

    def _wait_quiet(self):
        left = self.quiet_s - (self.lab.now() - self.quiet_since).total_seconds()
        if left > 0:
            self.say(f"  quiet for {left:.0f} s")
            self.lab.sleep(left)

    def _inject(self, commands):
        for command in commands:
            words = shlex.split(command)
            if words[0] == "sleep":
                self.lab.sleep(float(words[1]))
                continue
            error = self.lab.execute(command)
            if error:
                return f"inject '{command}' failed: {error}"
        return None

    def run(self, scenario_id):
        """One scenario, from the quiet time to the log. Returns the logged run."""
        scenario = ai_contracts.find(self.catalogue["scenarios"], "scenario_id", scenario_id)
        fault, _, _ = ai_contracts.scenario_context(self.catalogue, self.topology, scenario)
        commands = ai_contracts.render_commands(self.catalogue, self.topology, scenario)
        network = fault["layer"] == "network"
        self.say(f"{scenario_id}")
        self._wait_quiet()
        reason = self.lab.unhealthy()
        if reason:
            raise Stop(f"The lab is not healthy, so {scenario_id} was not started: {reason}")

        begun = self.lab.now()
        run = {
            "run_id": f"run-{len(self.log['runs']) + 1:04d}", "scenario_id": scenario_id,
            "repeat": 1 + sum(r["scenario_id"] == scenario_id for r in self.log["runs"]),
            "fault_no": fault["fault_no"], "fault_type": fault["fault_type"], "variant": scenario["variant"],
            "layer": fault["layer"], "target": scenario["target"],
            "target_link": self.topology.link_of(scenario["target"]) if network else None,
            "parameters": scenario["parameters"], "start": iso(begun), "end": None,
            "status": "completed", "commands": commands,
        }
        self._write(self.running, run)
        problems, interrupted = [], False
        try:
            error = self._inject(commands["inject"])
            if error:
                problems.append(error)
            else:
                self.say(f"  {run['run_id']}: fault on at {run['start']}, for {scenario['duration_s']} s")
                self.lab.sleep(scenario["duration_s"] + (0 if commands["undo"] else SELF_ENDING_MARGIN_S))
        except KeyboardInterrupt:
            interrupted = True
            problems.append("stopped by the user")
        # From here a second Ctrl+C is ignored: the fault must be gone before the runner is.
        previous = {s: signal.signal(s, signal.SIG_IGN) for s in (signal.SIGINT, signal.SIGTERM)}
        try:
            if problems and not commands["undo"]:
                left = scenario["duration_s"] + SELF_ENDING_MARGIN_S - (self.lab.now() - begun).total_seconds()
                if left > 0:
                    self.say(f"  this fault has no undo command; it ends by itself in {left:.0f} s")
                    self.lab.sleep(left)
            problems += self._undo(commands["undo"])
            run["end"] = iso(self.lab.now())
            if problems:
                run.update(status="aborted", notes="; ".join(problems))
            self._append(run)
        finally:
            for s, handler in previous.items():
                signal.signal(s, handler)
        self.say(f"  {run['run_id']}: {run['status']}, fault off at {run['end']}")
        if problems:
            raise KeyboardInterrupt if interrupted and len(problems) == 1 else Stop(f"{run['run_id']} aborted: {run['notes']}")
        return run


def main(argv=None, lab=None):
    parser = argparse.ArgumentParser(description="Injects catalogue scenarios on the lab and logs them (NW-13).")
    parser.add_argument("scenarios", nargs="*", metavar="scenario_id")
    parser.add_argument("--all", action="store_true", help="every scenario, until each has repeats_per_scenario completed runs")
    parser.add_argument("--log", required=True, help="the fault log to append to; created if missing")
    parser.add_argument("--catalogue", default=str(ai_contracts.CATALOGUE_FILE))
    parser.add_argument("--prometheus", default="http://localhost:9090")
    parser.add_argument("--dry-run", action="store_true", help="print the runs and the time they take, change nothing")
    args = parser.parse_args(argv)
    if args.all == bool(args.scenarios):
        parser.error("give scenario IDs or --all")

    catalogue = json.loads(pathlib.Path(args.catalogue).read_text(encoding="utf-8"))
    topology = ai_contracts.load_topology()
    errors = ai_contracts.catalogue_errors(catalogue, topology)
    known = {s["scenario_id"]: s for s in catalogue["scenarios"]} if not errors else {}
    errors += [f"scenario {sid} is not in the catalogue" for sid in args.scenarios if not errors and sid not in known]
    if errors:
        print("\n".join(errors), file=sys.stderr)
        return 2

    def interrupt(*_):
        raise KeyboardInterrupt

    try:
        runner = Runner(args.log, catalogue, topology, lab or Lab(args.prometheus))
        plan = args.scenarios
        if args.all:
            plan = runner.missing(catalogue["evaluation"]["repeats_per_scenario"])
            random.shuffle(plan)
        minutes = sum(runner.quiet_s + known[sid]["duration_s"] for sid in plan) / 60
        print(f"{len(plan)} runs, about {minutes:.0f} minutes")
        if args.dry_run:
            for sid in plan:
                print(f"{sid}: {json.dumps(ai_contracts.render_commands(catalogue, topology, known[sid]))}")
            return 0
        signal.signal(signal.SIGTERM, interrupt)
        runner.recover()
        for number, sid in enumerate(plan, 1):
            print(f"[{number}/{len(plan)}]", end=" ")
            runner.run(sid)
    except Stop as stop:
        print(stop, file=sys.stderr)
        return 1
    except KeyboardInterrupt:
        print("Stopped. No fault is left on the lab.", file=sys.stderr)
        return 1
    errors = ai_contracts.fault_log_errors(runner.log, catalogue, topology)
    print("\n".join(errors) if errors else f"Done: {args.log} has {len(runner.log['runs'])} runs and is valid.")
    return 1 if errors else 0


if __name__ == "__main__":
    # Progress lines appear at once, also when the output goes to a file.
    sys.stdout.reconfigure(line_buffering=True)
    sys.exit(main())
