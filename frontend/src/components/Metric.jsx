import { isMissing, MISSING } from '../lib/format.js'

// One metric value from the API with its ValueStatus (ok | no_data | stale | upstream_error |
// not_available). A value that is not `ok` comes back as null (D-023): it shows "—" and the reason,
// never 0.
export default function Metric({ value, status = 'ok', format }) {
  if (isMissing(value)) {
    return (
      <span className="font-mono text-muted" title={`No value: ${status}`}>
        {MISSING} <span className="font-sans text-[11px] italic">{status === 'ok' ? '' : status}</span>
      </span>
    )
  }
  return <span className="font-mono">{format(value)}</span>
}
