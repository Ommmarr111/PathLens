import { Fragment } from 'react'
import { AlertTriangle, CheckCircle2, CircleHelp, Database, Globe, Laptop, Router, Server, ShoppingCart } from 'lucide-react'
import { formatPct } from '../lib/format.js'
import { StatusLabel } from './StatusDot.jsx'

const ICONS = { checkout: ShoppingCart, database: Database, client: Laptop, dns: Globe }
const nodeIcon = (id, type) => ICONS[id] ?? (type === 'router' ? Router : Server)

// Colours come only from `status` (D-015). Unknown, or a value we do not know, is dashed grey: never green.
const LINE = {
  ok: 'bg-status-ok/70',
  warning: 'bg-status-warning',
  critical: 'bg-status-critical',
}
const HALO = {
  warning: 'bg-status-warning/40',
  critical: 'bg-status-critical/50',
}
const LABEL_BORDER = {
  warning: 'border-status-warning/60',
  critical: 'border-status-critical/60',
}
const NODE_BORDER = {
  reachable: 'border-status-ok/50',
  unreachable: 'border-status-critical shadow-[0_0_28px_-4px] shadow-status-critical/80',
}
const PROBLEM = new Set(['warning', 'critical', 'unreachable'])
const words = (reason) => reason.replaceAll('_', ' ')

// What is wrong on the path, in one line: the first thing to read on the Overview.
function Verdict({ links, nodes }) {
  const problems = [...links.filter((l) => PROBLEM.has(l.status)), ...nodes.filter((n) => PROBLEM.has(n.status))]
  const unknown = [...links, ...nodes].filter((x) => !PROBLEM.has(x.status) && !['ok', 'reachable'].includes(x.status))

  if (problems.length) {
    const critical = problems.some((p) => p.status === 'critical' || p.status === 'unreachable')
    return (
      <div
        role="status"
        className={`mb-6 flex flex-wrap items-center gap-3 rounded-xl border px-4 py-3 ${
          critical ? 'border-status-critical/60 bg-status-critical/10' : 'border-status-warning/60 bg-status-warning/10'
        }`}
      >
        <AlertTriangle className={`size-6 shrink-0 ${critical ? 'text-status-critical' : 'text-status-warning'}`} aria-hidden="true" />
        <span className="text-lg font-semibold">
          {problems.length === 1 ? 'Problem on the path:' : `${problems.length} problems on the path:`}
        </span>
        {problems.map((p) => (
          <span key={p.id} className="inline-flex items-center gap-2 rounded-md border border-card bg-background/60 px-2.5 py-1 font-mono text-sm">
            {p.id}
            <StatusLabel status={p.status} />
            {p.reasons?.length > 0 && <span className="text-muted">{p.reasons.map(words).join(', ')}</span>}
          </span>
        ))}
      </div>
    )
  }
  if (unknown.length) {
    return (
      <div role="status" className="mb-6 flex flex-wrap items-center gap-3 rounded-xl border border-dashed border-status-unknown/60 px-4 py-3">
        <CircleHelp className="size-6 shrink-0 text-status-unknown" aria-hidden="true" />
        <span className="text-lg font-semibold">No evidence yet for {unknown.map((u) => u.id).join(', ')}</span>
      </div>
    )
  }
  return (
    <div role="status" className="mb-6 flex items-center gap-3 rounded-xl border border-status-ok/40 bg-status-ok/10 px-4 py-3">
      <CheckCircle2 className="size-6 shrink-0 text-status-ok" aria-hidden="true" />
      <span className="text-lg font-semibold">All {links.length} links on the path are healthy</span>
    </div>
  )
}

// The path as a large chain across the page: node — link — node … Each link line takes the colour of its
// status, and a link with a problem glows and pulses. A small cyan dot travels along the chain:
// decoration that shows the direction of the calls, not a status.
export default function PathFlow({ path, linkById, nodeById = new Map() }) {
  const nodeIds = [path.from, ...path.hops.map((h) => h.to_node)]
  const links = path.hops.map((h) => linkById.get(h.link_id) ?? { id: h.link_id, status: 'unknown', reasons: [] })
  const nodes = nodeIds.map((id) => nodeById.get(id) ?? { id, status: 'unknown', reasons: [] })

  return (
    <div>
      <Verdict links={links} nodes={nodes} />
      <div className="overflow-x-auto pb-2">
        <ol className="flex w-full min-w-max items-start">
          {nodes.map((node, i) => {
            const Icon = nodeIcon(node.id, node.type)
            const hop = path.hops[i]
            const link = links[i]
            const problem = link && PROBLEM.has(link.status)
            return (
              <Fragment key={node.id}>
                <li className="flex w-20 shrink-0 flex-col items-center gap-2">
                  <span
                    className={`grid size-16 place-items-center rounded-2xl border-2 bg-background/80 ${
                      NODE_BORDER[node.status] ?? 'border-dashed border-status-unknown'
                    }`}
                    title={`${node.id}: ${node.status}`}
                  >
                    <Icon className="size-7 text-accent-light" aria-hidden="true" />
                  </span>
                  <span className="font-mono text-sm font-medium">{node.id}</span>
                </li>
                {hop && (
                  <li className="flex min-w-32 flex-1 flex-col items-center gap-2 px-1 pt-[30px]" aria-label={`Link ${hop.link_id}: ${link.status}`}>
                    <span className="relative block h-1 w-full">
                      {problem && <span className={`absolute -inset-y-1.5 inset-x-0 animate-pulse rounded-full blur-sm ${HALO[link.status]}`} />}
                      <span
                        className={`absolute inset-0 rounded-full ${LINE[link.status] ?? 'border-t-2 border-dashed border-status-unknown'}`}
                      />
                      <span
                        className="path-packet absolute -top-[3px] size-2.5 rounded-full bg-glow-cyan shadow-[0_0_12px_3px] shadow-glow-cyan/70"
                        style={{ animationDelay: `${i * 0.35}s` }}
                      />
                    </span>
                    <span
                      className={`mt-1 flex items-center gap-2 rounded-md border px-2.5 py-1 font-mono text-sm ${
                        problem ? `${LABEL_BORDER[link.status]} bg-background/80 font-semibold` : 'border-card bg-background/60'
                      }`}
                    >
                      {hop.link_id}
                      <StatusLabel status={link.status} />
                    </span>
                    <span className="text-center font-mono text-xs text-muted">
                      {hop.capacity_mbps} Mbps · util {formatPct(link.util_pct_max)} · loss {formatPct(link.loss_pct_max)}
                    </span>
                  </li>
                )}
              </Fragment>
            )
          })}
        </ol>
      </div>
    </div>
  )
}
