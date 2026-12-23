"""Tests for scripts/faults/fault_runner.py with a fake lab (no docker, no waiting). Run from the
repository root: python3 -m unittest discover -s scripts/tests
"""
import contextlib
import io
import json
import pathlib
import sys
import tempfile
import unittest
from datetime import datetime, timedelta, timezone

ROOT = pathlib.Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
sys.path.insert(0, str(ROOT / "scripts" / "faults"))
import ai_contracts  # noqa: E402
import fault_runner  # noqa: E402

CATALOGUE = json.loads(ai_contracts.CATALOGUE_FILE.read_text())
TOPOLOGY = ai_contracts.load_topology()


class FakeLab:
    """A clock that only moves when the runner sleeps or runs a command."""

    def __init__(self, fail=None, interrupt_after_s=None, unhealthy=None):
        self.clock = datetime(2027, 1, 10, 12, 0, tzinfo=timezone.utc)
        self.commands, self.sleeps = [], []
        self.fail, self.interrupt_after_s, self.reason = fail, interrupt_after_s, unhealthy

    def now(self):
        return self.clock

    def sleep(self, seconds):
        self.sleeps.append(seconds)
        if self.interrupt_after_s is not None and self.commands:
            self.clock += timedelta(seconds=self.interrupt_after_s)
            self.interrupt_after_s = None
            raise KeyboardInterrupt
        self.clock += timedelta(seconds=seconds)

    def execute(self, command):
        self.commands.append(command)
        self.clock += timedelta(milliseconds=200)
        return "exit code 1: no" if self.fail and self.fail in command else None

    def unhealthy(self):
        return self.reason


class FaultRunner(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.path = pathlib.Path(folder.name) / "batch" / "fault_log.json"

    def start(self, lab, *args):
        with contextlib.redirect_stdout(io.StringIO()), contextlib.redirect_stderr(io.StringIO()) as err:
            code = fault_runner.main(["--log", str(self.path), *args], lab)
        self.err = err.getvalue()
        return code

    def log(self):
        log = json.loads(self.path.read_text())
        self.assertEqual(ai_contracts.fault_log_errors(log, CATALOGUE, TOPOLOGY), [])
        return log["runs"]

    def running(self):
        return self.path.with_name("fault_log.json.running")

    def test_loss_and_delay_are_injected_undone_and_logged(self):
        lab = FakeLab()
        self.assertEqual(self.start(lab, "f1-loss-l3", "f2-delay-l2"), 0)
        self.assertEqual(lab.commands, [
            "docker exec pathlens-r1 tc qdisc replace dev eth1 root netem loss 5%",
            "docker exec pathlens-r1 sh /lab/apply-tbf.sh",
            "docker exec pathlens-r1 tc qdisc replace dev eth0 root netem delay 200ms",
            "docker exec pathlens-r1 sh /lab/apply-tbf.sh"])
        loss, delay = self.log()
        self.assertEqual((loss["run_id"], loss["target_link"], loss["repeat"], loss["status"]), ("run-0001", "L3", 1, "completed"))
        self.assertEqual((delay["run_id"], delay["target_link"]), ("run-0002", "L2"))
        self.assertFalse(self.running().exists())

    def test_every_scenario_gives_a_valid_log(self):
        self.assertEqual(self.start(FakeLab(), "--all"), 0)
        runs = self.log()
        self.assertEqual(len(runs), 28)
        self.assertEqual({r["scenario_id"] for r in runs}, {s["scenario_id"] for s in CATALOGUE["scenarios"]})

    def test_all_only_does_what_is_missing(self):
        self.start(FakeLab(), "f1-loss-l3")
        lab = FakeLab()
        lab.clock += timedelta(hours=1)
        self.assertEqual(self.start(lab, "--all"), 0)
        self.assertEqual(len(self.log()), 28)

    def test_waits_the_quiet_time_before_the_first_run_too(self):
        lab = FakeLab()
        self.start(lab, "f1-loss-l3")
        self.assertEqual(lab.sleeps, [CATALOGUE["evaluation"]["quiet_before_s"], 90])

    def test_unhealthy_lab_injects_nothing(self):
        lab = FakeLab(unhealthy="probes failing")
        self.assertEqual(self.start(lab, "f1-loss-l3"), 1)
        self.assertEqual(lab.commands, [])
        self.assertFalse(self.path.exists())

    def test_ctrl_c_undoes_the_fault_and_logs_aborted(self):
        lab = FakeLab(interrupt_after_s=10)
        self.assertEqual(self.start(lab, "f1-loss-l3", "f2-delay-l3"), 1)
        self.assertEqual(lab.commands[-1], "docker exec pathlens-r1 sh /lab/apply-tbf.sh")
        run, = self.log()
        self.assertEqual((run["status"], run["notes"]), ("aborted", "stopped by the user"))

    def test_ctrl_c_with_a_failed_undo_does_not_claim_a_clean_lab(self):
        self.assertEqual(self.start(FakeLab(interrupt_after_s=10, fail="apply-tbf"), "f1-loss-l3"), 1)
        self.assertNotIn("No fault is left", self.err)
        self.assertIn("apply-tbf", self.err)

    def test_ctrl_c_waits_for_a_fault_that_has_no_undo(self):
        lab = FakeLab(interrupt_after_s=10)
        self.start(lab, "f7-cpu-checkout")
        run, = self.log()
        lasted = ai_contracts.parse_time(run["end"]) - ai_contracts.parse_time(run["start"])
        self.assertGreaterEqual(lasted.total_seconds(), 90)
        self.assertEqual(run["status"], "aborted")

    def test_failed_inject_is_undone_and_stops_the_batch(self):
        lab = FakeLab(fail="netem")
        self.assertEqual(self.start(lab, "f1-loss-l3", "f2-delay-l3"), 1)
        self.assertEqual(len(lab.commands), 2)
        self.assertEqual(self.log()[0]["status"], "aborted")

    def test_failed_undo_still_runs_the_others_and_stops_the_batch(self):
        lab = FakeLab(fail="ip link set eth0 up")
        self.assertEqual(self.start(lab, "f4-down-l2", "f1-loss-l3"), 1)
        self.assertEqual([c.split()[-1] for c in lab.commands], ["down", "up", "/lab/apply-routes.sh", "/lab/apply-routes.sh"])
        self.assertIn("undo", self.log()[0]["notes"])

    def test_run_that_was_killed_is_undone_first_and_logged(self):
        self.start(FakeLab(), "f1-loss-l3")
        run, = self.log()
        self.path.unlink()
        self.running().write_text(json.dumps(run | {"end": None}))
        lab = FakeLab()
        lab.clock += timedelta(hours=1)
        self.assertEqual(self.start(lab, "f2-delay-l3"), 0)
        self.assertEqual(lab.commands[0], "docker exec pathlens-r1 sh /lab/apply-tbf.sh")
        self.assertEqual([r["status"] for r in self.log()], ["aborted", "completed"])

    def test_a_log_that_is_not_valid_is_not_touched(self):
        self.path.parent.mkdir()
        self.path.write_text('{"runs": []}')
        self.assertEqual(self.start(FakeLab(), "f1-loss-l3"), 1)
        self.assertEqual(self.path.read_text(), '{"runs": []}')

    def test_unknown_scenario_and_dry_run_change_nothing(self):
        self.assertEqual(self.start(FakeLab(), "f9-nothing"), 2)
        self.assertIn("f9-nothing", self.err)
        lab = FakeLab()
        self.assertEqual(self.start(lab, "--all", "--dry-run"), 0)
        self.assertEqual((lab.commands, self.path.exists()), ([], False))


if __name__ == "__main__":
    unittest.main()
