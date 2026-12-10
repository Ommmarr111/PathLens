import { motion } from 'motion/react'
import { formatBps, formatPct } from '../lib/format.js'
import Metric from './Metric.jsx'
import { StatusLabel } from './StatusDot.jsx'

// Utilisation per direction for the given link rows (lib/health.js, with `metrics` from
// /api/links/metrics). The bar is the accent colour: the link's status is the label next to it,
// from /api/topology/health. Marks at 80 % (warning) and 95 % (critical), Technical Baseline §4.3.
export default function UtilisationBars({ links }) {
  return (
    <ul className="grid gap-x-10 gap-y-5 md:grid-cols-2">
      {links.map((link) => (
        <li key={link.id}>
          <div className="mb-1.5 flex items-center justify-between gap-2 text-xs">
            <span className="font-mono font-medium">
              {link.id} <span className="text-muted">· {link.capacity_mbps} Mbps</span>
            </span>
            <StatusLabel status={link.status} />
          </div>
          {link.metrics ? (
            link.metrics.directions.map((d) => (
              <div key={`${d.from_node}>${d.to_node}`} className="mb-1.5 grid grid-cols-[6.5rem_1fr_6rem] items-center gap-2 text-[11px]">
                <span className="truncate font-mono text-muted">
                  {d.from_node} → {d.to_node}
                </span>
                <span className="relative h-2 overflow-hidden rounded-full bg-card">
                  <motion.span
                    className="absolute inset-y-0 left-0 rounded-full bg-gradient-to-r from-glow-cyan to-accent"
                    initial={{ width: 0 }}
                    animate={{ width: `${Math.min(100, d.util_pct ?? 0)}%` }}
                    transition={{ duration: 0.8, ease: [0.22, 1, 0.36, 1] }}
                  />
                  <span className="absolute inset-y-0 left-[80%] w-px bg-text/30" title="80 %: warning" />
                  <span className="absolute inset-y-0 left-[95%] w-px bg-text/50" title="95 %: critical" />
                </span>
                <span className="text-right" title={d.bps === null ? undefined : formatBps(d.bps)}>
                  <Metric value={d.util_pct} status={d.status} format={formatPct} />
                </span>
              </div>
            ))
          ) : (
            <p className="text-[11px] text-muted">No link metrics.</p>
          )}
        </li>
      ))}
    </ul>
  )
}
