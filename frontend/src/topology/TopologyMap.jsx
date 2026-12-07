import { useEffect, useRef } from 'react'
import cytoscape from 'cytoscape'
import { HEX } from '../theme/colors.js'
import { LAYOUT_V6 } from './layout.js'

const COLOUR = {
  ok: HEX.statusOk,
  reachable: HEX.statusOk,
  warning: HEX.statusWarning,
  critical: HEX.statusCritical,
  unreachable: HEX.statusCritical,
}
// Unknown, or any value we do not know: grey and dashed, never green.
const colourOf = (status) => COLOUR[status] ?? HEX.statusUnknown
const isKnown = (status) => status in COLOUR

const STYLE = [
  {
    selector: 'node',
    style: {
      label: 'data(id)',
      'background-color': HEX.surface,
      'border-width': 3,
      'border-color': 'data(colour)',
      'border-style': 'data(lineStyle)',
      color: HEX.text,
      'font-family': 'JetBrains Mono Variable, monospace',
      'font-size': 12,
      'text-valign': 'bottom',
      'text-margin-y': 6,
      width: 34,
      height: 34,
    },
  },
  { selector: 'node[type = "router"]', style: { shape: 'round-rectangle' } },
  {
    selector: 'edge',
    style: {
      label: 'data(label)',
      width: 4,
      'line-color': 'data(colour)',
      'line-style': 'data(lineStyle)',
      color: HEX.muted,
      'font-family': 'JetBrains Mono Variable, monospace',
      'font-size': 10,
      'text-background-color': HEX.background,
      'text-background-opacity': 1,
      'text-background-padding': 2,
    },
  },
]

// links and nodes: rows from lib/health.js (each with its status).
export default function TopologyMap({ links, nodes }) {
  const container = useRef(null)

  useEffect(() => {
    const elements = [
      ...nodes.map((n) => ({
        data: { id: n.id, type: n.type, colour: colourOf(n.status), lineStyle: isKnown(n.status) ? 'solid' : 'dashed' },
        // Nodes missing from the layout file are put in a row below, so they still show.
        position: LAYOUT_V6[n.id] ?? { x: 0, y: 420 },
      })),
      ...links.map((l) => ({
        data: {
          id: l.id,
          source: l.from,
          target: l.to,
          label: `${l.id} · ${l.capacity_mbps} Mbps`,
          colour: colourOf(l.status),
          lineStyle: isKnown(l.status) ? 'solid' : 'dashed',
        },
      })),
    ]
    const cy = cytoscape({
      container: container.current,
      elements,
      style: STYLE,
      layout: { name: 'preset', fit: true, padding: 40 },
      autoungrabify: true,
      wheelSensitivity: 0.2,
    })
    return () => cy.destroy()
  }, [links, nodes])

  return <div ref={container} className="h-[420px] w-full" role="img" aria-label="Topology map" />
}
