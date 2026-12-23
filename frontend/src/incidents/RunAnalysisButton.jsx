import { useState } from 'react'
import { Play } from 'lucide-react'
import { runAnalysis } from '../api/client.generated.js'
import { problemCode, problemMessage } from '../api/problems.js'

// POST /api/analysis: runs one analyzer again on the stored evidence. Admin only (see <AdminOnly>).
export default function RunAnalysisButton({ incidentId, analyzer, again, disabled, onDone }) {
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')

  async function run() {
    setBusy(true)
    setError('')
    try {
      await runAnalysis({ incident_id: incidentId, analyzer })
      onDone()
    } catch (e) {
      // For `ai` the upstream is the AI Analysis Service, not Prometheus or Tempo.
      setError(
        analyzer === 'ai' && problemCode(e)?.startsWith('upstream_') ? 'The AI Analysis Service did not answer. Nothing was stored.' : problemMessage(e),
      )
    } finally {
      setBusy(false)
    }
  }

  return (
    <div className="flex flex-wrap items-center gap-2">
      {error && (
        <span role="alert" className="text-xs text-status-critical">
          {error}
        </span>
      )}
      <button
        type="button"
        onClick={run}
        disabled={busy || disabled}
        title={disabled ? 'The evidence has not been collected yet' : 'Run this analyzer on the stored evidence'}
        className="inline-flex items-center gap-1.5 rounded-lg border border-strong px-2.5 py-1 text-sm hover:bg-card disabled:cursor-not-allowed disabled:text-muted"
      >
        <Play className="size-3.5" aria-hidden="true" />
        {busy ? 'Running…' : again ? 'Run again' : 'Run'}
      </button>
    </div>
  )
}
