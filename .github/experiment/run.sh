#!/bin/bash
set -u
ping_all() {
  for pair in "checkout 10.0.6.10" "client 10.0.5.10" "database 10.0.7.10" "dns 10.0.6.10"; do
    set -- $pair
    if docker exec "pathlens-$1" ping -c 2 -W 2 "$2" >/dev/null; then echo "  ok   $1 -> $2"; else echo "  FAIL $1 -> $2"; fi
  done
}
echo "== Firewall: with the DOCKER-USER rule"
ping_all
echo "== Firewall: rule removed"
sudo iptables -D DOCKER-USER -s 10.0.0.0/21 -d 10.0.0.0/21 -j ACCEPT && sudo iptables -S DOCKER-USER
ping_all
echo "== Firewall: DOCKER internal-network rules that would drop it"
sudo iptables-save | grep -E 'topology|10\.0\.[2-7]\.0/24|DOCKER-ISOLATION|DOCKER-INTERNAL' | head -40
echo "== Firewall: rule back"
sudo iptables -I DOCKER-USER 1 -s 10.0.0.0/21 -d 10.0.0.0/21 -j ACCEPT
ping_all

# Throughput over a path: server on $2, client on $1, 10 s, received Mbit/s.
tp() {
  docker exec -d "pathlens-$2" iperf3 -s -1 -p 5201 >/dev/null; sleep 1
  docker exec "pathlens-$1" iperf3 -c "$3" -p 5201 -t 8 -J 2>/dev/null |
    python3 -c 'import sys,json;d=json.load(sys.stdin);e=d["end"];print("%.2f Mbit/s, retransmits %s" % (e["sum_received"]["bits_per_second"]/1e6, e["sum_sent"].get("retransmits")))'
}
setb() { # node dev mbit burst
  docker exec "pathlens-$1" tc qdisc replace dev "$2" root tbf rate "${3}mbit" burst "$4" latency 50ms
}
echo "== Burst, 10 Mbit link L2 (client -> checkout over L7, L2, L5; L2 egress R1:eth0)"
for b in 10kbit 20kbit 32kbit 40kbit 80kbit 160kbit 1mbit; do
  setb r1 eth0 10 $b; setb r2 eth0 10 $b
  echo -n "  burst $b: "; tp client checkout 10.0.5.10
done
echo "== Burst, 100 Mbit links (client -> dns over L7, L4, both 100)"
for b in 100kbit 200kbit 400kbit 800kbit 1600kbit 4mbit; do
  for x in "r1 eth3" "client eth0" "r1 eth2" "dns eth0"; do set -- $x; setb $1 $2 100 $b; done
  echo -n "  burst $b: "; tp client dns 10.0.4.10
done
echo "== Unshaped reference (client -> dns, tbf removed on L7, L4)"
for x in "r1 eth3" "client eth0" "r1 eth2" "dns eth0"; do set -- $x; docker exec "pathlens-$1" tc qdisc del dev "$2" root; done
echo -n "  none: "; tp client dns 10.0.4.10
echo "== Microburst visibility on L2 (1.5 s UDP burst at 30 Mbit/s), drops per burst setting"
for b in 32kbit 40kbit 160kbit 1mbit; do
  setb r1 eth0 10 $b
  before=$(docker exec pathlens-r1 tc -s qdisc show dev eth0 | awk '/dropped/{print $7}' | tr -d ,)
  docker exec -d pathlens-checkout iperf3 -s -1 -p 5202 >/dev/null; sleep 1
  docker exec pathlens-client iperf3 -c 10.0.5.10 -p 5202 -u -b 30M -t 1.5 >/dev/null 2>&1
  after=$(docker exec pathlens-r1 tc -s qdisc show dev eth0 | awk '/dropped/{print $7}' | tr -d ,)
  echo "  burst $b: drops during burst = $((after - before))"
done
