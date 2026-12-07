// Joins the topology with TopologyHealth. A link or node that the health response does not list
// is "unknown": no evidence, so never green.

const nodeOf = (interfaceId) => interfaceId.split(':')[0]

export function linkRows(topology, health) {
  const byId = new Map(health.links.map((h) => [h.link_id, h]))
  return topology.links.map((link) => {
    const h = byId.get(link.id)
    return {
      ...link,
      from: nodeOf(link.a),
      to: nodeOf(link.b),
      status: h?.status ?? 'unknown',
      util_pct_max: h?.util_pct_max ?? null,
      loss_pct_max: h?.loss_pct_max ?? null,
      reasons: h?.reasons ?? [],
    }
  })
}

export function nodeRows(topology, health) {
  const byId = new Map(health.nodes.map((h) => [h.node_id, h]))
  return topology.nodes.map((node) => ({
    ...node,
    status: byId.get(node.id)?.status ?? 'unknown',
    reasons: byId.get(node.id)?.reasons ?? [],
  }))
}

export function countBy(rows, statuses) {
  return statuses.map((status) => ({ status, count: rows.filter((r) => r.status === status).length }))
}
