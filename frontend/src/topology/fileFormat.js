// The topology file, as the "Load a network" panel explains it. The back-end checks the file (D-091);
// lab/topology.yaml is a complete one.

export const MAX_FILE_BYTES = 1024 * 1024 // far more than the back-end accepts: such a file is not read at all

export const FILE_EXAMPLE = `version: 1
label: small-shop            # the name shown for the network

monitoring:                  # what PathLens watches; without it the network is only drawn
  service: shop              # one of the services below
  client: laptop             # the node its users sit on
  database: db               # optional
  # dns: ns                  # optional

nodes:
  - id: R1
    type: router             # router or host
    interfaces:
      - {id: "R1:eth0", ip: 10.0.1.1, link: L1}
      - {id: "R1:eth1", ip: 10.0.2.1, link: L2}
      - {id: "R1:eth2", ip: 10.0.3.1, link: L3}
  - id: laptop
    type: host
    interfaces:
      - {id: "laptop:eth0", ip: 10.0.1.10, link: L1}
  - id: web
    type: host
    services: [shop]         # the names used in the traces
    interfaces:
      - {id: "web:eth0", ip: 10.0.2.10, link: L2}
  - id: db
    type: host
    services: [orders-db]
    aliases: [db.local]      # optional: other names of the node
    interfaces:
      - {id: "db:eth0", ip: 10.0.3.10, link: L3}

links:                       # each link joins two interfaces; the ids are L1, L2, …
  - {id: L1, a: "R1:eth0", b: "laptop:eth0", capacity_mbps: 100, subnet: 10.0.1.0/24}
  - {id: L2, a: "R1:eth1", b: "web:eth0", capacity_mbps: 100, subnet: 10.0.2.0/24}
  - {id: L3, a: "R1:eth2", b: "db:eth0", capacity_mbps: 10, subnet: 10.0.3.0/24}
`
