import { Fragment } from 'react'
import { Database, Globe, Laptop, Router, Server, ShoppingCart } from 'lucide-react'
import { formatPct } from '../lib/format.js'
import { StatusLabel } from './StatusDot.jsx'

const ICONS = { checkout: ShoppingCart, database: Database, client: Laptop, dns: Globe }
const nodeIcon = (id, type) => ICONS[id] ?? (type === 'router' ? Router : Server)

// The path as a chain: node — link — node … Each link shows its status (from /api/topology/health)
// and its utilisation max. A small accent dot travels along the chain: decoration that shows the
// direction of the calls, not a status.
export default function PathFlow({ path, linkById, typeById = {} }) {
  const nodes = [path.from, ...path.hops.map((h) => h.to_node)]
  return (
    <div className="relative overflow-x-auto pb-2">
      <ol className="relative flex min-w-max items-center gap-0">
        {nodes.map((node, i) => {
          const Icon = nodeIcon(node, typeById[node])
          const hop = path.hops[i]
          const link = hop && linkById.get(hop.link_id)
          return (
            <Fragment key={node}>
              <li className="flex flex-col items-center gap-1.5">
                <span className="grid size-11 place-items-center rounded-xl border border-strong bg-background/70 shadow-[0_0_24px_-6px] shadow-glow-indigo/60">
                  <Icon className="size-5 text-accent-light" aria-hidden="true" />
                </span>
                <span className="font-mono text-xs">{node}</span>
              </li>
              {hop && (
                <li className="relative mx-1 flex w-36 flex-col items-center gap-1 pb-5" aria-label={`Link ${hop.link_id}`}>
                  <span className="relative h-px w-full bg-gradient-to-r from-strong via-accent/70 to-strong">
                    <span className="path-packet absolute -top-[3px] size-[7px] rounded-full bg-glow-cyan shadow-[0_0_10px_2px] shadow-glow-cyan/70" style={{ animationDelay: `${i * 0.35}s` }} />
                  </span>
                  <span className="flex items-center gap-2 rounded-md border border-card bg-background/60 px-2 py-0.5 font-mono text-[11px]">
                    {hop.link_id}
                    <StatusLabel status={link?.status} />
                  </span>
                  <span className="font-mono text-[10px] text-muted">
                    {hop.capacity_mbps} Mbps · max {formatPct(link?.util_pct_max)}
                  </span>
                </li>
              )}
            </Fragment>
          )
        })}
      </ol>
    </div>
  )
}
