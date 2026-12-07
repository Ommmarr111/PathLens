import { formatMs, formatTimeUtc } from '../lib/format.js'
import ServerMsBadge from './ServerMsBadge.jsx'

// TraceRecord rows. server_ms is null unless measured or estimated: it shows "—" with its status.
// outside_db_ms is derived (client_ms − server_ms), not a direct network measurement.
export default function TraceTable({ records }) {
  if (records.length === 0) return <p className="text-sm text-muted">No trace records in this range.</p>
  return (
    <div className="overflow-x-auto">
      <table className="w-full text-left text-sm">
        <thead className="text-xs text-muted">
          <tr className="border-b border-card">
            <th className="py-2 pr-4 font-medium">Start</th>
            <th className="py-2 pr-4 font-medium">Trace ID</th>
            <th className="py-2 pr-4 font-medium">Call</th>
            <th className="py-2 pr-4 text-right font-medium">Client</th>
            <th className="py-2 pr-4 text-right font-medium">Server</th>
            <th className="py-2 pr-4 font-medium">Server source</th>
            <th className="py-2 text-right font-medium" title="Derived: client − server. Not a direct network measurement.">
              Outside DB
            </th>
          </tr>
        </thead>
        <tbody className="font-mono text-xs">
          {records.map((r) => (
            <tr key={r.span_id} className="border-b border-card last:border-0">
              <td className="py-2 pr-4 whitespace-nowrap">{formatTimeUtc(r.start_time)}</td>
              <td className="py-2 pr-4" title={r.trace_id}>
                {r.trace_id.slice(0, 12)}…
              </td>
              <td className="py-2 pr-4 whitespace-nowrap">
                {r.from} → {r.to}
              </td>
              <td className="py-2 pr-4 text-right whitespace-nowrap">{formatMs(r.client_ms)}</td>
              <td className="py-2 pr-4 text-right whitespace-nowrap">{formatMs(r.server_ms)}</td>
              <td className="py-2 pr-4 font-sans whitespace-nowrap">
                <ServerMsBadge status={r.server_ms_status} /> <span className="text-muted">{r.server_ms_source}</span>
              </td>
              <td className="py-2 text-right whitespace-nowrap">{formatMs(r.outside_db_ms)}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}
