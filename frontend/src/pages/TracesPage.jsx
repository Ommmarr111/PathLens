import Panel from '../components/Panel.jsx'
import SampleDataNote from '../components/SampleDataNote.jsx'
import TraceTable from '../components/TraceTable.jsx'
import { traceRecords } from '../fake/examples.js'

export default function TracesPage() {
  const { records, skipped, truncated } = traceRecords
  return (
    <>
      <SampleDataNote />
      <Panel title="Trace records (checkout → database calls)">
        <TraceTable records={records} />
        <p className="mt-3 text-xs text-muted">
          Skipped: <span className="font-mono">{skipped.invalid_span}</span> invalid span,{' '}
          <span className="font-mono">{skipped.unresolved_peer}</span> unresolved peer.
          {truncated && ' The list is truncated: narrow the time range to see all records.'}
        </p>
      </Panel>
    </>
  )
}
