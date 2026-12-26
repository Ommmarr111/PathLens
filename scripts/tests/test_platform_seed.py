"""Tests for scripts/platform_seed.py. Run from the repository root:
python3 -m unittest discover -s scripts/tests
"""
import copy
import pathlib
import sys
import unittest

import yaml

ROOT = pathlib.Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
import platform_seed  # noqa: E402

TOPOLOGY = yaml.safe_load((ROOT / "lab" / "topology.yaml").read_text())


def broken(change):
    topology = copy.deepcopy(TOPOLOGY)
    change(topology)
    return topology


def node(topology, node_id):
    return next(n for n in topology["nodes"] if n["id"] == node_id)


def link(topology, link_id):
    return next(l for l in topology["links"] if l["id"] == link_id)


class CheckTests(unittest.TestCase):
    def test_lab_topology_is_valid(self):
        nodes, interfaces, links = platform_seed.check(TOPOLOGY)
        self.assertEqual((7, 12, 6), (len(nodes), len(interfaces), len(links)))

    def assert_rejected(self, change, text):
        with self.assertRaises(platform_seed.TopologyError) as caught:
            platform_seed.check(broken(change))
        self.assertIn(text, str(caught.exception))

    def test_duplicate_node(self):
        self.assert_rejected(lambda t: t["nodes"].append(copy.deepcopy(node(t, "dns"))), "duplicate node id dns")

    def test_duplicate_ip(self):
        self.assert_rejected(lambda t: node(t, "dns")["interfaces"][0].update(ip="10.0.2.1"), "duplicate IP 10.0.2.1")

    def test_duplicate_alias(self):
        self.assert_rejected(lambda t: node(t, "dns")["aliases"].append("r1"), "duplicate alias r1")

    def test_interface_id_not_node_ifname(self):
        self.assert_rejected(lambda t: node(t, "dns")["interfaces"][0].update(id="dnsmasq:eth0"), "id must be dns:<ifname>")

    def test_ip_outside_subnet(self):
        self.assert_rejected(lambda t: node(t, "dns")["interfaces"][0].update(ip="10.0.9.10"), "outside L4 subnet")

    def test_interface_link_mismatch(self):
        self.assert_rejected(lambda t: node(t, "dns")["interfaces"][0].update(link="L7"), "says link L7")

    def test_interface_used_by_two_links(self):
        self.assert_rejected(lambda t: link(t, "L7").update(b="dns:eth0"), "used by two links")

    def test_a_end_not_router(self):
        def swap(t):
            l4 = link(t, "L4")
            l4["a"], l4["b"] = l4["b"], l4["a"]
        self.assert_rejected(swap, "a end must be a router interface")

    def test_capacity_not_positive(self):
        self.assert_rejected(lambda t: link(t, "L2").update(capacity_mbps=0), "capacity_mbps must be an integer above 0")

    def test_monitoring_names_what_the_file_has(self):
        for key, value, text in [
            ("service", "shop", "service 'shop' is not under `services`"),
            ("client", None, "client None is not a node"),
            ("dns", "resolver", "dns 'resolver' is not a node"),
            ("database", "checkout", "must be on different nodes"),
        ]:
            with self.subTest(key=key):
                self.assert_rejected(lambda t: t["monitoring"].update({key: value}), text)

    def test_monitoring_is_optional(self):
        platform_seed.check(broken(lambda t: t.pop("monitoring")))
        platform_seed.check(broken(lambda t: (t["monitoring"].pop("dns"), t["monitoring"].pop("database"))))


class RenderTests(unittest.TestCase):
    def test_committed_seed_is_up_to_date(self):
        raw = (ROOT / "lab" / "topology.yaml").read_bytes()
        import hashlib
        expected = platform_seed.render(yaml.safe_load(raw), "sha256:" + hashlib.sha256(raw).hexdigest())
        committed = (ROOT / "db" / "platform" / "002_seed.sql").read_text()
        self.assertEqual(expected, committed, "Regenerate db/platform/002_seed.sql (see its header).")

    def test_quotes_are_escaped(self):
        self.assertEqual("'it''s'", platform_seed.sql("it's"))
        self.assertEqual("NULL", platform_seed.sql(None))


if __name__ == "__main__":
    unittest.main()
