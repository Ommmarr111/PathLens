// Impact view (FE-15, addition A3): which monitored paths and services cross a suspected link or
// node. The hops come from GET /api/paths; nothing here is guessed from the drawing.

// What the checkout service depends on in topology v6: requests come from client, every request
// calls the database, and the database's name is looked up through dns (D-064).
export const MONITORED_PATHS = [
  { from: 'client', to: 'checkout', carries: 'requests to checkout' },
  { from: 'checkout', to: 'database', carries: 'database calls' },
  { from: 'checkout', to: 'dns', carries: 'name lookups' },
]

const nodesOf = (path) => [path.from, ...path.hops.map((h) => h.to_node)]
const crosses = (path, kind, id) => (kind === 'link' ? path.links.includes(id) : nodesOf(path).includes(id))

// `suspect` is { kind: 'link' | 'node', id }. Returns { paths, links, services }: every monitored
// path with `affected`, the links of the affected ones, and the services at their ends.
export function impactOf(suspect, paths, topology) {
  const rows = paths.map((path, i) => ({ ...path, carries: MONITORED_PATHS[i].carries, affected: crosses(path, suspect.kind, suspect.id) }))
  const affected = rows.filter((p) => p.affected)
  const ends = new Set(affected.flatMap((p) => [p.from, p.to]))
  return {
    paths: rows,
    links: [...new Set(affected.flatMap((p) => p.links))],
    services: (topology?.nodes ?? []).filter((n) => ends.has(n.id)).flatMap((n) => n.services),
  }
}

// The bundle's health values in the shape of GET /api/topology/health: the map of an incident shows
// the health when the evidence was collected, not the health now.
export function healthFromBundle(bundle) {
  if (!bundle?.links || !bundle?.nodes) return null
  return {
    links: bundle.links.map((l) => ({ link_id: l.link_id, ...l.health })),
    nodes: bundle.nodes.map((n) => ({ node_id: n.node_id, ...n.reachability })),
  }
}

