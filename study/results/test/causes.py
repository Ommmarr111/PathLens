"""Where the right answers are lost, from the stored evidence of the 12 test networks:

    python3 -I study/results/test/causes.py

Written after the test, to explain its result. It changes no answer and no score.
"""
import collections
import gzip
import json
import pathlib
import tarfile

HERE = pathlib.Path(__file__).resolve().parent


def stored(run, kind):
    with tarfile.open(HERE / f"{run['batch']}.tar.xz") as batch:
        return json.load(batch.extractfile(next(m for m in batch if m.name.endswith(f"{run['incident']}.{kind}.json"))))


def ping_rise(link):
    """The largest rise of the ping time over a link in ms, against the time before the fault."""
    times = [p["latency_ms"] for p in link["probes"]]
    return max((t["current"] - t["baseline"] for t in times if None not in (t.get("current"), t.get("baseline"))), default=float("nan"))


def main():
    runs = [r for r in json.loads((HERE / "results.json").read_text(encoding="utf-8")) if r["expected"] and r["incident"]]
    levels = {(x["batch"], x["incident"], x["level"], x["form"], x["draw"]): x["rules"] for x in json.loads(gzip.open(HERE / "levels.json.gz").read())}

    print("Weak delay (15 ms): the rise of the ping time on the broken link. The rules need 20 ms.")
    for r in (r for r in runs if r["fault"] == "delay-weak"):
        link = next(k for k in stored(r, "bundle")["links"] if k["link_id"] == r["expected"]["id"])
        print(f"  {r['network']:14} {link['link_id']}  {ping_rise(link):5.1f} ms  {r['answers']['1/delivered/0']['outcome']['rules']}")

    print("\nA slow DNS server, and 200 ms delay on a link that only DNS uses: what the evidence shows")
    for r in sorted((r for r in runs if r["fault"] == "dns-slow" or r["fault"] == "delay-strong" and r["dns_only"]), key=lambda r: r["fault"]):
        bundle, answer = stored(r, "bundle"), stored(r, "rules")
        slow = ", ".join(f"{k['link_id']} +{ping_rise(k):.0f} ms" for k in bundle["links"] if ping_rise(k) >= 20)
        suspects = ", ".join(f"{s['id']} {s['confidence']}" for s in answer.get("result", answer)["suspects"])
        print(f"  {r['network']:14} broken: {r['expected']['id']:4} slow links: {slow:12} DNS lookup {bundle['service_probes']['dns']['lookup_ms']['current']:4.0f} ms  suspects: {suspects}")

    for level, form in (("1", "delivered"), ("2", "left out"), ("3", "left out"), ("4", "left out")):
        wrong = collections.Counter()
        for r in runs:
            if r["answers"][f"{level}/{form}/0"]["outcome"]["rules"] == "wrong":
                named = levels[r["batch"], r["incident"], level, form, 0]["id"]
                wrong[f"{r['fault']} on a link that {'only DNS uses' if r['dns_only'] else 'the calls use'}, named: {named}"] += 1
        print(f"\nWrong answers at level {level}: {sum(wrong.values())}")
        for text, count in sorted(wrong.items()):
            print(f"  {count} x {text}")


if __name__ == "__main__":
    main()
