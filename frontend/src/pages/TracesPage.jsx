import { ScrollText } from 'lucide-react'
import { useTraceRecords } from '../api/live.js'
import { ServerMsStatus } from '../api/client.generated.js'
import AnimatedNumber from '../components/AnimatedNumber.jsx'
import ErrorNote from '../components/ErrorNote.jsx'
import LiveBadge from '../components/LiveBadge.jsx'
import Panel from '../components/Panel.jsx'
import ServerMsBadge from '../components/ServerMsBadge.jsx'
import Stagger from '../components/Stagger.jsx'
import TraceTable from '../components/TraceTable.jsx'

// What each server_ms_status means (contract ServerMsStatus; D-027 for C, the estimate).
const MEANING = {
  measured: 'Server time from the database log.',
  estimated: 'Server time estimated from the network probes; outside DB is not set.',
  unmatched: 'No database log entry matched this call.',
  ambiguous: 'More than one database log entry matched.',
  out_of_bounds: 'Client time is not above the path round trip, so no server time can be derived (normal on an idle lab).',
  source_unavailable: 'No probe or log data to compute the server time.',
}

export default function TracesPage() {
  const traces = useTraceRecords(100)
  const records = traces.data?.records ?? []
  const counts = ServerMsStatus.map((status) => ({ status, count: records.filter((r) => r.server_ms_status === status).length }))

  return (
    <Stagger className="space-y-5">
      <Panel title="Server time status (last 15 minutes)" id="tour-trace-status">
        <ul className="grid gap-3 sm:grid-cols-2 xl:grid-cols-3">
          {counts.map(({ status, count }) => (
            <li key={status} className="rounded-lg border border-card bg-background/50 p-3">
              <div className="flex items-center justify-between gap-2">
                <ServerMsBadge status={status} />
                <AnimatedNumber value={traces.data ? count : null} className="font-mono text-2xl font-semibold" />
              </div>
              <p className="mt-2 text-xs text-muted">{MEANING[status]}</p>
            </li>
          ))}
        </ul>
      </Panel>

      <Panel
        title="Trace records (checkout → database calls)"
        icon={ScrollText}
        action={<LiveBadge live={false} updatedAt={traces.updatedAt} loading={traces.loading} onRefresh={traces.refresh} />}
      >
        <ErrorNote error={traces.error} />
        {traces.data && (
          <>
            <TraceTable records={records} />
            <p className="mt-3 text-xs text-muted">
              Newest {records.length} records of the last 15 minutes. Skipped:{' '}
              <span className="font-mono">{traces.data.skipped.invalid_span}</span> invalid span,{' '}
              <span className="font-mono">{traces.data.skipped.unresolved_peer}</span> unresolved peer.
              {traces.data.truncated && ' More records exist than shown (the list is truncated).'}
            </p>
          </>
        )}
      </Panel>
    </Stagger>
  )
}
