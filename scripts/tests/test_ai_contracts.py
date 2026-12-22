"""Tests for scripts/ai_contracts.py. Run from the repository root:
python3 -m unittest discover -s scripts/tests
"""
import copy
import json
import pathlib
import sys
import unittest

ROOT = pathlib.Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
import ai_contracts  # noqa: E402

EXAMPLES = ROOT / "contracts" / "ai" / "examples"
BUNDLE = json.loads((EXAMPLES / "evidence-bundle.l3-delay.json").read_text())
RESULT = json.loads((EXAMPLES / "analysis-result.l3-delay.rules.json").read_text())
REFUSAL = json.loads((EXAMPLES / "analysis-result.insufficient-evidence.json").read_text())


def changed(document, change):
    document = copy.deepcopy(document)
    change(document)
    return document


class Examples(unittest.TestCase):
    def test_bundle_example_is_valid(self):
        self.assertEqual(ai_contracts.bundle_errors(BUNDLE), [])

    def test_rules_result_example_is_valid(self):
        self.assertEqual(ai_contracts.result_errors(RESULT, BUNDLE), [])

    def test_insufficient_evidence_example_is_valid(self):
        self.assertEqual(ai_contracts.result_errors(REFUSAL, BUNDLE), [])


class Bundle(unittest.TestCase):
    def assertError(self, bundle, text):
        errors = ai_contracts.bundle_errors(bundle)
        self.assertTrue(any(text in e for e in errors), errors)

    def test_missing_value_is_null_not_zero_status_required(self):
        def drop_status(b):
            del b["links"][0]["utilisation"][0]["util_pct"]["status"]
        self.assertError(changed(BUNDLE, drop_status), "status")

    def test_candidate_without_evidence(self):
        self.assertError(
            changed(BUNDLE, lambda b: b["candidates"].append({"kind": "link", "id": "L9", "layer": "network"})),
            "link L9 has no entry in links",
        )

    def test_link_candidate_must_be_network(self):
        def wrong_layer(b):
            b["candidates"][0]["layer"] = "database"
        self.assertError(changed(BUNDLE, wrong_layer), "schema")

    def test_path_links_must_match_hops(self):
        def swap(b):
            b["paths"][1]["links"] = ["L5", "L3", "L2", "L6"]
        self.assertError(changed(BUNDLE, swap), "differ from the hops")

    def test_missing_pointer_must_exist(self):
        def bad_pointer(b):
            b["data_quality"]["missing"].append("/links/99/qdisc_drops_per_s")
        self.assertError(changed(BUNDLE, bad_pointer), "does not exist")

    def test_missing_pointer_cannot_be_ok(self):
        def ok_pointer(b):
            b["data_quality"]["missing"].append("/links/1/probes/0/latency_ms")
        self.assertError(changed(BUNDLE, ok_pointer), "has status ok")

    def test_estimated_source_has_no_outside_db_ms(self):
        def outside(b):
            b["db_calls"]["outside_db_ms"]["current"]["count"] = 5
        self.assertError(changed(BUNDLE, outside), "must be empty")

    def test_ground_truth_field_is_rejected(self):
        self.assertError(changed(BUNDLE, lambda b: b.update(fault="L3")), "schema")

    def test_node_reason_outside_health_reason_is_rejected(self):
        def reason(b):
            b["nodes"][0]["reachability"]["reasons"].append("router_is_sad")
        self.assertError(changed(BUNDLE, reason), "schema")

    def test_timestamp_that_is_not_date_time_is_rejected(self):
        self.assertError(changed(BUNDLE, lambda b: b.update(created_at="yesterday")), "schema")


class Result(unittest.TestCase):
    def assertError(self, result, text):
        errors = ai_contracts.result_errors(result, BUNDLE)
        self.assertTrue(any(text in e for e in errors), errors)

    def test_unknown_suspect(self):
        def invent(r):
            r["suspects"][0]["id"] = "L8"
        self.assertError(changed(RESULT, invent), "not a candidate")

    def test_wrong_layer_for_suspect(self):
        def wrong(r):
            r["suspects"][2]["layer"] = "application"
        self.assertError(changed(RESULT, wrong), "the bundle says database")

    def test_more_than_three_suspects(self):
        def four(r):
            r["suspects"].append(copy.deepcopy(r["suspects"][2]) | {"rank": 4})
        self.assertError(changed(RESULT, four), "schema")

    def test_confidence_must_not_increase(self):
        def up(r):
            r["suspects"][1]["confidence"] = 0.95
        self.assertError(changed(RESULT, up), "must not increase")

    def test_evidence_pointer_must_exist(self):
        def bad(r):
            r["suspects"][0]["evidence"][0]["pointer"] = "/links/1/probes/7/latency_ms"
        self.assertError(changed(RESULT, bad), "does not exist in the bundle")

    def test_layer_matches_rank_one(self):
        def other(r):
            r["layer"]["value"] = "database"
        self.assertError(changed(RESULT, other), "rank 1")

    def test_ok_needs_a_suspect(self):
        def empty(r):
            r["suspects"] = []
        self.assertError(changed(RESULT, empty), "schema")

    def test_ai_needs_a_model_name(self):
        def ai(r):
            r["analyzer"]["kind"] = "ai"
        self.assertError(changed(RESULT, ai), "schema")

    def test_bundle_id_must_match(self):
        self.assertError(changed(RESULT, lambda r: r.update(bundle_id="other")), "does not match")


# ---------------------------------------------------------------- AI-3

TOPOLOGY = ai_contracts.load_topology()
CATALOGUE = json.loads(ai_contracts.CATALOGUE_FILE.read_text())
FAULT_LOG = json.loads((EXAMPLES / "fault-log.example.json").read_text())


def fault(catalogue, fault_type):
    return ai_contracts.find(catalogue["fault_types"], "fault_type", fault_type)


def scenario(catalogue, scenario_id):
    return ai_contracts.find(catalogue["scenarios"], "scenario_id", scenario_id)


class Catalogue(unittest.TestCase):
    def assertError(self, catalogue, text):
        errors = ai_contracts.catalogue_errors(catalogue, TOPOLOGY)
        self.assertTrue(any(text in e for e in errors), errors)

    def test_catalogue_is_valid(self):
        self.assertEqual(ai_contracts.catalogue_errors(CATALOGUE, TOPOLOGY), [])

    def test_the_eight_faults_of_the_proposal(self):
        self.assertEqual([f["fault_no"] for f in CATALOGUE["fault_types"]], list(range(1, 9)))
        layers = {f["fault_type"]: f["layer"] for f in CATALOGUE["fault_types"]}
        # Metrics.md, open item 2 (R4 targets)
        self.assertEqual(layers["db_overload"], "database")
        self.assertEqual(layers["cpu_saturation"], "application")
        self.assertEqual(layers["dns_failure"], "dns")
        self.assertEqual(fault(CATALOGUE, "db_overload")["allowed_targets"], ["database"])
        self.assertEqual(fault(CATALOGUE, "cpu_saturation")["allowed_targets"], ["checkout"])
        self.assertEqual({f["fault_no"] for f in CATALOGUE["fault_types"] if f["negative_case"]}, {6, 7})

    def test_enough_runs_planned(self):
        evaluation = CATALOGUE["evaluation"]
        self.assertGreaterEqual(len(CATALOGUE["scenarios"]) * evaluation["repeats_per_scenario"], 20)

    def test_congestion_only_on_10_mbit_links(self):
        def on_l5(c):
            fault(c, "link_congestion")["allowed_targets"].append("R2:eth1")
        self.assertError(changed(CATALOGUE, on_l5), "on a 100 Mbit link")

    def test_target_must_exist(self):
        def ghost(c):
            fault(c, "link_loss")["allowed_targets"].append("R1:eth9")
        self.assertError(changed(CATALOGUE, ghost), "not an interface of topology.yaml")

    def test_network_fault_targets_an_interface(self):
        def node(c):
            fault(c, "link_loss")["allowed_targets"] = ["R1"]
        self.assertError(changed(CATALOGUE, node), "schema")

    def test_scenario_target_must_be_allowed(self):
        def other(c):
            scenario(c, "f1-loss-l2")["target"] = "R2:eth0"
        self.assertError(changed(CATALOGUE, other), "is not allowed")

    def test_scenario_parameters_match_the_variant(self):
        def extra(c):
            scenario(c, "f1-loss-l2")["parameters"]["delay_ms"] = 5
        self.assertError(changed(CATALOGUE, extra), "differ from the variant")

    def test_scenario_parameter_in_range(self):
        def big(c):
            scenario(c, "f1-loss-l2")["parameters"]["loss_pct"] = 80
        self.assertError(changed(CATALOGUE, big), "outside 1 to 50")

    def test_placeholder_must_be_known(self):
        def typo(c):
            fault(c, "link_delay")["variants"]["netem"]["inject"] = ["tc qdisc add dev {iface} root netem"]
        self.assertError(changed(CATALOGUE, typo), "{iface} cannot be filled")

    def test_node_fault_cannot_use_interface_placeholders(self):
        def peer(c):
            fault(c, "db_overload")["variants"]["heavy_queries"]["undo"] = ["docker exec {peer_container} true"]
        self.assertError(changed(CATALOGUE, peer), "{peer_container} cannot be filled")

    def test_every_fault_type_has_a_scenario(self):
        def drop(c):
            c["scenarios"] = [s for s in c["scenarios"] if s["fault_type"] != "microburst"]
        self.assertError(changed(CATALOGUE, drop), "microburst: no scenario")


class Commands(unittest.TestCase):
    def test_congestion_matches_the_nw9_run(self):
        # .github/scripts/lab-runs.py (D-038): iperf3 server on R2, client on R1 towards 10.0.2.2 for 60 s
        commands = ai_contracts.render_commands(CATALOGUE, TOPOLOGY, scenario(CATALOGUE, "f3-congestion-l2"))
        self.assertEqual(commands["inject"], [
            "docker exec -d pathlens-r2 iperf3 -s -1",
            "sleep 1",
            "docker exec -d pathlens-r1 iperf3 -c 10.0.2.2 -t 60",
        ])

    def test_loss_matches_the_nw9_run(self):
        commands = ai_contracts.render_commands(CATALOGUE, TOPOLOGY, scenario(CATALOGUE, "f1-loss-l3"))
        self.assertEqual(commands, {
            "inject": ["docker exec pathlens-r1 tc qdisc replace dev eth1 root netem loss 5%"],
            "undo": ["docker exec pathlens-r1 sh /lab/apply-tbf.sh"],
        })

    def test_node_fault_runs_in_the_app_container(self):
        commands = ai_contracts.render_commands(CATALOGUE, TOPOLOGY, scenario(CATALOGUE, "f7-cpu-checkout"))
        self.assertTrue(commands["inject"][0].startswith("docker exec -d checkout "), commands)
        self.assertIn("seq 8", commands["inject"][0])
        self.assertIn("timeout 90 ", commands["inject"][0])


class FaultLog(unittest.TestCase):
    def assertError(self, log, text):
        errors = ai_contracts.fault_log_errors(log, CATALOGUE, TOPOLOGY)
        self.assertTrue(any(text in e for e in errors), errors)

    def test_example_is_valid(self):
        self.assertEqual(ai_contracts.fault_log_errors(FAULT_LOG, CATALOGUE, TOPOLOGY), [])

    def test_target_link_is_derived_from_the_interface(self):
        def wrong(log):
            log["runs"][1]["target_link"] = "L2"
        self.assertError(changed(FAULT_LOG, wrong), "target_link is 'L2'")

    def test_node_fault_has_no_target_link(self):
        def link(log):
            log["runs"][3]["target_link"] = "L5"
        self.assertError(changed(FAULT_LOG, link), "schema")

    def test_layer_comes_from_the_catalogue(self):
        def network(log):
            log["runs"][3]["layer"] = "database"
        self.assertError(changed(FAULT_LOG, network), "layer is 'database'")

    def test_unknown_scenario(self):
        def ghost(log):
            log["runs"][0]["scenario_id"] = "f9-ghost"
        self.assertError(changed(FAULT_LOG, ghost), "not in the catalogue")

    def test_commands_must_be_the_catalogues(self):
        def edited(log):
            log["runs"][1]["commands"]["inject"] = ["docker exec pathlens-r1 tc qdisc replace dev eth1 root netem loss 50%"]
        self.assertError(changed(FAULT_LOG, edited), "commands differ")

    def test_runs_must_not_overlap(self):
        def overlap(log):
            log["runs"][1]["start"] = "2027-02-10T13:40:30Z"
        self.assertError(changed(FAULT_LOG, overlap), "must not overlap")

    def test_quiet_time_before_a_run(self):
        def soon(log):
            log["runs"][1]["start"] = "2027-02-10T13:42:00Z"
        self.assertError(changed(FAULT_LOG, soon), "quiet_before_s")

    def test_end_after_start(self):
        def backwards(log):
            log["runs"][0]["end"] = "2027-02-10T13:39:00Z"
        self.assertError(changed(FAULT_LOG, backwards), "start must be before end")

    def test_timestamps_are_utc(self):
        def local(log):
            log["runs"][0]["start"] = "2027-02-10T15:40:00+02:00"
        self.assertError(changed(FAULT_LOG, local), "schema")

    def test_repeat_appears_once(self):
        def again(log):
            log["runs"][4]["scenario_id"] = "f1-loss-l3"
        self.assertError(changed(FAULT_LOG, again), "f1-loss-l3 repeat 1 appears twice")


class Score(unittest.TestCase):
    RUN = ai_contracts.find(FAULT_LOG["runs"], "run_id", "run-0003")  # f2-delay-l3, matches the AI-1 example
    GRACE = CATALOGUE["evaluation"]["match_grace_s"]

    def test_expected_suspect(self):
        self.assertEqual(ai_contracts.expected_suspect(self.RUN), {"kind": "link", "id": "L3", "layer": "network"})
        cpu = ai_contracts.find(FAULT_LOG["runs"], "run_id", "run-0004")
        self.assertEqual(ai_contracts.expected_suspect(cpu), {"kind": "node", "id": "checkout", "layer": "application"})

    def test_rules_example_scores_top1(self):
        s = ai_contracts.score(self.RUN, BUNDLE, RESULT, self.GRACE)
        self.assertEqual((s["scored"], s["top1"], s["top3"], s["layer_correct"], s["valid"]),
                         (True, True, True, True, True))
        self.assertEqual(s["detection_s"], 7.0)  # opened 14:05:42, injected 14:05:35

    def test_refusal_scores_nothing(self):
        s = ai_contracts.score(self.RUN, BUNDLE, REFUSAL, self.GRACE)
        self.assertEqual((s["top1"], s["top3"], s["layer_correct"]), (False, False, False))

    def test_rank_two_is_top3_not_top1(self):
        def swap(r):
            r["suspects"][0], r["suspects"][1] = r["suspects"][1], r["suspects"][0]
        s = ai_contracts.score(self.RUN, BUNDLE, changed(RESULT, swap), self.GRACE)
        self.assertEqual((s["top1"], s["top3"]), (False, True))

    def test_incident_long_after_the_run_is_not_matched(self):
        late = changed(BUNDLE, lambda b: b["incident"].update(opened_at="2027-02-10T14:30:00Z"))
        s = ai_contracts.score(self.RUN, late, RESULT, self.GRACE)
        self.assertEqual((s["scored"], s["detection_s"]), (False, None))

    def test_aborted_run_is_not_scored(self):
        aborted = changed(self.RUN, lambda r: r.update(status="aborted"))
        self.assertFalse(ai_contracts.score(aborted, BUNDLE, RESULT, self.GRACE)["scored"])


if __name__ == "__main__":
    unittest.main()
