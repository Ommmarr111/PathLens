// What PathLens watches in the loaded network: the `monitoring` part of GET /api/topology. It is null
// when the topology file names no service, and the database and the DNS server are optional.

const step = (from, to, carries) => (from && to && from !== to ? [{ from, to, carries }] : [])

// The paths whose traffic matters to the watched service: requests come from the client, the service
// calls its database, and looks up names through the DNS server.
export function monitoredPaths(monitoring) {
  if (!monitoring) return []
  const { service, service_node, client_node, database_node, dns_node } = monitoring
  return [
    ...step(client_node, service_node, `requests to ${service}`),
    ...step(service_node, database_node, 'database calls'),
    ...step(service_node, dns_node, 'name lookups'),
  ]
}

// The one path that the Overview and the map show: service -> database, or client -> service in a
// network without a database.
export function mainPath(monitoring) {
  const paths = monitoredPaths(monitoring)
  return paths.find((p) => p.carries === 'database calls') ?? paths[0] ?? null
}

// What a host is for the watched service, by node id (NodeTile picks the icon).
export function rolesOf(monitoring) {
  const { client_node, database_node, dns_node } = monitoring ?? {}
  return Object.fromEntries([[client_node, 'client'], [dns_node, 'dns'], [database_node, 'database']].filter(([id]) => id))
}
