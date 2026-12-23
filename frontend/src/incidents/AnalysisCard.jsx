import { motion } from 'motion/react'
import { formatConfidence, formatDateTimeUtc, formatMs } from '../lib/format.js'
import EvidenceTrail from './EvidenceTrail.jsx'
import { LayerTag } from './labels.jsx'

function Suspect({ suspect, bundle, active, onSelect }) {
  return (
    <li className={`rounded-xl border p-4 ${active ? 'border-accent bg-accent/10' : 'border-card bg-background/40'}`}>
      <div className="flex flex-wrap items-center gap-x-3 gap-y-1">
        <span className="grid size-6 place-items-center rounded-full bg-card text-xs font-semibold" title={`Rank ${suspect.rank}`}>
          {suspect.rank}
        </span>
        <span className="font-mono text-lg font-semibold">{suspect.id}</span>
        <span className="text-xs text-muted">{suspect.kind}</span>
        <LayerTag layer={suspect.layer} />
        <button
          type="button"
          aria-pressed={active}
          onClick={() => onSelect(suspect)}
          className="ml-auto rounded-md border border-strong px-2 py-1 text-xs hover:bg-card"
        >
          {active ? 'Shown on the map' : 'Show impact'}
        </button>
      </div>
      <div className="mt-3 flex items-center gap-3">
        <span className="h-2 flex-1 overflow-hidden rounded-full bg-card" aria-hidden="true">
          <motion.span
            className="block h-full rounded-full bg-accent"
            initial={{ width: 0 }}
            animate={{ width: `${suspect.confidence * 100}%` }}
            transition={{ duration: 0.6, ease: [0.22, 1, 0.36, 1] }}
          />
        </span>
        <span className="w-28 text-right text-xs">
          <span className="font-mono font-semibold">{formatConfidence(suspect.confidence)}</span> confidence
        </span>
      </div>
      <p className="mt-3 text-sm">{suspect.explanation}</p>
      <details className="mt-3" open={suspect.rank === 1}>
        <summary className="cursor-pointer text-sm text-accent-light">Evidence ({suspect.evidence.length})</summary>
        <div className="mt-3">
          <EvidenceTrail evidence={suspect.evidence} bundle={bundle} />
        </div>
      </details>
    </li>
  )
}

// An answer that failed the contract checks counts as an invalid answer. Its content cannot be
// trusted to have the right shape, so it is shown as text only.
function InvalidAnswer({ analysis }) {
  return (
    <div className="space-y-3 text-sm">
      <p className="text-status-warning">This answer failed the checks, so it is kept but not used.</p>
      <ul className="list-disc space-y-1 pl-5">
        {analysis.errors.map((e, i) => (
          <li key={i}>{e}</li>
        ))}
      </ul>
      <details>
        <summary className="cursor-pointer text-muted">What the analyzer answered</summary>
        <pre className="mt-2 max-h-64 overflow-auto rounded-lg bg-background p-3 text-xs whitespace-pre-wrap">
          {analysis.raw_output ?? JSON.stringify(analysis.result, null, 2)}
        </pre>
      </details>
    </div>
  )
}

// One stored answer (contract Analysis): layer, summary, top-3 suspects with their evidence.
// `impact` is the suspect shown on the map, or null.
export default function AnalysisCard({ analysis, bundle, impact, onSelect }) {
  const { result, valid } = analysis
  if (!valid || !result) return <InvalidAnswer analysis={analysis} />

  const suspects = result.suspects ?? []
  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center gap-2 text-sm">
        <span className="text-muted">Layer</span>
        <LayerTag layer={result.layer?.value} />
        {result.layer?.value && <span className="text-xs text-muted">{formatConfidence(result.layer.confidence)} confidence</span>}
      </div>
      <p className="text-sm">{result.summary}</p>
      {suspects.length ? (
        <ol className="space-y-3">
          {suspects.map((s) => (
            <Suspect key={s.rank} suspect={s} bundle={bundle} active={impact?.kind === s.kind && impact?.id === s.id} onSelect={onSelect} />
          ))}
        </ol>
      ) : (
        <p className="rounded-lg border border-dashed border-strong px-4 py-3 text-sm text-muted">
          Not enough evidence: the analyzer names no suspect.
        </p>
      )}
      <p className="text-xs text-muted">
        {result.analyzer?.name} {result.analyzer?.version}
        {result.analyzer?.model && ` · ${result.analyzer.model}`} · took {formatMs(result.duration_ms)} · {formatDateTimeUtc(analysis.stored_at)}
      </p>
    </div>
  )
}
