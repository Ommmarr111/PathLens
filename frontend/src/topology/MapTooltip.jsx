import { StatusLabel } from '../components/StatusDot.jsx'
import { formatCapacity, formatPct } from '../lib/format.js'

const WIDTH = 240
const MAX_INTERFACES = 6

const Row = ({ label, children }) => (
  <div className="flex justify-between gap-3">
    <dt className="text-muted">{label}</dt>
    <dd className="min-w-0 text-right font-mono break-words">{children}</dd>
  </div>
)

const words = (reasons) => reasons.map((r) => r.replaceAll('_', ' ')).join(', ')

// The facts of the node or link under the pointer. `at` is a point in the map's box (`size`), and
// `gap` the distance to keep from it.
export default function MapTooltip({ node, link, at, gap, size }) {
  const below = at.y < size.height / 2
  return (
    <div
      role="tooltip"
      style={{
        width: WIDTH,
        left: Math.max(8, Math.min(at.x - WIDTH / 2, size.width - WIDTH - 8)),
        ...(below ? { top: at.y + gap } : { bottom: size.height - at.y + gap }),
      }}
      className="pointer-events-none absolute z-20 rounded-lg border border-strong bg-surface/95 p-3 text-xs shadow-xl shadow-black/40"
    >
      <p className="mb-1.5 flex items-center justify-between gap-3">
        <span className="min-w-0 font-mono text-sm font-semibold break-words">{(node ?? link).id}</span>
        <StatusLabel status={(node ?? link).status} />
      </p>
      <dl className="space-y-1">
        {node && (
          <>
            <Row label="Type">{node.type}</Row>
            {node.services.length > 0 && <Row label="Services">{node.services.join(', ')}</Row>}
            {node.interfaces.slice(0, MAX_INTERFACES).map((i) => (
              <Row key={i.id} label={`${i.ifname} (${i.link_id})`}>
                {i.ip}
              </Row>
            ))}
            {node.interfaces.length > MAX_INTERFACES && <p className="text-muted">and {node.interfaces.length - MAX_INTERFACES} more</p>}
          </>
        )}
        {link && (
          <>
            <Row label="Ends">
              {link.from} ↔ {link.to}
            </Row>
            <Row label="Capacity">{formatCapacity(link.capacity_mbps)}</Row>
            <Row label="Util. max">{formatPct(link.util_pct_max)}</Row>
            <Row label="Loss max">{formatPct(link.loss_pct_max)}</Row>
          </>
        )}
        {(node ?? link).reasons.length > 0 && <Row label="Reasons">{words((node ?? link).reasons)}</Row>}
      </dl>
    </div>
  )
}
