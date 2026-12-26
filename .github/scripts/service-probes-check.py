"""NW-10 and NW-11 "Done when" (P2 Technical Baseline §6, V21 to V23): the HTTP uptime probe and the DNS
probe on the running lab.

  V21  one series of job uptime_checkout, labels src=client and dst=checkout, a sample every second
  V22  probe_http_status_code tells a 5xx answer (database-app stopped) from no answer (L2 down: 0),
       and the probe is back to 200 after each fault is undone
  also a 200 ms netem delay on L3, then on L2 (scenario link_delay): the probe's duration rises by at
       least one delay and it still gets 200 within its 900 ms limit, so the fault reads as slow
  V23  one series of job dns_lookup (src=R1, dst=dns); its answer time is probe_dns_duration_seconds
       {phase="request"}. A 300 ms delay on dns:eth0 (variant delay of dns_failure) slows both probes; with
       dnsmasq stopped (f5-dns-stop) both fail while the ICMP probe of L4 stays up
L2 goes down and up with the link_down commands of contracts/ai/scenario-catalogue.json.
Prints the probe's samples of each phase. Exit code 0 only if everything passes. Each fault is undone
even when a check fails.
Usage: python3 -I service-probes-check.py   (PROMETHEUS_URL, default http://localhost:9090)
"""
import json
import os
import subprocess
import sys
import time
import urllib.parse
import urllib.request

PROMETHEUS = os.environ.get("PROMETHEUS_URL", "http://localhost:9090")
JOB = '{job="uptime_checkout"}'
DNS = '{job="dns_lookup"}'
DNS_REQUEST = '{job="dns_lookup",phase="request"}'
L4 = '{job="blackbox-icmp",src_if="R1:eth2"}'
FAULT_S = 20
SETTLE_S = 5
failed = []


def query(promql):
    url = f"{PROMETHEUS}/api/v1/query?" + urllib.parse.urlencode({"query": promql})
    with urllib.request.urlopen(url, timeout=30) as resp:
        return json.loads(resp.read().decode())["data"]["result"]


def samples(metric, seconds, selector=JOB):
    """Raw sample values of the last `seconds`."""
    result = query(f"{metric}{selector}[{seconds}s]")
    return [float(v) for _, v in result[0]["values"]] if result else []


def check(ok, message):
    print(("PASS  " if ok else "FAIL  ") + message)
    if not ok:
        failed.append(message)


def docker(*command):
    subprocess.run(["docker", *command], check=True)


def phase(name):
    codes, success, durations = (samples(m, FAULT_S - SETTLE_S) for m in
                                 ("probe_http_status_code", "probe_success", "probe_duration_seconds"))
    print(f"{name}: status codes {[int(c) for c in codes]}, "
          f"duration {min(durations, default=0):.3f} to {max(durations, default=0):.3f} s")
    return codes, success


def recovered(name):
    for _ in range(60):
        if all(len(ok := samples("probe_success", 5, s)) >= 4 and all(ok) for s in (JOB, DNS)):
            break
        time.sleep(1)
    else:
        check(False, f"{name}: the probes did not recover within 60 s")
        return
    check(True, f"{name}: both probes succeed again")


recovered("before")
series = query(f"count_over_time(probe_success{JOB}[20s])")
check(len(series) == 1, f"V21: {len(series)} series, expected 1")
if series:
    labels, count = series[0]["metric"], float(series[0]["value"][1])
    check(labels.get("src") == "client" and labels.get("dst") == "checkout", f"V21: labels {labels}")
    check(count >= 16, f"V21: {count:.0f} samples in 20 s, at least 16")
codes, _ = phase("no fault")
check(codes and all(c == 200 for c in codes), "no fault: every probe gets 200")

for link, ifname in (("L3", "eth1"), ("L2", "eth0")):
    docker("exec", "pathlens-r1", "tc", "qdisc", "replace", "dev", ifname, "root", "netem", "delay", "200ms")
    try:
        time.sleep(FAULT_S)
        codes, _ = phase(f"200 ms delay on {link}")
        check(codes and all(c == 200 for c in codes), f"200 ms delay on {link}: slow, but every probe still gets 200")
        durations = samples("probe_duration_seconds", FAULT_S - SETTLE_S)
        check(durations and min(durations) >= 0.2, f"200 ms delay on {link}: every probe takes at least 200 ms")
    finally:
        docker("exec", "pathlens-r1", "sh", "/lab/apply-tbf.sh")
    recovered(f"no delay on {link}")

docker("stop", "database")
try:
    time.sleep(FAULT_S)
    codes, success = phase("database stopped")
    check(success and not any(success), "V22: database stopped, every probe fails")
    check(codes and all(500 <= c <= 599 for c in codes), "V22: database stopped, the status code is 5xx")
finally:
    docker("start", "database")
recovered("database started")

docker("exec", "pathlens-r1", "ip", "link", "set", "eth0", "down")
try:
    time.sleep(FAULT_S)
    codes, success = phase("L2 down")
    check(success and not any(success), "V22: L2 down, every probe fails")
    check(codes and all(c == 0 for c in codes), "V22: L2 down, the status code is 0 (no answer)")
finally:
    docker("exec", "pathlens-r1", "ip", "link", "set", "eth0", "up")
    docker("exec", "pathlens-r1", "sh", "/lab/apply-routes.sh")
    docker("exec", "pathlens-r2", "sh", "/lab/apply-routes.sh")
recovered("L2 up")

dns = query(f"count_over_time(probe_success{DNS}[20s])")
check(len(dns) == 1 and float(dns[0]["value"][1]) >= 16, f"V23: one DNS probe series, every second: {dns}")
print(f"no fault: DNS answer time {samples('probe_dns_duration_seconds', 5, DNS_REQUEST)} s, "
      f"probe_dns_lookup_time_seconds {samples('probe_dns_lookup_time_seconds', 5, DNS)} s")

docker("exec", "pathlens-dns", "tc", "qdisc", "replace", "dev", "eth0", "root", "netem", "delay", "300ms")
try:
    time.sleep(FAULT_S)
    codes, _ = phase("300 ms delay on dns")
    check(codes and all(c == 200 for c in codes), "300 ms delay on dns: slow, but every probe still gets 200")
    answers = samples("probe_dns_duration_seconds", FAULT_S - SETTLE_S, DNS_REQUEST)
    print(f"300 ms delay on dns: DNS answer time {min(answers, default=0):.3f} to {max(answers, default=0):.3f} s")
    check(answers and min(answers) >= 0.3, "V23: 300 ms delay on dns, every DNS answer takes at least 300 ms")
    durations = samples("probe_duration_seconds", FAULT_S - SETTLE_S)
    check(durations and min(durations) >= 0.3, "300 ms delay on dns: every checkout request takes at least 300 ms")
finally:
    docker("exec", "pathlens-dns", "sh", "/lab/apply-tbf.sh")
recovered("no delay on dns")

docker("stop", "dnsmasq")
try:
    time.sleep(FAULT_S)
    _, success = phase("dnsmasq stopped")
    dns_success = samples("probe_success", FAULT_S - SETTLE_S, DNS)
    l4 = samples("probe_success", FAULT_S - SETTLE_S, L4)
    check(success and not any(success), "dnsmasq stopped: checkout fails (NW-11 done when)")
    check(dns_success and not any(dns_success), "V23: dnsmasq stopped, every DNS probe fails")
    check(l4 and all(l4), "dnsmasq stopped: the ICMP probe of L4 stays up")
finally:
    docker("start", "dnsmasq")
recovered("dnsmasq started")

print(f"\n{len(failed)} failed" if failed else "\nThe HTTP uptime probe and the DNS probe work (V21 to V23).")
sys.exit(1 if failed else 0)
