"""Fail the CI job if any test was skipped, or if no test ran at all.

The Docker-based tests skip themselves when Docker is not running (handy on a
laptop). In CI Docker must be there, so a skip would hide tests that never ran.
Usage: python fail-on-skipped-tests.py <folder with .trx files>
"""
import pathlib
import sys
import xml.etree.ElementTree as ET

NS = "{http://microsoft.com/schemas/VisualStudio/TeamTest/2010}"

folder = pathlib.Path(sys.argv[1])
files = sorted(folder.rglob("*.trx"))
if not files:
    sys.exit(f"No .trx files found in {folder}.")

skipped_total = 0
run_total = 0
for trx in files:
    counters = ET.parse(trx).getroot().find(f"{NS}ResultSummary/{NS}Counters")
    total, executed = int(counters.get("total")), int(counters.get("executed"))
    skipped = total - executed
    skipped_total += skipped
    run_total += executed
    print(f"{trx.name}: total={total} executed={executed} skipped={skipped}")

if run_total == 0:
    sys.exit("No tests ran (check the test filter).")
if skipped_total:
    sys.exit(f"{skipped_total} test(s) were skipped. In CI every test must run (is Docker available?).")
print("No skipped tests.")
