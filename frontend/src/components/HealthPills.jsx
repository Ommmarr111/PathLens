import { ApiError } from '../api/http.js'

// ComponentStatus in the contract is ok | unavailable. Anything else (loading, failed request,
// a value we do not know) is unknown: grey and dashed, never green. No colour transitions.
const STYLES = {
  ok: { dot: 'bg-status-ok', border: 'border-status-ok' },
  unavailable: { dot: 'bg-status-critical', border: 'border-status-critical' },
}
const UNKNOWN = { dot: 'bg-status-unknown', border: 'border-dashed border-status-unknown' }

function pillsFrom({ health, error }) {
  const c = health?.components
  // A 503 platform_db_unavailable tells us the platform DB is down; the others stay unknown.
  const dbDown = error instanceof ApiError && error.problem?.code === 'platform_db_unavailable'
  return [
    { label: 'Platform DB', status: c?.platform_db ?? (dbDown ? 'unavailable' : null) },
    { label: 'Prometheus', status: c?.prometheus ?? null },
    { label: 'Tempo', status: c?.tempo ?? null },
    { label: `Server time · ${c?.server_time_source.active ?? '—'}`, status: c?.server_time_source.status ?? null },
  ]
}

// `state` is what useHealth() returns. `compact` shows only the dots (the narrow top bar, where the
// labelled pills are in the menu).
export default function HealthPills({ state, compact = false, id, className = '' }) {
  return (
    <ul
      id={id}
      className={`flex items-center ${compact ? 'gap-1.5 rounded-full border border-strong px-2.5 py-2' : 'flex-wrap gap-2'} ${className}`}
      aria-label="Dependency status"
    >
      {pillsFrom(state).map(({ label, status }) => {
        const style = STYLES[status] ?? UNKNOWN
        const statusText = STYLES[status] ? status : 'unknown'
        return (
          <li
            key={label.split(' · ')[0]}
            title={`${label}: ${statusText}`}
            className={compact ? 'flex' : `flex items-center gap-1.5 rounded-full border px-2.5 py-0.5 text-xs ${style.border}`}
          >
            <span className={`size-2 rounded-full ${style.dot}`} aria-hidden="true" />
            <span className={compact ? 'sr-only' : ''}>{label}</span>
            <span className="sr-only">: {statusText}</span>
          </li>
        )
      })}
    </ul>
  )
}
