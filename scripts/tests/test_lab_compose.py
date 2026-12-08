"""lab/compose.yaml against lab/topology.yaml (NW-3, NW-4). Run from the repository root:
python3 -m unittest discover -s scripts/tests
"""
import pathlib
import unittest

import yaml

ROOT = pathlib.Path(__file__).resolve().parents[2]
COMPOSE = yaml.safe_load((ROOT / "lab" / "compose.yaml").read_text())
TOPOLOGY = yaml.safe_load((ROOT / "lab" / "topology.yaml").read_text())
SERVICES = COMPOSE["services"]


def tbf_rates(node):
    """{ifname: Mbit} from the TBF variable of a node's service."""
    pairs = SERVICES[node]["environment"]["TBF"].split()
    return {name: int(mbit) for name, mbit in (pair.split(":") for pair in pairs)}


class LabCompose(unittest.TestCase):
    def test_every_topology_node_is_a_service(self):
        for node in TOPOLOGY["nodes"]:
            self.assertIn(node["id"], SERVICES, node["id"])

    def test_interfaces_and_ips_match_the_topology(self):
        for node in TOPOLOGY["nodes"]:
            networks = SERVICES[node["id"]]["networks"]
            for interface in node["interfaces"]:
                ifname = interface["id"].split(":")[1]
                attached = networks.get(interface["link"])
                self.assertIsNotNone(attached, f'{interface["id"]} is not on {interface["link"]}')
                self.assertEqual(attached["interface_name"], ifname, interface["id"])
                self.assertEqual(attached["ipv4_address"], interface["ip"], interface["id"])

    def test_link_networks_match_the_topology_subnets(self):
        for link in TOPOLOGY["links"]:
            network = COMPOSE["networks"][link["id"]]
            self.assertTrue(network["internal"], link["id"])
            self.assertEqual(network["ipam"]["config"][0]["subnet"], link["subnet"], link["id"])

    def test_both_ends_of_every_link_are_shaped_to_its_capacity(self):
        # Topology rule: capacity_mbps MUST equal the tbf rate on both ends of the link.
        for link in TOPOLOGY["links"]:
            for end in (link["a"], link["b"]):
                node, ifname = end.split(":")
                self.assertEqual(tbf_rates(node).get(ifname), link["capacity_mbps"], f'{link["id"]} at {end}')

    def test_only_topology_interfaces_are_shaped(self):
        interfaces = {i["id"] for n in TOPOLOGY["nodes"] for i in n["interfaces"]}
        for node in TOPOLOGY["nodes"]:
            for ifname in tbf_rates(node["id"]):
                self.assertIn(f'{node["id"]}:{ifname}', interfaces)

    def test_database_is_not_on_the_management_network(self):
        # checkout must reach the database only through R2, R1 and R3 (docs/team-handoff.md §2.1).
        self.assertNotIn("management", SERVICES["database"]["networks"])

    def test_every_service_is_in_the_lab_profile(self):
        for name, service in SERVICES.items():
            self.assertEqual(service.get("profiles"), ["lab"], name)

    def test_management_network_is_not_declared_again(self):
        # It comes from ops/tracing/compose.yaml in the merged model (D-031).
        self.assertNotIn("management", COMPOSE["networks"])

    def test_images_are_pinned(self):
        for name, service in SERVICES.items():
            image = service["image"]
            self.assertIn(":", image, name)
            self.assertFalse(image.endswith(":latest"), name)


if __name__ == "__main__":
    unittest.main()
