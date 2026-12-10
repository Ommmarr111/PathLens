import { ApiError } from '../api/http.js'
import { useHealth } from '../api/useHealth.js'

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

export default function HealthPills() {
  const pills = pillsFrom(useHealth())
  return (
    <ul id="tour-health" className="flex flex-wrap gap-2" aria-label="Dependency status">
      {pills.map(({ label, status }) => {
        const style = STYLES[status] ?? UNKNOWN
        const statusText = STYLES[status] ? status : 'unknown'
        return (
          <li
            key={label.split(' · ')[0]}
            title={`${label}: ${statusText}`}
            className={`flex items-center gap-1.5 rounded-full border px-2.5 py-0.5 text-xs ${style.border}`}
          >
            <span className={`size-2 rounded-full ${style.dot}`} aria-hidden="true" />
            {label}
            <span className="sr-only">: {statusText}</span>
          </li>
        )
      })}
    </ul>
  )
}
