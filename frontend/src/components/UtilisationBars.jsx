import { Bar, BarChart, ReferenceLine, ResponsiveContainer, XAxis, YAxis } from 'recharts'
import { prefersReducedMotion } from '../lib/background.js'
import { formatBps, formatPct } from '../lib/format.js'
import Metric from './Metric.jsx'
import { StatusLabel } from './StatusDot.jsx'

// One bar from 0 to 100 % on a track, drawn with Recharts. The number is next to it as text, so the
// drawing is hidden from screen readers and takes no keyboard focus.
function UtilBar({ pct }) {
  return (
    <span aria-hidden="true" className="block h-2 overflow-hidden rounded-full bg-card">
      <ResponsiveContainer width="100%" height={8}>
        <BarChart data={[{ pct: Math.min(100, pct ?? 0) }]} layout="vertical" margin={{ top: 0, right: 0, bottom: 0, left: 0 }} barCategoryGap={0} accessibilityLayer={false}>
          <defs>
            <linearGradient id="util-bar">
              <stop offset="0%" stopColor="var(--color-glow-cyan)" />
              <stop offset="100%" stopColor="var(--color-accent)" />
            </linearGradient>
          </defs>
          <XAxis type="number" domain={[0, 100]} hide />
          <YAxis type="category" hide />
          <Bar dataKey="pct" fill="url(#util-bar)" radius={4} isAnimationActive={!prefersReducedMotion()} animationDuration={800} />
          <ReferenceLine x={80} stroke="var(--color-text)" strokeOpacity={0.3} />
          <ReferenceLine x={95} stroke="var(--color-text)" strokeOpacity={0.5} />
        </BarChart>
      </ResponsiveContainer>
    </span>
  )
}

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
                <UtilBar pct={d.util_pct} />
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
