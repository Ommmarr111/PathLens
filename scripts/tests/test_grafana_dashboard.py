"""Tests for scripts/grafana_dashboard.py. Run from the repository root:
python3 -m unittest discover -s scripts/tests
"""
import json
import pathlib
import sys
import unittest

import yaml

ROOT = pathlib.Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
import grafana_dashboard  # noqa: E402

TOPOLOGY = yaml.safe_load((ROOT / "lab" / "topology.yaml").read_text())
CATALOGUE = grafana_dashboard.catalogue(ROOT / "backend" / "config" / "metric-catalog.json")
WINDOWS = {"rate": 5, "loss": 30}


def build():
    return grafana_dashboard.dashboard(TOPOLOGY, CATALOGUE, WINDOWS)


def panel(title):
    return next(p for p in build()["panels"] if p["title"].startswith(title))


class DashboardTests(unittest.TestCase):
    def test_committed_dashboard_is_generated(self):
        committed = json.loads((ROOT / "ops" / "grafana" / "dashboards" / "pathlens-links.json").read_text())
        self.assertEqual(committed, build(),
                         "Regenerate: python3 scripts/grafana_dashboard.py lab/topology.yaml "
                         "backend/config/metric-catalog.json > ops/grafana/dashboards/pathlens-links.json")

    def test_utilisation_has_both_directions_of_all_six_links(self):
        legends = [t["legendFormat"] for t in panel("Link utilisation")["targets"]]
        self.assertEqual(12, len(legends))
        self.assertIn("L2 R1→R2", legends)
        self.assertIn("L2 R2→R1", legends)
        self.assertIn("L6 database→R3", legends)

    def test_utilisation_query_matches_metrics_md(self):
        # Metrics.md R2: L2 is measured at R1:eth0, bps / (capacity_mbps * 1e6) * 100, capacity 10.
        exprs = {t["legendFormat"]: t["expr"] for t in panel("Link utilisation")["targets"]}
        self.assertEqual(
            'rate(node_network_transmit_bytes_total{node="R1",device="eth0"}[5s]) * 8 / (10 * 1e6) * 100',
            exprs["L2 R1→R2"])
        self.assertEqual(
            'rate(node_network_receive_bytes_total{node="R1",device="eth0"}[5s]) * 8 / (10 * 1e6) * 100',
            exprs["L2 R2→R1"])

    def test_probes_are_the_eight_of_metrics_md_r3(self):
        expected = {("R1:eth0", "R2"), ("R2:eth0", "R1"), ("R1:eth1", "R3"), ("R3:eth0", "R1"),
                    ("R1:eth2", "dns"), ("R1:eth3", "client"), ("R2:eth1", "checkout"), ("R3:eth1", "database")}
        found = {(src_if, dst) for _, _, src_if, dst in grafana_dashboard.probes(TOPOLOGY)}
        self.assertEqual(expected, found)

    def test_probe_queries_use_the_catalogue_windows_and_matchers(self):
        loss = panel("Probe loss")["targets"][0]["expr"]
        rtt = panel("Probe RTT")["targets"][0]["expr"]
        self.assertEqual('(1 - avg_over_time(probe_success{src_if="R1:eth0",dst="R2"}[30s])) * 100', loss)
        self.assertEqual('probe_icmp_duration_seconds{phase="rtt",src_if="R1:eth0",dst="R2"} * 1000', rtt)

    def test_drops_cover_every_router_interface(self):
        self.assertEqual(8, len(panel("Queue drops")["targets"]))

    def test_dashboard_is_read_only_and_uses_the_provisioned_data_source(self):
        d = build()
        self.assertFalse(d["editable"])
        self.assertEqual("pathlens-links", d["uid"])
        for p in d["panels"]:
            for t in p["targets"]:
                self.assertEqual({"type": "prometheus", "uid": "prometheus"}, t["datasource"])


if __name__ == "__main__":
    unittest.main()
