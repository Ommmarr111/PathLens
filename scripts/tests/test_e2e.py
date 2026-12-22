"""scripts/e2e/e2e.sh injects a scenario of the catalogue with its own copy of the commands: they must not drift apart.
Run from the repository root: python3 -m unittest discover -s scripts/tests
"""
import json
import pathlib
import re
import sys
import unittest

ROOT = pathlib.Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
import ai_contracts  # noqa: E402

SCRIPT = (ROOT / "scripts" / "e2e" / "e2e.sh").read_text()


def body(function):
    """The commands of a shell function, one per line."""
    return [line.strip() for line in re.search(rf"^{function}\(\) {{\n(.*?)^}}", SCRIPT, re.M | re.S).group(1).splitlines()]


class E2eFault(unittest.TestCase):
    def setUp(self):
        self.catalogue = json.loads(ai_contracts.CATALOGUE_FILE.read_text())
        self.scenario = next(s for s in self.catalogue["scenarios"] if s["scenario_id"] == "f4-down-l2")

    def test_commands_are_those_of_the_catalogue(self):
        commands = ai_contracts.render_commands(self.catalogue, ai_contracts.load_topology(), self.scenario)
        self.assertEqual(commands["inject"], body("inject_l2_down"))
        self.assertEqual(commands["undo"], body("undo_l2_down"))

    def test_the_run_describes_the_scenario(self):
        run = json.loads(re.search(r"printf '(\{.*\})'", SCRIPT).group(1))["runs"][0]
        self.assertEqual((self.scenario["fault_type"], self.scenario["target"]), (run["fault_type"], run["target"]))
        self.assertIn(f"sleep {self.scenario['duration_s']}\n", SCRIPT)


if __name__ == "__main__":
    unittest.main()
