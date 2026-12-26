import { rolesOf } from './monitoring.js'

// Joins the topology with TopologyHealth and LinkMetricsSnapshot. A link or node that the health
// response does not list, or every one of them when health is null (request failed), is "unknown":
// no evidence, so never green. Colours come only from `status` (D-015), never from the numbers.

export const nodeOf = (interfaceId) => interfaceId.split(':')[0]

export function linkRows(topology, health, metrics) {
  if (!topology) return []
  const byId = new Map((health?.links ?? []).map((h) => [h.link_id, h]))
  const metricsById = new Map((metrics?.links ?? []).map((m) => [m.link_id, m]))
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
      metrics: metricsById.get(link.id) ?? null,
    }
  })
}

export function nodeRows(topology, health) {
  if (!topology) return []
  const byId = new Map((health?.nodes ?? []).map((h) => [h.node_id, h]))
  const roles = rolesOf(topology.monitoring)
  return topology.nodes.map((node) => ({
    ...node,
    role: roles[node.id],
    status: byId.get(node.id)?.status ?? 'unknown',
    reasons: byId.get(node.id)?.reasons ?? [],
  }))
}

export function countBy(rows, statuses) {
  return statuses.map((status) => ({ status, count: rows.filter((r) => r.status === status).length }))
}

export const LINK_STATUSES = ['ok', 'warning', 'critical', 'unknown']
export const NODE_STATUSES = ['reachable', 'unreachable', 'unknown']
