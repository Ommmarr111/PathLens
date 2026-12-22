"""Tests for scripts/faults/burst_resolution.py with made-up samples (no Prometheus). Run from the
repository root: python3 -m unittest discover -s scripts/tests
"""
import pathlib
import sys
import unittest
import xml.etree.ElementTree as ElementTree

ROOT = pathlib.Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts" / "faults"))
import burst_resolution  # noqa: E402

RUN = {"run_id": "run-0001", "scenario_id": "f8-microburst-l2", "target_link": "L2"}
# Five bursts of 2 s, 15 s apart, on an otherwise idle link; 10 s of 300 s are full.
ONE_S = [(t, 100.0 if t % 15 < 2 else 0.0) for t in range(75)]
FIVE_MIN = [(t, min(t, 75) / 75 * 3.3) for t in range(375)]


def summary():
    return burst_resolution.summarise(RUN, 10, ONE_S, FIVE_MIN, [(0, 4.0), (1, 200.0)], [(0, 4.0), (300, 8.0)])


class BurstResolution(unittest.TestCase):
    def test_peaks_of_both_resolutions(self):
        numbers = summary()
        self.assertEqual((numbers["util_peak_1s_pct"], numbers["util_peak_5min_pct"]), (100.0, 3.3))
        self.assertEqual(numbers["seconds_at_least_95_pct"], 10)
        self.assertEqual((numbers["checkout_peak_1s_ms"], numbers["checkout_peak_5min_ms"]), (200.0, 8.0))

    def test_chart_has_a_panel_with_two_lines_per_run(self):
        svg = ElementTree.fromstring(burst_resolution.chart([(summary(), 0, 75, ONE_S, FIVE_MIN)] * 2))
        self.assertEqual(len(svg.findall("{http://www.w3.org/2000/svg}path")), 4)

    def test_points_outside_the_chart_are_left_out(self):
        self.assertEqual(burst_resolution.path([(-1, 50), (0, 0), (10, 100), (11, 50)], 0, 10, 0).count("L"), 1)


if __name__ == "__main__":
    unittest.main()
