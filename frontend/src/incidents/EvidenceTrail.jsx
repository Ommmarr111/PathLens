import { describeEvidence } from '../lib/evidence.js'

// The bundle values one suspect rests on (FE-14): what the analyzer says about each value, and the
// value itself, read from the stored evidence bundle through its JSON Pointer.
export default function EvidenceTrail({ evidence, bundle }) {
  return (
    <ul className="space-y-3">
      {evidence.map(({ pointer, observation }, i) => {
        const found = bundle ? describeEvidence(bundle, pointer) : null
        return (
          <li key={`${pointer}-${i}`} className="rounded-lg border border-card bg-background/50 p-3">
            <p className="text-sm">{observation}</p>
            {found && (
              <div className="mt-2 overflow-x-auto">
                <table className="w-full text-left text-xs">
                  <caption className="pb-1 text-left font-mono text-muted">{found.subject}</caption>
                  <thead className="text-muted">
                    <tr className="border-b border-card">
                      <th className="py-1 pr-3 font-medium">Value</th>
                      <th className="py-1 pr-3 text-right font-medium">Before</th>
                      <th className="py-1 pr-3 text-right font-medium">During</th>
                      <th className="py-1 text-right font-medium">Highest</th>
                    </tr>
                  </thead>
                  <tbody>
                    {found.rows.map((row) => (
                      <tr key={row.name}>
                        <td className="py-1 pr-3">
                          {row.name}
                          {row.note && <span className="ml-1 text-muted italic">{row.note}</span>}
                        </td>
                        <td className="py-1 pr-3 text-right font-mono whitespace-nowrap">{row.before ?? '—'}</td>
                        <td className="py-1 pr-3 text-right font-mono font-semibold whitespace-nowrap">{row.during}</td>
                        <td className="py-1 text-right font-mono whitespace-nowrap">{row.worst ?? '—'}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
            {bundle && !found && <p className="mt-2 text-xs text-status-warning">This value is not in the evidence bundle.</p>}
            <p className="mt-2 font-mono text-[11px] break-all text-muted">{pointer}</p>
          </li>
        )
      })}
    </ul>
  )
}
