import { useState } from 'react'
import { Link, useParams } from 'react-router'
import { ArrowLeft, Bot, FileSearch, History, ListChecks, Map as MapIcon, Siren } from 'lucide-react'
import { useAnalyses, useEvidence, useIncident } from '../api/live.js'
import { AdminOnly } from '../auth/guards.jsx'
import ErrorNote from '../components/ErrorNote.jsx'
import LiveBadge from '../components/LiveBadge.jsx'
import Panel from '../components/Panel.jsx'
import Stagger from '../components/Stagger.jsx'
import AnalysisCard from '../incidents/AnalysisCard.jsx'
import ImpactView from '../incidents/ImpactView.jsx'
import { IncidentStatusLabel } from '../incidents/labels.jsx'
import RunAnalysisButton from '../incidents/RunAnalysisButton.jsx'
import { formatConfidence, formatDateTimeUtc, formatDuration, formatMs } from '../lib/format.js'

const ANALYZERS = [
  { kind: 'rules', title: 'Rule engine', icon: ListChecks, none: 'The rule engine has not answered yet.' },
  { kind: 'ai', title: 'AI analysis', icon: Bot, none: 'No AI answer is stored for this incident.' },
]

const Fact = ({ label, children }) => (
  <div>
    <dt className="text-xs text-muted">{label}</dt>
    <dd className="mt-0.5 text-sm">{children}</dd>
  </div>
)

const BackLink = () => (
  <Link to="/incidents" className="inline-flex items-center gap-1 text-sm text-accent-light hover:underline">
    <ArrowLeft className="size-3.5" aria-hidden="true" /> All incidents
  </Link>
)

// FE-11, FE-14 and FE-15: one incident, what each analyzer answers, the evidence behind each
// suspect, and what the suspect affects.
export default function IncidentPage() {
  const { incidentId } = useParams()
  const incident = useIncident(incidentId)
  const data = incident.data
  const latest = data?.latest_analyses
  const evidence = useEvidence(incidentId, data?.evidence_ready ?? false)
  const answers = useAnalyses(incidentId, latest ? `${latest.rules?.analysis_id}|${latest.ai?.analysis_id}` : null)
  const [picked, setPicked] = useState(null)

  if (!data) {
    return (
      <div className="space-y-4">
        <BackLink />
        <ErrorNote error={incident.error} />
        {!incident.error && <p className="text-sm text-muted">Loading the incident…</p>}
      </div>
    )
  }

  // Until the user picks a suspect, the map shows the first one of the rules (or else of the AI).
  const first = [latest.rules, latest.ai].find((a) => a?.valid && a.result?.suspects?.length)?.result.suspects[0]
  const suspect = picked ?? first ?? null
  const quality = evidence.data?.data_quality
  const history = answers.data?.analyses ?? []

  return (
    <Stagger className="space-y-5">
      <BackLink />
      <ErrorNote error={incident.error} prefix="Could not refresh:" />

      <Panel title={data.incident_id} icon={Siren} action={<LiveBadge updatedAt={incident.updatedAt} loading={incident.loading} />}>
        <p className="mb-5 text-xl font-semibold">
          {data.affected_service}: {data.symptom.kind}
          <span className="mt-1 block text-sm font-normal text-muted">{data.symptom.description}</span>
        </p>
        <dl className="grid grid-cols-2 gap-4 md:grid-cols-5">
          <Fact label="Status">
            <IncidentStatusLabel status={data.status} />
          </Fact>
          <Fact label="Opened">{formatDateTimeUtc(data.opened_at)}</Fact>
          <Fact label="Resolved">{data.resolved_at ? formatDateTimeUtc(data.resolved_at) : 'not yet'}</Fact>
          <Fact label="Duration">
            {data.duration_s === null && incident.updatedAt
              ? `${formatDuration(Math.max(0, Math.round((incident.updatedAt - new Date(data.opened_at)) / 1000)))} so far`
              : formatDuration(data.duration_s)}
          </Fact>
          <Fact label="Detector">
            {data.detector.name} {data.detector.version}
          </Fact>
        </dl>
        {!data.evidence_ready && (
          <p role="status" className="mt-5 rounded-lg border border-dashed border-strong px-4 py-3 text-sm text-muted">
            The evidence is still being collected. The analyses start right after it, about a minute after the incident opened.
          </p>
        )}
      </Panel>

      <ErrorNote error={evidence.error} prefix="Evidence:" />
      <div className="grid items-start gap-5 xl:grid-cols-2">
        {ANALYZERS.map(({ kind, title, icon, none }) => (
          <Panel
            key={kind}
            title={title}
            icon={icon}
            action={
              <AdminOnly>
                <RunAnalysisButton incidentId={incidentId} analyzer={kind} again={Boolean(latest[kind])} disabled={!data.evidence_ready} onDone={incident.refresh} />
              </AdminOnly>
            }
          >
            {latest[kind] ? (
              <AnalysisCard analysis={latest[kind]} bundle={evidence.data} impact={suspect} onSelect={setPicked} />
            ) : (
              <p className="text-sm text-muted">{none}</p>
            )}
          </Panel>
        ))}
      </div>

      <Panel title={suspect ? `Impact of ${suspect.id}` : 'Impact'} icon={MapIcon}>
        {suspect ? <ImpactView suspect={suspect} bundle={evidence.data} /> : <p className="text-sm text-muted">No suspect to show yet.</p>}
      </Panel>

      <div className="grid items-start gap-5 xl:grid-cols-2">
        <Panel title="Every stored answer" icon={History}>
          <ErrorNote error={answers.error} />
          {answers.data && history.length === 0 && <p className="text-sm text-muted">No answers yet.</p>}
          {history.length > 0 && (
            <div className="overflow-x-auto">
              <table className="w-full text-left text-sm">
                <thead className="text-xs text-muted">
                  <tr className="border-b border-card">
                    <th className="py-2 pr-4 font-medium">Stored</th>
                    <th className="py-2 pr-4 font-medium">Analyzer</th>
                    <th className="py-2 pr-4 font-medium">First suspect</th>
                    <th className="py-2 text-right font-medium">Took</th>
                  </tr>
                </thead>
                <tbody>
                  {history.map((a) => {
                    const top = a.valid ? a.result?.suspects?.[0] : null
                    return (
                      <tr key={a.analysis_id} className="border-b border-card last:border-0">
                        <td className="py-2 pr-4 font-mono text-xs whitespace-nowrap">{formatDateTimeUtc(a.stored_at)}</td>
                        <td className="py-2 pr-4">{a.analyzer_kind}</td>
                        <td className="py-2 pr-4">
                          {top ? `${top.id} (${formatConfidence(top.confidence)})` : a.valid ? 'not enough evidence' : 'invalid answer'}
                        </td>
                        <td className="py-2 text-right font-mono text-xs whitespace-nowrap">{a.valid ? formatMs(a.result?.duration_ms) : '—'}</td>
                      </tr>
                    )
                  })}
                </tbody>
              </table>
            </div>
          )}
        </Panel>

        <Panel title="Evidence quality" icon={FileSearch}>
          {quality ? (
            <>
              <p className="text-sm">
                {quality.missing.length ? `${quality.missing.length} values were missing when the evidence was collected.` : 'No values were missing.'}
              </p>
              {quality.notes.length > 0 && (
                <ul className="mt-3 list-disc space-y-1 pl-5 text-sm text-muted">
                  {quality.notes.map((note) => (
                    <li key={note}>{note}</li>
                  ))}
                </ul>
              )}
              {quality.missing.length > 0 && (
                <details className="mt-3 text-xs">
                  <summary className="cursor-pointer text-muted hover:text-text">Which values</summary>
                  <ul className="mt-2 max-h-48 overflow-y-auto font-mono text-muted">
                    {quality.missing.map((pointer) => (
                      <li key={pointer}>{pointer}</li>
                    ))}
                  </ul>
                </details>
              )}
            </>
          ) : (
            <p className="text-sm text-muted">{data.evidence_ready ? 'Not loaded.' : 'No evidence yet.'}</p>
          )}
        </Panel>
      </div>
    </Stagger>
  )
}
