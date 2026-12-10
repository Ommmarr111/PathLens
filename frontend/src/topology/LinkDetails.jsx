import { motion } from 'motion/react'
import { X } from 'lucide-react'
import Metric from '../components/Metric.jsx'
import { StatusLabel } from '../components/StatusDot.jsx'
import { formatBps, formatMs, formatPct, formatRate } from '../lib/format.js'

const Row = ({ label, children }) => (
  <div className="flex items-baseline justify-between gap-3 py-1 text-xs">
    <dt className="text-muted">{label}</dt>
    <dd className="text-right">{children}</dd>
  </div>
)

// Everything /api/links/metrics and /api/topology/health say about one link. Every value that is
// not `ok` is null with its status, shown as "—" + status.
export default function LinkDetails({ link, onClose, rateWindow, lossWindow }) {
  const m = link.metrics
  return (
    <motion.aside
      initial={{ opacity: 0, x: 24 }}
      animate={{ opacity: 1, x: 0 }}
      exit={{ opacity: 0, x: 24 }}
      transition={{ duration: 0.25, ease: [0.22, 1, 0.36, 1] }}
      className="glass glow-border rounded-xl border border-card/70 p-5"
      aria-label={`Link ${link.id}`}
    >
      <div className="mb-3 flex items-start justify-between gap-2">
        <div>
          <h3 className="font-mono text-lg font-semibold">{link.id}</h3>
          <p className="font-mono text-xs text-muted">
            {link.a} → {link.b}
          </p>
        </div>
        <button type="button" onClick={onClose} aria-label="Close link details" className="rounded-md p-1 text-muted hover:bg-card hover:text-text">
          <X className="size-4" aria-hidden="true" />
        </button>
      </div>

      <dl className="divide-y divide-card">
        <Row label="Status">
          <StatusLabel status={link.status} />
        </Row>
        <Row label="Reasons">{link.reasons.length ? link.reasons.join(', ') : '—'}</Row>
        <Row label="Capacity">
          <span className="font-mono">{link.capacity_mbps} Mbps</span>
        </Row>
        <Row label="Subnet">
          <span className="font-mono">{link.subnet}</span>
        </Row>
        <Row label="Util. max">
          <span className="font-mono">{formatPct(link.util_pct_max)}</span>
        </Row>
        <Row label={`Loss max (${lossWindow ?? 30} s)`}>
          <span className="font-mono">{formatPct(link.loss_pct_max)}</span>
        </Row>
      </dl>

      {m ? (
        <>
          <h4 className="mt-4 mb-1 text-xs font-semibold tracking-wide text-muted uppercase">
            Traffic at {m.measured_at} ({rateWindow ?? 5} s rate)
          </h4>
          <dl className="divide-y divide-card">
            {m.directions.map((d) => (
              <Row key={`${d.from_node}>${d.to_node}`} label={`${d.from_node} → ${d.to_node}`}>
                <Metric value={d.util_pct} status={d.status} format={formatPct} />{' '}
                <span className="text-muted">
                  (<Metric value={d.bps} status={d.status} format={formatBps} />)
                </span>
              </Row>
            ))}
          </dl>
          <h4 className="mt-4 mb-1 text-xs font-semibold tracking-wide text-muted uppercase">Probes (ICMP)</h4>
          <dl className="divide-y divide-card">
            {m.probes.map((p) => (
              <Row key={`${p.src_if}>${p.dst}`} label={`${p.src_if} → ${p.dst}`}>
                loss <Metric value={p.loss_pct} status={p.status} format={formatPct} /> · rtt{' '}
                <Metric value={p.latency_ms} status={p.status} format={formatMs} />
              </Row>
            ))}
          </dl>
          <dl className="mt-2">
            <Row label="Queue drops (qdisc)">
              <Metric value={m.qdisc_drops_per_s} status={m.qdisc_status} format={formatRate} />
            </Row>
          </dl>
        </>
      ) : (
        <p className="mt-4 text-xs text-muted">No link metrics for this link.</p>
      )}
    </motion.aside>
  )
}
