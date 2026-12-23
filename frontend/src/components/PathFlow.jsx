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

const PACKET = 'absolute size-2.5 rounded-full bg-glow-cyan shadow-[0_0_12px_3px] shadow-glow-cyan/70'

// The path as a large chain: node, link, node … across the page, or from top to bottom when the panel
// is too narrow for all of it (@4xl: 896 px of panel, not of screen). Each link line takes the colour
// of its status, and a link with a problem glows and pulses. A small cyan dot travels along the
// chain: decoration that shows the direction of the calls, not a status.
export default function PathFlow({ path, linkById, nodeById = new Map() }) {
  const nodeIds = [path.from, ...path.hops.map((h) => h.to_node)]
  const links = path.hops.map((h) => linkById.get(h.link_id) ?? { id: h.link_id, status: 'unknown', reasons: [] })
  const nodes = nodeIds.map((id) => nodeById.get(id) ?? { id, status: 'unknown', reasons: [] })

  return (
    <div className="@container">
      <Verdict links={links} nodes={nodes} />
      <ol className="flex flex-col @4xl:flex-row @4xl:items-start">
        {nodes.map((node, i) => {
          const Icon = nodeIcon(node.id, node.type)
          const hop = path.hops[i]
          const link = links[i]
          const problem = link && PROBLEM.has(link.status)
          const delay = { animationDelay: `${i * 0.35}s` }
          return (
            <Fragment key={node.id}>
              <li className="flex shrink-0 items-center gap-4 @4xl:w-18 @4xl:flex-col @4xl:gap-2">
                <span
                  className={`grid size-14 shrink-0 place-items-center rounded-2xl border-2 bg-background/80 @4xl:size-16 ${
                    NODE_BORDER[node.status] ?? 'border-dashed border-status-unknown'
                  }`}
                  title={`${node.id}: ${node.status}`}
                >
                  <Icon className="size-7 text-accent-light" aria-hidden="true" />
                </span>
                <span className="font-mono text-sm font-medium">{node.id}</span>
              </li>
              {hop && (
                <li
                  className="flex min-w-0 items-center gap-4 @4xl:flex-1 @4xl:flex-col @4xl:gap-2 @4xl:px-1 @4xl:pt-[30px]"
                  aria-label={`Link ${hop.link_id}: ${link.status}`}
                >
                  {/* The line: down the middle of the 56 px icons, or across between them. */}
                  <span className="relative mx-[26px] block h-20 w-1 shrink-0 @4xl:mx-0 @4xl:h-1 @4xl:w-full">
                    {problem && (
                      <span
                        className={`absolute -inset-x-1.5 inset-y-0 animate-pulse rounded-full blur-sm @4xl:inset-x-0 @4xl:-inset-y-1.5 ${HALO[link.status]}`}
                      />
                    )}
                    <span
                      className={`absolute inset-0 rounded-full ${
                        LINE[link.status] ??
                        'border-l-2 border-dashed border-status-unknown @4xl:border-t-2 @4xl:border-l-0'
                      }`}
                    />
                    <span className={`${PACKET} path-packet-down -left-[3px] @4xl:hidden`} style={delay} />
                    <span className={`${PACKET} path-packet -top-[3px] hidden @4xl:block`} style={delay} />
                  </span>
                  <div className="flex min-w-0 flex-col items-start gap-1.5 @4xl:items-center @4xl:gap-2">
                    <span
                      className={`flex items-center gap-2 rounded-md border px-2.5 py-1 font-mono text-sm @4xl:mt-1 ${
                        problem ? `${LABEL_BORDER[link.status]} bg-background/80 font-semibold` : 'border-card bg-background/60'
                      }`}
                    >
                      {hop.link_id}
                      <StatusLabel status={link.status} />
                    </span>
                    {/* Wraps between the values, never inside one. */}
                    <span className="flex flex-wrap gap-x-2 font-mono text-xs text-muted @4xl:justify-center">
                      <span className="whitespace-nowrap">{hop.capacity_mbps} Mbps</span>
                      <span className="whitespace-nowrap">util {formatPct(link.util_pct_max)}</span>
                      <span className="whitespace-nowrap">loss {formatPct(link.loss_pct_max)}</span>
                    </span>
                  </div>
                </li>
              )}
            </Fragment>
          )
        })}
      </ol>
    </div>
  )
}
