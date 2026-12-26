"""The files that lab/network.sh runs (scripts/network_files.py, D-092): the lab's own network must come out as the lab that is
written by hand, and other networks must have ways, probes and roles that fit their file. Run from the repository root:
python3 -m unittest discover -s scripts/tests
"""
import copy
import functools
import itertools
import pathlib
import re
import sys
import unittest

import yaml

ROOT = pathlib.Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
import network_files  # noqa: E402
from platform_seed import TopologyError  # noqa: E402

V6 = (ROOT / "lab/topology.yaml").read_text(encoding="utf-8")
SHOP = (ROOT / "lab/examples/shop.yaml").read_text(encoding="utf-8")


@functools.cache
def made(text):
    """The files as documents. Only to read: every test gets the same ones."""
    files = network_files.files(text)
    return {name: yaml.safe_load(files[name]) for name in ("compose.yaml", "prometheus.yml", "blackbox.yml")} | {"text": files}


def lab(name):
    return yaml.safe_load((ROOT / "lab" / name).read_text(encoding="utf-8"))


def jobs(prometheus):
    return {j["job_name"]: j for j in prometheus["scrape_configs"]}


def topology(routers, links, monitoring=None, hosts=()):
    """A small file: links as (id, a, b); every node gets its ports and addresses from them."""
    nodes = {n: {"id": n, "type": "router" if n in routers else "host", "interfaces": []} for n in (*routers, *hosts)}
    written = []
    for number, (link, a, b) in enumerate(links, 1):
        ends = []
        for side, node in enumerate((a, b), 1):
            port = f"{node}:p{len(nodes[node]['interfaces'])}"
            nodes[node]["interfaces"].append({"id": port, "ip": f"10.9.{number}.{side}", "link": link})
            ends.append(port)
        written.append({"id": link, "a": ends[0], "b": ends[1], "capacity_mbps": 10})
    for node, service in (("web", "shop"),):
        if node in nodes:
            nodes[node]["services"] = [service]
    return yaml.safe_dump({"version": 1, "nodes": list(nodes.values()), "links": written} | ({"monitoring": monitoring} if monitoring else {}))


class LikeTheLab(unittest.TestCase):
    """The lab is the proof that the shape works, so the same file has to give the same lab."""

    @classmethod
    def setUpClass(cls):
        cls.made = made(V6)
        cls.services, cls.old = cls.made["compose.yaml"]["services"], lab("compose.yaml")["services"]

    def test_the_same_pings_from_the_same_ports(self):
        def pings(prometheus, blackbox):
            return {(c["targets"][0], c["labels"]["src"], c["labels"]["src_if"], c["labels"]["dst"],
                     blackbox["modules"][c["labels"]["module"]]["icmp"]["source_ip_address"])
                    for c in jobs(prometheus)["blackbox-icmp"]["static_configs"]}

        self.assertEqual(pings(self.made["prometheus.yml"], self.made["blackbox.yml"]), pings(lab("prometheus.yml"), lab("blackbox.yml")))

    def test_the_same_scrape_jobs(self):
        new, old = jobs(copy.deepcopy(self.made["prometheus.yml"])), jobs(lab("prometheus.yml"))
        self.assertEqual(list(new), list(old))
        for name in old:
            for job in (new[name], old[name]):
                for config in job["static_configs"]:
                    config["targets"] = [re.sub(r"^(pathlens-|node\.)", "", t) for t in config["targets"]]
                    config["labels"] = {k: v for k, v in config.get("labels", {}).items() if k not in ("module", "exporter")}
                job["static_configs"].sort(key=str)
                for rule in job.get("relabel_configs", []):
                    rule["replacement"] = re.sub(r"^(pathlens-|node\.)", "", rule.get("replacement", ""))
            self.assertEqual(new[name], old[name], name)

    def test_the_same_service_probes(self):
        new, old = self.made["blackbox.yml"]["modules"], lab("blackbox.yml")["modules"]
        for module in ("http_uptime", "dns_database"):
            self.assertEqual(new[module], old[module])

    def test_the_same_apps(self):
        for app in ("checkout-app", "database-app", "client-load", "postgres-exporter", "dnsmasq", "prometheus", "cadvisor"):
            new, old = (yaml.safe_dump(s[app]) for s in (self.services, self.old))
            for a, b in (("node.", ""), ("lab/generated/", "lab/"), ("R3", "r3"), ("  OTEL_SERVICE_NAME: checkout\n", ""),
                         ("container_name: dnsmasq", "container_name: dns")):
                new, old = new.replace(a, b), old.replace(a, b)
            self.assertEqual(yaml.safe_load(new), yaml.safe_load(old), app)

    def test_the_same_nodes(self):
        for node in yaml.safe_load(V6)["nodes"]:
            new, old = self.services[f"node.{node['id'].lower()}"], self.old[node["id"]]
            self.assertEqual(new["environment"]["TBF"], old["environment"]["TBF"])
            self.assertEqual({k: n["interface_name"] for k, n in new["networks"].items() if k != "management"},
                             {k: n["interface_name"] for k, n in old["networks"].items() if k != "management"})
            self.assertEqual("management" in new["networks"], "management" in old["networks"])
            for key in ("image", "command", "cap_add", "healthcheck", "sysctls", "hostname", "dns"):
                self.assertEqual(new.get(key), old.get(key), f"{node['id']} {key}")


class Ways(unittest.TestCase):
    def follow(self, text, start, goal):
        """The links that a packet really takes, hop by hop through the ROUTES of the containers."""
        net = network_files.Network(network_files.read(text))
        services = made(text)["compose.yaml"]["services"]
        owner = {p["ip"]: p for p in net.ports.values()}
        here, target, links = start, net.ip(goal), []
        while here != goal:
            environment = services[f"node.{here.lower()}"]["environment"]
            direct = {far: own for _, own, far in (entry.split("/") for entry in environment["LINKS"].split())}
            hop = target if target in direct else dict(r.split("/") for r in environment["ROUTES"].split())[target]
            links.append(owner[direct[hop]]["link"])
            here = owner[hop]["node"]
            self.assertLess(len(links), 30, "the packet goes round")
        return links

    def test_the_ways_of_the_lab(self):
        self.assertEqual(self.follow(V6, "client", "checkout"), ["L7", "L2", "L5"])
        self.assertEqual(self.follow(V6, "checkout", "database"), ["L5", "L2", "L3", "L6"])

    def test_of_two_ways_the_link_that_comes_first_as_text(self):
        self.assertEqual(self.follow(SHOP, "desk", "web1"), ["L1", "L2", "L4", "L6"])    # not L3, L5; not the second cable L40

    def test_the_answer_comes_back_over_the_same_links(self):
        # From the web side alone, L3 comes first; the question went over L2.
        text = topology(["A", "B", "C", "D"], [("L1", "A", "pc"), ("L2", "A", "B"), ("L6", "B", "D"), ("L4", "A", "C"), ("L3", "D", "C"), ("L7", "D", "web")],
                        {"service": "shop", "client": "pc"}, ["pc", "web"])
        question = self.follow(text, "pc", "web")
        self.assertEqual(question, ["L1", "L2", "L6", "L7"])
        self.assertEqual(self.follow(text, "web", "pc"), question[::-1])

    def test_every_node_reaches_every_node(self):
        for text in (V6, SHOP):
            nodes = [n["id"] for n in yaml.safe_load(text)["nodes"]]
            for start, goal in itertools.permutations(nodes, 2):
                self.follow(text, start, goal)

    def test_a_host_passes_no_traffic_on(self):
        text = topology(["A", "B", "C"], [("L1", "A", "h"), ("L2", "B", "h"), ("L3", "A", "C"), ("L4", "C", "B")], hosts=["h"])
        self.assertEqual(self.follow(text, "A", "B"), ["L3", "L4"])


class Roles(unittest.TestCase):
    LINKS = [("L1", "A", "pc"), ("L2", "A", "web"), ("L3", "A", "sql"), ("L4", "A", "ns")]

    def make(self, **roles):
        return made(topology(["A"], self.LINKS, {"service": "shop", "client": "pc", **roles}, ["pc", "web", "sql", "ns"]))

    def connection(self, files):
        return files["compose.yaml"]["services"]["checkout-app"]["environment"]["ConnectionStrings__Demo"].split(";")[0]

    def test_names_of_the_example(self):
        files = made(SHOP)
        services, scrape = files["compose.yaml"]["services"], jobs(files["prometheus.yml"])
        self.assertEqual(services["checkout-app"]["environment"]["OTEL_SERVICE_NAME"], "shop")
        self.assertEqual(self.connection(files), "Host=sql1")
        self.assertEqual([services[a]["container_name"] for a in ("checkout-app", "database-app", "dnsmasq")], ["web1", "sql1", "ns1"])
        self.assertEqual(services["node.web1"]["dns"], ["172.16.10.10"])
        self.assertEqual(scrape["uptime_checkout"]["static_configs"], [{"targets": ["http://172.16.6.10:8080/products"], "labels": {"src": "desk", "dst": "shop"}}])
        self.assertEqual(scrape["dns_lookup"]["static_configs"], [{"targets": ["172.16.10.10:53"], "labels": {"src": "far", "dst": "ns1"}}])
        self.assertIn("host-record=sql1,172.16.8.10", files["text"]["dnsmasq.conf"])
        links = files["text"]["links.txt"].splitlines()
        self.assertIn("L7 farm:p5 store:p1", links)
        self.assertEqual([line.split()[0] for line in links[-3:]], ["L3", "L5", "L40"])     # no watched call crosses these

    def test_without_dns_the_service_uses_the_address(self):
        files = self.make(database="sql")
        self.assertEqual(self.connection(files), "Host=10.9.3.2")
        self.assertNotIn("dnsmasq", files["compose.yaml"]["services"])
        self.assertNotIn("dns_lookup", jobs(files["prometheus.yml"]))
        self.assertNotIn("dns", files["compose.yaml"]["services"]["node.web"])

    def test_without_database_it_runs_beside_the_service(self):
        files = self.make(dns="ns")
        services = files["compose.yaml"]["services"]
        self.assertEqual(self.connection(files), "Host=127.0.0.1")
        self.assertEqual(services["database-app"]["network_mode"], "service:node.web")
        self.assertNotIn("postgres-exporter", services)
        self.assertEqual(files["blackbox.yml"]["modules"]["dns_database"]["dns"]["query_name"], "web")

    def test_without_monitoring_only_the_links_are_measured(self):
        files = made(topology(["A"], self.LINKS, None, ["pc", "web", "sql", "ns"]))
        self.assertNotIn("checkout-app", files["compose.yaml"]["services"])
        self.assertEqual([j for j in jobs(files["prometheus.yml"]) if j in ("uptime_checkout", "dns_lookup", "postgres-exporter")], [])
        self.assertEqual(len(jobs(files["prometheus.yml"])["blackbox-icmp"]["static_configs"]), 4)

    def test_every_service_that_is_named_exists(self):
        for text in (V6, SHOP):
            services = made(text)["compose.yaml"]["services"]
            for name, service in services.items():
                named = [*(service.get("depends_on") or {}), *re.findall(r"^service:(.+)", service.get("network_mode", ""))]
                self.assertEqual([n for n in named if n not in services and n not in ("database-log-init", "otel-collector")], [], name)
                self.assertEqual(service["profiles"], ["lab"], name)


class Refused(unittest.TestCase):
    def refused(self, text, reason):
        with self.assertRaisesRegex(TopologyError, reason):
            network_files.files(text)

    def test_what_a_container_cannot_have(self):
        self.refused(SHOP.replace("ge-0.0.0", "GigabitEthernet0"), "at most 15")
        self.refused(SHOP.replace("L40", "L40;reboot"), "L and a number")
        self.refused(SHOP.replace("service: shop", "service: $(id)").replace("[shop]", "[$(id)]"), "the name can have")
        self.refused(topology(["A", "a"], [("L1", "A", "a")]), "other letters")
        self.refused(topology(["A", "B"], [("L1", "A", "B")]).replace("10.9.1.1", "10.9.1.1 dev x"), "not an IPv4 address")

    def test_what_platform_seed_refuses(self):
        self.refused(SHOP.replace("client: desk", "client: nobody"), "is not a node")
        self.refused("just text", "not a topology")

    def test_numbers_as_names_are_names(self):
        self.assertIn("node.1", made(topology(["1", "2"], [("L1", "1", "2")]))["compose.yaml"]["services"])


if __name__ == "__main__":
    unittest.main()
