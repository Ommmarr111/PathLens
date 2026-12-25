"""Checks of the study tools that need no lab:  python3 -m unittest discover -s study"""
import itertools
import json
import random
import re
import subprocess
import sys
import unittest

import yaml

import faults
import lab
import networks
import witness
from networks import FOLDER, HOSTS, KINDS, ROOT, SIZES, Network, ways

sys.path.insert(0, str(ROOT / "scripts"))
import ai_contracts  # noqa: E402

TUNING = ("v6", "pilot", "tuning-ring", "tuning-campus")


def in_any_order(document):
    if isinstance(document, dict):
        return {k: in_any_order(v) for k, v in document.items()}
    return sorted((in_any_order(x) for x in document), key=repr) if isinstance(document, list) else document


def drawn(kind, size, seed):
    rng = random.Random(seed)
    return Network("drawn", yaml.safe_load(networks.as_yaml(networks.topology_of(*networks.draw(kind, size, rng), rng), "drawn")))


class DrawnNetworks(unittest.TestCase):
    def setUp(self):
        self.nets = [(kind, size, drawn(kind, size, f"{seed}")) for kind in KINDS for size in SIZES for seed in range(15)]

    def test_shape(self):
        for kind, size, net in self.nets:
            loops = len(net.links) - len(HOSTS) - size + 1
            self.assertEqual(len(net.routers), size)
            self.assertEqual(len(ways(net.neighbours, net.routers[0])[0]), size, "every router can be reached")
            self.assertTrue({"tree": loops == 0, "ring": loops == 1, "campus": loops >= 1, "mesh": loops >= 2}[kind], (kind, loops))

    def test_one_way_between_every_two_hosts_and_the_same_way_back(self):
        for _, _, net in self.nets:
            for a, b in itertools.combinations(HOSTS, 2):
                self.assertEqual(ways(net.neighbours, net.place[a])[1][net.place[b]], 1)
                self.assertEqual(net.way(a, b), net.way(b, a)[::-1])

    def test_routes_follow_the_way(self):
        for _, _, net in self.nets:
            table = lab.routes(net)
            owner = {p["ip"]: name.split(":")[0] for name, p in net.ports.items()}
            subnet = {h: net.links[net.of_node[h][0]["link"]]["subnet"] for h in HOSTS}
            for a, b in itertools.permutations(HOSTS, 2):
                node, crossed = owner[table[a][0][1]], [net.of_node[a][0]["link"]]
                while node != net.place[b]:
                    hop = owner[dict(table[node])[subnet[b]]]
                    crossed.append(net.by_pair[frozenset((node, hop))])
                    node = hop
                self.assertEqual([*crossed, net.of_node[b][0]["link"]], net.way(a, b))

    def test_evidence_holds_every_link_of_the_service(self):
        for _, _, net in self.nets:
            self.assertLessEqual(set(net.service_links()), set(net.evidence_links()))
        self.assertTrue(any(len(net.dns_only_links()) > 1 for _, _, net in self.nets), "some networks have a DNS way of their own")

    def test_the_same_number_gives_the_same_network(self):
        for kind in KINDS:
            self.assertEqual(drawn(kind, 6, "x").topology, drawn(kind, 6, "x").topology)


class FaultLists(unittest.TestCase):
    def plans(self):
        for folder in sorted(FOLDER.iterdir()):
            yield Network.load(folder.name), json.loads((folder / "plan.json").read_text(encoding="utf-8"))

    def test_ten_runs_on_six_different_links_of_the_service(self):
        for net, plan in self.plans():
            links = [r["expected"]["id"] for r in plan["runs"] if r["group"] == "link"]
            self.assertEqual((len(plan["runs"]), len(links), len(set(links))), (10, 6, 6), net.name)
            self.assertLessEqual(set(links), set(net.service_links()))
            for run in plan["runs"]:
                target, cause = run["scenario"]["target"], run["expected"]
                if run["group"] == "link":
                    self.assertEqual(net.ports[target]["link"], cause["id"])
                self.assertEqual(run["scenario"]["duration_s"], faults.DURATION_S)
            self.assertEqual((plan["evidence_links"], plan["extra_hosts"]), (net.evidence_links(), net.extra_hosts()))

    def test_every_host_fault_comes_in_half_of_the_networks(self):
        for pair in zip(*faults.deal(12, random.Random(5))):
            self.assertEqual(sorted(map(pair.count, set(pair))), [6, 6])

    def test_catalogue_is_valid_and_the_witness_knows_every_fault(self):
        v6 = json.loads(lab.committed("contracts/ai/scenario-catalogue.json"))
        for net, plan in self.plans():
            catalogue = faults.catalogue(v6, net, plan["runs"])
            self.assertEqual(ai_contracts.catalogue_errors(catalogue, ai_contracts.load_topology(FOLDER / net.name / "topology.yaml")), [])
            for run in plan["runs"]:
                far = {p: "address" for p in net.ports}
                self.assertTrue(witness.expected({**run["scenario"], "run_id": "x"}, far))


class LabFiles(unittest.TestCase):
    def written(self, name):
        return lab.files(Network.load(name), json.loads((FOLDER / name / "plan.json").read_text(encoding="utf-8")))

    def test_v6_comes_out_as_it_is(self):
        """The tool gives back the lab that the engine was built on, so a new network differs only in the network."""
        written = self.written("v6")
        for path in ("lab/compose.yaml", "lab/prometheus.yml", "lab/blackbox.yml"):
            ours, v6 = yaml.safe_load(written[path]), yaml.safe_load(lab.committed(path))
            self.assertEqual(in_any_order(ours), in_any_order({k: v6[k] for k in ours}), path)
        for path in ("lab/topology.yaml", "lab/dnsmasq.conf", "lab/allow-lab-forwarding.sh"):
            self.assertEqual(written[path], lab.committed(path), path)

    def test_no_trace_of_v6_in_the_others(self):
        for name in TUNING[1:]:
            written = self.written(name)
            for path in ("lab/compose.yaml", "lab/prometheus.yml", "lab/blackbox.yml", "lab/dnsmasq.conf", "lab/apply-routes.sh"):
                text = "\n".join(line for line in written[path].splitlines() if not line.startswith("#"))
                self.assertIsNone(re.search(r"10\.0\.\d|\bR\d\b", text), (name, path))

    def test_engine_code_is_that_of_main(self):
        main = subprocess.run(["git", "rev-parse", "--verify", "-q", "origin/main"], cwd=ROOT, capture_output=True, text=True).stdout.strip()
        if not main:
            self.skipTest("origin/main is not in this checkout; independence.sh checks this on every run")
        self.assertEqual(subprocess.run(["git", "diff", "--quiet", "origin/main", "--", "backend", "ai-service", "lab", "scripts", "db"], cwd=ROOT).returncode, 0)


if __name__ == "__main__":
    unittest.main()
