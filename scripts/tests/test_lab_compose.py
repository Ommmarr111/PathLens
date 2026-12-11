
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
NOLAB = yaml.safe_load((ROOT / "ops" / "tracing" / "compose.checkout.yaml").read_text())["services"]
PROMETHEUS = yaml.safe_load((ROOT / "lab" / "prometheus.yml").read_text())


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
        external_links = {
            link_id
            for link_id, network in COMPOSE["networks"].items()
            if network.get("external", False)
        }

        self.assertEqual(external_links, {"L6"})

        for link in TOPOLOGY["links"]:
            network = COMPOSE["networks"][link["id"]]

            if link["id"] == "L6":
                self.assertTrue(network["external"], link["id"])
                self.assertEqual(network["name"], "topology_L6", link["id"])
            else:
                self.assertTrue(network["internal"], link["id"])
                self.assertEqual(
                    network["ipam"]["config"][0]["subnet"],
                    link["subnet"],
                    link["id"],
                )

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
            if "build" in service:
                continue
            image = service["image"]
            self.assertIn(":", image, name)
            self.assertFalse(image.endswith(":latest"), name)

    def test_apps_run_in_their_node_namespace_and_carry_the_node_name(self):
        # cAdvisor's `name` label is the container name; it must be a node alias (Metrics.md R2).
        aliases = {n["id"]: n["aliases"] for n in TOPOLOGY["nodes"]}
        for app, node in (("checkout-app", "checkout"), ("database-app", "database")):
            self.assertEqual(SERVICES[app]["network_mode"], f"service:{node}", app)
            self.assertIn(SERVICES[app]["container_name"], aliases[node], app)
            self.assertEqual(SERVICES[app]["depends_on"][node]["condition"], "service_healthy", app)

    def test_checkout_reaches_the_database_by_its_lab_ip(self):
        connection = SERVICES["checkout-app"]["environment"]["ConnectionStrings__Demo"]
        self.assertIn("Host=10.0.6.10;", connection)

    def test_lab_database_has_the_same_server_settings_as_database_nolab(self):
        self.assertEqual(SERVICES["database-app"]["command"], NOLAB["database-nolab"]["command"])
        self.assertEqual(SERVICES["database-app"]["environment"], NOLAB["database-nolab"]["environment"])

    def test_postgres_exporter_connects_to_lab_database(self):
        exporter = SERVICES["postgres-exporter"]

        self.assertIn("L6", exporter["networks"])
        self.assertIn("management", exporter["networks"])

        self.assertEqual(
            exporter["environment"]["DATA_SOURCE_URI"],
            "10.0.6.10:5432/checkout?sslmode=disable",
        )
        self.assertEqual(exporter["environment"]["DATA_SOURCE_USER"], "checkout")
        self.assertEqual(
            exporter["depends_on"]["database-app"]["condition"],
            "service_healthy",
        )

    def test_prometheus_scrapes_postgres_exporter(self):
        jobs = {
            job["job_name"]: job
            for job in PROMETHEUS["scrape_configs"]
        }

        self.assertIn("postgres-exporter", jobs)
        self.assertIn(
            "postgres-exporter:9187",
            jobs["postgres-exporter"]["static_configs"][0]["targets"],
        )


if __name__ == "__main__":
    unittest.main()
