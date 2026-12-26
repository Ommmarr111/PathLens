"""Checks of the study tools that need no lab:  python3 -m unittest discover -s study"""
import contextlib
import copy
import io
import itertools
import json
import math
import pathlib
import random
import re
import shutil
import subprocess
import sys
import tempfile
import unittest
from unittest import mock

import yaml

import faults
import lab
import levels
import networks
import score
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


    def test_a_new_network_never_has_an_older_shape(self):
        old = [Network.load(d.name) for d in sorted(FOLDER.iterdir()) if d.is_dir() and not d.name.startswith("new-")]
        for network in old:
            self.assertTrue(networks.same_shape(network, network))
        self.assertTrue(networks.same_shape(Network.load("test-campus-1"), Network.load("tuning-campus")))
        self.assertFalse(networks.same_shape(Network.load("test-campus-1"), Network.load("test-campus-2")))
        with tempfile.TemporaryDirectory() as folder, mock.patch.object(networks, "FOLDER", pathlib.Path(folder)):
            for number in range(5):
                used = list(old)
                for kind in KINDS:
                    for size in networks.NEW_SIZES.get(kind, SIZES):
                        network = networks.write(f"new-{kind}-{size}", kind, size, number, used)
                        self.assertFalse(any(networks.same_shape(network, other) for other in used))
                        used.append(network)
        drawn_new = sorted(FOLDER.glob("new-*"))
        if drawn_new:
            new = [Network.load(d.name) for d in drawn_new]
            self.assertEqual(len(new), 12)
            self.assertFalse([(a.name, b.name) for a in new for b in old if networks.same_shape(a, b)])


class FaultLists(unittest.TestCase):
    def plans(self):
        for folder in sorted(f for f in FOLDER.iterdir() if f.is_dir()):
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

    def test_the_number_gives_the_test_networks_again(self):
        for kind, file in (("test", "drawn.json"), ("new", "drawn-new.json")):
            if not (FOLDER / file).exists():
                continue        # not drawn yet
            with tempfile.TemporaryDirectory() as folder, mock.patch.object(networks, "FOLDER", pathlib.Path(folder)), contextlib.redirect_stdout(io.StringIO()):
                for older in FOLDER.iterdir():      # the shapes that the second round may not repeat
                    if older.is_dir() and not older.name.startswith(("new-", f"{kind}-")):
                        shutil.copytree(older, pathlib.Path(folder) / older.name)
                networks.main(["", kind, json.loads((FOLDER / file).read_text(encoding="utf-8"))["number"]])
                again = {f.relative_to(folder): f.read_bytes() for f in pathlib.Path(folder).glob(f"{kind}-*/*")}
            self.assertEqual(again, {f.relative_to(FOLDER): f.read_bytes() for f in FOLDER.glob(f"{kind}-*/*")})
            self.assertEqual(len(again), 24)

    def test_every_host_fault_comes_in_half_of_the_networks(self):
        for pair in zip(*faults.deal(12, random.Random(5))):
            self.assertEqual(sorted(map(pair.count, set(pair))), [6, 6])

    def test_catalogue_is_valid_and_the_witness_knows_every_fault(self):
        v6 = json.loads(lab.committed("contracts/ai/scenario-catalogue.json"))
        for net, plan in self.plans():
            catalogue = faults.catalogue(v6, net, plan["runs"])
            self.assertEqual(ai_contracts.catalogue_errors(catalogue, ai_contracts.load_topology(FOLDER / net.name / "topology.yaml")), [])
            for run in plan["runs"]:
                commands = ai_contracts.render_commands(catalogue, ai_contracts.load_topology(FOLDER / net.name / "topology.yaml"), run["scenario"])
                for command in (*commands["inject"], *commands["undo"]):
                    if "/lab/" in command:
                        self.assertRegex(command, r"^docker exec pathlens-", "only the containers of the nodes have the scripts of the lab")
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

    def test_the_engine_is_the_one_to_test(self):
        for branch, folders in (("origin/engine-0.3", ("backend", "contracts")), ("origin/main", ("ai-service", "lab", "scripts", "db"))):
            if subprocess.run(["git", "rev-parse", "--verify", "-q", branch], cwd=ROOT, capture_output=True).returncode:
                self.skipTest(f"{branch} is not in this checkout; independence.sh checks this on every run")
            self.assertEqual(subprocess.run(["git", "diff", "--quiet", branch, "--", *folders], cwd=ROOT).returncode, 0, branch)


class LessData(unittest.TestCase):
    """On the example bundle of the contract, which comes from v6."""

    def setUp(self):
        self.bundle = json.loads((ROOT / "contracts/ai/examples/evidence-bundle.l3-delay.json").read_text(encoding="utf-8"))
        self.net = Network.load("v6")
        begin, end = (levels.unix(self.bundle["windows"][w][k]) for w, k in (("baseline", "start"), ("incident", "end")))
        # The example leaves these out; the study's evidence has them.
        there = {"baseline": 0, "current": 0, "max": 0, "status": "ok"}
        self.bundle["service_probes"]["dns"].update(success_pct=there, lookup_ms=there)
        for link in self.bundle["links"]:
            link["qdisc_drops_per_s"] = there
        # Every port sends 5 % of its speed, receives 10 %, and drops 2 packets a second.
        self.ports = {}
        for link in self.bundle["links"]:
            step = link["capacity_mbps"] * 1e6 / 8
            self.ports[link["measured_at"]] = {
                name: [[begin - 35 + i, 7 + rate * i] for i in range(int(end - begin) + 36)] for name, rate in (("tx", 0.05 * step), ("rx", 0.1 * step), ("drops", 2))}
        self.all = levels.variants(self.bundle, self.net, self.ports, "seed")

    def test_nothing_hidden_changes_nothing(self):
        before = copy.deepcopy(self.bundle)
        self.assertEqual(self.all["1", "delivered", 0], before)

    def test_every_level_takes_out_what_it_says(self):
        def there(bundle):
            pings = [p for k in bundle["links"] for p in k["probes"]]
            return (len(pings), sum(p["latency_ms"]["status"] == "ok" for p in pings),
                    sum(k["qdisc_drops_per_s"]["status"] == "ok" for k in bundle["links"]), bundle["service_probes"]["dns"]["lookup_ms"]["status"] == "ok")
        links, pings = len(self.bundle["links"]), sum(len(k["probes"]) for k in self.bundle["links"])
        self.assertEqual(there(self.bundle), (pings, pings, links, True))
        for level, form, counters, service in (("2", "delivered", links, True), ("2", "left out", links, True), ("3", "delivered", links, True), ("4", "left out", 0, True),
                                               ("ports", "left out", links, False), ("ports-30", "left out", links, False)):
            self.assertEqual(there(self.all[level, form, 0]), (pings if form == "delivered" else 0, 0, counters, service), (level, form))

    def test_slower_counters_keep_a_steady_rate(self):
        for link in self.all["3", "left out", 0]["links"]:
            self.assertEqual([d["util_pct"] for d in link["utilisation"]], [{"baseline": v, "current": v, "max": v, "status": "ok"} for v in (5, 10)])
            self.assertEqual(link["qdisc_drops_per_s"]["max"], 2)

    def test_a_counter_that_starts_again(self):
        self.assertEqual(levels.readings([[0, 100], [30, 400], [60, 90]], [0, 30, 60]), [(30, 10), (60, 3)])
        self.assertEqual(levels.readings([[0, 100], [60, 400]], [0, 30, 60]), [(60, 5)], "a failed reading is skipped")

    def test_the_trace_of_the_fault_tool(self):
        port = self.bundle["links"][0]["measured_at"]
        opened = self.bundle["incident"]["opened_at"]
        log = {"runs": [{"fault_type": "link_down", "target": "x", "start": opened, "end": opened}, {"fault_type": "link_loss", "target": port, "start": opened, "end": opened}]}
        self.assertEqual(levels.port_with_a_trace(self.bundle, log), port)
        self.assertIsNone(levels.port_with_a_trace(self.bundle, {"runs": log["runs"][:1]}))
        self.bundle["links"][0]["qdisc_drops_per_s"] = {"baseline": 2, "current": 7, "max": 9, "status": "ok"}
        everything = levels.variants(self.bundle, self.net, self.ports, "seed", port)
        for level, form, drops in (("1", "delivered", 9), ("1-clean", "left out", 2), ("2", "left out", 2), ("3", "left out", 2), ("ports", "left out", 2)):
            self.assertEqual(everything[level, form, 0]["links"][0]["qdisc_drops_per_s"]["max"], drops, level)
        self.assertEqual(everything["1-clean", "left out", 0]["links"][1:], self.bundle["links"][1:])

    def test_silent_routers(self):
        for share, silent in ((75, 1), (50, 1), (25, 2)):       # of 3 routers
            for draw in range(levels.DRAWS):
                bundle = self.all[f"silent-{share}", "left out", draw]
                quiet = {r for r in self.net.routers if not any(p["src_if"].startswith(r) for k in bundle["links"] for p in k["probes"])}
                self.assertEqual(len(quiet), silent, share)
                self.assertTrue(all((k["qdisc_drops_per_s"]["status"] == "ok") == (k["measured_at"].split(":")[0] not in quiet) for k in bundle["links"]))


class Scores(unittest.TestCase):
    def test_ranges(self):
        low, high = score.wilson(0.5, 100)
        self.assertAlmostEqual(low, 0.404, 3)
        self.assertAlmostEqual(high, 0.596, 3)
        # For equally large networks the range over networks is the usual one of a mean.
        top = dict(enumerate([8, 7, 6, 8, 7, 5, 8, 8, 6, 7, 7, 8]))
        values = [v / 8 for v in top.values()]
        mean = sum(values) / 12
        half = 2.201 * math.sqrt(sum((v - mean) ** 2 for v in values) / 11 / 12)
        low, high = score.over_networks(top, dict.fromkeys(range(12), 8))
        self.assertAlmostEqual(low, mean - half)
        self.assertAlmostEqual(high, mean + half)

    def test_sign_test(self):
        self.assertEqual(score.sign_test(0, 0), 1)
        self.assertAlmostEqual(score.sign_test(0, 6), 2 / 64)

    def test_outcomes(self):
        link, other = {"kind": "link", "id": "L2"}, {"kind": "link", "id": "L3"}
        self.assertEqual([score.outcome(*x) for x in ((None, None, None), (None, "i", link), (link, None, None), (link, "i", None), (link, "i", link), (link, "i", {"kind": "link", "id": "L3"}))],
                         ["quiet, as it should be", "false alarm", "not noticed", "no answer", "right", "wrong"])
        dns = {"kind": "node", "id": "dns"}
        self.assertEqual([score.outcome(link, "i", {**a, "also": b}) for a, b in ((link, dns), (dns, link), (other, dns))], ["one of two", "one of two", "wrong"])

    def test_two_parts_with_the_same_confidence_are_one_answer(self):
        suspects = [{"kind": "link", "id": "L4", "confidence": 0.5}, {"kind": "node", "id": "dns", "confidence": 0.5}]
        self.assertEqual(levels.first_of(suspects, two=True), {**suspects[0], "also": {"kind": "node", "id": "dns"}})
        self.assertEqual(levels.first_of(suspects), suspects[0], "the other analyzers are scored as in the first round")
        suspects[1]["confidence"] = 0.4
        self.assertEqual(levels.first_of(suspects, two=True), suspects[0])


if __name__ == "__main__":
    unittest.main()
