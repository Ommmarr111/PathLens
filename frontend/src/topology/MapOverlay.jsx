import { AlertTriangle } from 'lucide-react'
import NodeTile from '../components/NodeTile.jsx'
import { formatCapacity } from '../lib/format.js'
import { linkCurve, NODE_BOX, TILE } from './geometry.js'

const LABEL = {
  ok: 'border-card',
  warning: 'border-status-warning/70',
  critical: 'border-status-critical/80',
}
const PROBLEM_TEXT = { warning: 'text-status-warning', critical: 'text-status-critical' }
const fade = (dimmed) => `transition-opacity duration-200 ${dimmed ? 'opacity-20' : ''}`

// What stands on top of the lines that Cytoscape draws: dots along the paths, nodes and link labels.
// Everything is in model units; the parent moves and scales it together with the canvas. It takes no
// clicks: Cytoscape does.
export default function MapOverlay({ nodes, links, positions, bends, spots, flows, moving, withCapacity, selected, suspect, isDimmed }) {
  const linkById = new Map(links.map((l) => [l.id, l]))
  return (
    <>
      <svg className="absolute overflow-visible" width="1" height="1" aria-hidden="true">
        {flows
          .filter((f) => linkById.has(f.link) && positions[f.from] && positions[f.to])
          .map((f) => {
            const bend = linkById.get(f.link).from === f.from ? bends[f.link] : -bends[f.link]
            const { d } = linkCurve(positions[f.from], positions[f.to], bend, f.both ? 5 : 0)
            return (
              <g key={f.key} className={`${fade(isDimmed('link', f.link))} map-flow ${moving ? '' : 'map-flow-still'}`}>
                <path d={d} className="stroke-glow-cyan/40" strokeWidth={f.both ? 9 : 12} />
                <path d={d} className="stroke-text" strokeWidth={f.both ? 3.5 : 5} />
              </g>
            )
          })}
      </svg>

      {links.map((l) => (
        <span
          key={l.id}
          style={{ left: spots[l.id].x, top: spots[l.id].y }}
          className={`absolute flex -translate-1/2 items-center gap-1 rounded-md border bg-background/90 px-1.5 py-0.5 font-mono text-[10px] whitespace-nowrap ${
            LABEL[l.status] ?? 'border-dashed border-status-unknown/70'
          } ${selected === l.id ? 'ring-2 ring-glow-cyan/80' : ''} ${suspect === l.id ? 'ring-2 ring-glow-fuchsia' : ''} ${fade(isDimmed('link', l.id))}`}
        >
          {PROBLEM_TEXT[l.status] && <AlertTriangle className={`size-3 ${PROBLEM_TEXT[l.status]}`} aria-hidden="true" />}
          <span className="font-semibold">{l.id}</span>
          {withCapacity && <span className="text-muted">{formatCapacity(l.capacity_mbps)}</span>}
        </span>
      ))}

      {nodes.map((n) => {
        const corners = n.type === 'router' ? 'rounded-full' : 'rounded-2xl'
        const mark = suspect === n.id ? 'shadow-[0_0_28px_4px] ring-4 shadow-glow-fuchsia/60 ring-glow-fuchsia/80' : ''
        const faded = fade(isDimmed('node', n.id))
        return (
          <span
            key={n.id}
            style={{ left: positions[n.id].x, top: positions[n.id].y - TILE / 2, maxWidth: NODE_BOX.x * 2 }}
            className="absolute flex -translate-x-1/2 flex-col items-center gap-1"
          >
            {/* The background stays solid, so no line shows through a faded node. */}
            <span className={`bg-background ${corners} ${mark}`}>
              <span className={`block ${faded}`}>
                <NodeTile node={n} round={n.type === 'router'} />
              </span>
            </span>
            <span className={`max-w-full truncate rounded bg-background/80 px-1 font-mono text-xs font-medium ${faded}`}>{n.id}</span>
          </span>
        )
      })}
    </>
  )
}
