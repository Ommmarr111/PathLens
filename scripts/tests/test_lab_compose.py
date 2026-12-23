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
BLACKBOX = yaml.safe_load((ROOT / "lab" / "blackbox.yml").read_text())
DNSMASQ = (ROOT / "lab" / "dnsmasq.conf").read_text()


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

    def test_no_network_is_external(self):
        # A fresh `up` (CI, a teammate's laptop) must create every network itself.
        for name, network in COMPOSE["networks"].items():
            self.assertFalse(network.get("external", False), name)

    def test_only_topology_nodes_are_on_link_networks(self):
        # topology.yaml is fixed: no extra host on a lab link. Exporters and probes join a node's namespace.
        nodes = {n["id"] for n in TOPOLOGY["nodes"]}
        for name, service in SERVICES.items():
            links = set(service.get("networks") or []) - {"management"}
            if links:
                self.assertIn(name, nodes, f"{name} is on {sorted(links)}")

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

    def test_checkout_resolves_the_database_through_the_dns_node(self):
        # NW-11 (D-064): by name, asked from the node dns, and never known to Docker's own resolver.
        ips = {n["id"]: n["interfaces"][0]["ip"] for n in TOPOLOGY["nodes"]}
        self.assertIn("Host=database;", SERVICES["checkout-app"]["environment"]["ConnectionStrings__Demo"])
        self.assertEqual(SERVICES["checkout"]["dns"], [ips["dns"]])
        self.assertEqual(SERVICES["dnsmasq"]["network_mode"], "service:dns")
        self.assertIn(SERVICES["dnsmasq"]["container_name"], next(n for n in TOPOLOGY["nodes"] if n["id"] == "dns")["aliases"])
        self.assertFalse(set(SERVICES["checkout"]["networks"]) & set(SERVICES["database"]["networks"]))
        records = [line.split("=")[1] for line in DNSMASQ.splitlines() if line.startswith("host-record=")]
        self.assertEqual(sorted(records), sorted(f"{n},{ips[n]}" for n in ("checkout", "database")))

    def test_only_the_two_apps_have_a_cpu_limit(self):
        # NW-12 (D-065): Faults 6 and 7 must slow their target, not the rest of the host.
        limits = {name: s["cpus"] for name, s in SERVICES.items() if "cpus" in s}
        self.assertEqual(limits, {"checkout-app": 0.5, "database-app": 0.5})

    def test_dns_probe_asks_the_dns_node_for_the_database(self):
        job = next(j for j in PROMETHEUS["scrape_configs"] if j["job_name"] == "dns_lookup")
        self.assertEqual(job["static_configs"][0], {"targets": ["10.0.4.10:53"], "labels": {"src": "R1", "dst": "dns"}})
        module = BLACKBOX["modules"][job["params"]["module"][0]]
        self.assertEqual(module["dns"]["query_name"], "database")

    def test_lab_database_has_the_same_server_settings_as_database_nolab(self):
        self.assertEqual(SERVICES["database-app"]["command"], NOLAB["database-nolab"]["command"])
        self.assertEqual(SERVICES["database-app"]["environment"], NOLAB["database-nolab"]["environment"])

    def test_postgres_exporter_connects_to_lab_database(self):
        exporter = SERVICES["postgres-exporter"]

        # In R3's namespace (D-037): R3 is on L6 next to the database, and on management for Prometheus.
        self.assertEqual(exporter["network_mode"], "service:R3")
        self.assertNotIn("networks", exporter)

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
        target = jobs["postgres-exporter"]["static_configs"][0]
        self.assertEqual(target["targets"], ["pathlens-r3:9187"])
        self.assertEqual(target["labels"], {"node": "database"})

    def test_uptime_probe_runs_from_client_through_the_lab(self):
        # NW-10 (D-063): the probe leaves from client's namespace and targets checkout's lab IP,
        # never its management address, so uptime covers the lab links.
        self.assertEqual(SERVICES["blackbox-client"]["network_mode"], "service:client")
        self.assertIn("management", SERVICES["client"]["networks"])
        job = next(j for j in PROMETHEUS["scrape_configs"] if j["job_name"] == "uptime_checkout")
        checkout = next(n for n in TOPOLOGY["nodes"] if n["id"] == "checkout")
        ip = checkout["interfaces"][0]["ip"]
        self.assertEqual(job["static_configs"][0]["targets"], [f"http://{ip}:8080/products"])
        self.assertEqual(job["static_configs"][0]["labels"], {"src": "client", "dst": "checkout"})
        self.assertEqual(job["scrape_interval"], "1s")
        self.assertEqual(job["params"]["module"], ["http_uptime"])
        self.assertIn("http_uptime", BLACKBOX["modules"])


if __name__ == "__main__":
    unittest.main()
