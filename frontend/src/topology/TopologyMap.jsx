import { useEffect, useRef } from 'react'
import cytoscape from 'cytoscape'
import { HEX } from '../theme/colors.js'
import { LAYOUT_V6, LAYOUT_V6_NARROW } from './layout.js'

const COLOUR = {
  ok: HEX.statusOk,
  reachable: HEX.statusOk,
  warning: HEX.statusWarning,
  critical: HEX.statusCritical,
  unreachable: HEX.statusCritical,
}
// Unknown, or any value we do not know: grey and dashed, never green.
const colourOf = (status) => COLOUR[status] ?? HEX.statusUnknown
const lineStyleOf = (status) => (status in COLOUR ? 'solid' : 'dashed')
const NARROW = 520 // px: a panel narrower than this gets the top-to-bottom layout
const MONO = 'JetBrains Mono Variable, monospace'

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
      'font-family': MONO,
      'font-size': 12,
      'text-valign': 'bottom',
      'text-margin-y': 6,
      // Keeps the name readable where a line runs behind it.
      'text-background-color': HEX.background,
      'text-background-opacity': 0.85,
      'text-background-padding': 1,
      width: 36,
      height: 36,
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
      'font-family': MONO,
      'font-size': 10,
      'text-background-color': HEX.background,
      'text-background-opacity': 1,
      'text-background-padding': 2,
      'text-background-shape': 'roundrectangle',
      'underlay-opacity': 0,
    },
  },
  // The checkout -> database path: a glow under the line in the accent colour. The status colour
  // of the line itself is unchanged.
  { selector: '.path', style: { 'underlay-color': HEX.accent, 'underlay-padding': 7, 'underlay-opacity': 0.35 } },
  { selector: 'edge.path', style: { width: 6 } },
  { selector: 'node.path', style: { 'underlay-padding': 6, 'underlay-shape': 'ellipse' } },
  { selector: 'node[type = "router"].path', style: { 'underlay-shape': 'round-rectangle' } },
  // The suspect of an incident (impact view, FE-15). Pink is decoration, not a status.
  { selector: '.suspect', style: { 'underlay-color': HEX.glowFuchsia, 'underlay-opacity': 0.75, 'underlay-padding': 11 } },
  {
    selector: 'edge:selected',
    style: { 'underlay-color': HEX.glowCyan, 'underlay-opacity': 0.55, 'underlay-padding': 9, color: HEX.text },
  },
]

// links and nodes: rows from lib/health.js (each with its status). pathLinks: link ids on the path.
// onSelect(linkId | null) when a link (or the empty background) is clicked; without it the map is
// only a picture. suspect: id of the link or node to mark (impact view).
export default function TopologyMap({
  links,
  nodes,
  pathLinks = [],
  selected,
  onSelect,
  suspect,
  label = 'Topology map. Select a link for its metrics.',
}) {
  const container = useRef(null)
  const cyRef = useRef(null)
  const onSelectRef = useRef(onSelect)
  useEffect(() => {
    onSelectRef.current = onSelect
  })

  // Build the graph once per topology (node and link ids); polling only updates the data below.
  const shape = `${nodes.map((n) => n.id).join(',')}|${links.map((l) => `${l.id}:${l.from}-${l.to}`).join(',')}`
  useEffect(() => {
    if (!nodes.length) return undefined
    const cy = cytoscape({
      container: container.current,
      elements: [
        ...nodes.map((n) => ({
          data: { id: n.id, type: n.type, colour: colourOf(n.status), lineStyle: lineStyleOf(n.status) },
        })),
        ...links.map((l) => ({
          data: { id: l.id, source: l.from, target: l.to, label: `${l.id} · ${l.capacity_mbps} Mbps`, colour: colourOf(l.status), lineStyle: lineStyleOf(l.status) },
        })),
      ],
      style: STYLE,
      autoungrabify: true,
      boxSelectionEnabled: false,
      wheelSensitivity: 0.2,
    })
    cy.nodes().unselectify()
    if (!onSelectRef.current) cy.edges().unselectify()
    cy.on('tap', 'edge', (e) => onSelectRef.current?.(e.target.id()))
    cy.on('tap', (e) => e.target === cy && onSelectRef.current?.(null))
    cy.on('mouseover', 'edge', () => onSelectRef.current && (container.current.style.cursor = 'pointer'))
    cy.on('mouseout', 'edge', () => (container.current.style.cursor = ''))

    // Gentle pulse of the path glow (decoration). None with reduced motion.
    let pulse
    if (!window.matchMedia('(prefers-reduced-motion: reduce)').matches) {
      let up = true
      pulse = setInterval(() => {
        cy.elements('.path').not(':selected, .suspect').animate({ style: { 'underlay-opacity': up ? 0.5 : 0.2 } }, { duration: 1100 })
        up = !up
      }, 1200)
    }
    // Keep the drawing in step with its box (sidebar collapse, details panel, window size).
    const place = () => {
      const narrow = container.current.clientWidth < NARROW
      const layout = narrow ? LAYOUT_V6_NARROW : LAYOUT_V6
      cy.resize()
      // Nodes missing from the layout file are put in a row below, so they still show.
      cy.nodes().positions((n) => layout[n.id()] ?? { x: 0, y: 460 })
      cy.fit(undefined, narrow ? 16 : 40)
    }
    place()
    const observer = new ResizeObserver(place)
    observer.observe(container.current)

    cyRef.current = cy
    return () => {
      observer.disconnect()
      clearInterval(pulse)
      cy.destroy()
      cyRef.current = null
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps -- rebuilt only when the topology shape changes
  }, [shape])

  // Status colours (no transition: status colours are never animated).
  useEffect(() => {
    const cy = cyRef.current
    if (!cy) return
    cy.batch(() => {
      for (const n of nodes) cy.getElementById(n.id).data({ colour: colourOf(n.status), lineStyle: lineStyleOf(n.status) })
      for (const l of links) cy.getElementById(l.id).data({ colour: colourOf(l.status), lineStyle: lineStyleOf(l.status) })
    })
  }, [nodes, links, shape])

  // Path highlight.
  const pathKey = pathLinks.join(',')
  useEffect(() => {
    const cy = cyRef.current
    if (!cy) return
    cy.batch(() => {
      // Drop what the pulse left on them, or an element that is off the path keeps its glow.
      cy.elements().stop(true).removeStyle('underlay-opacity').removeClass('path suspect')
      for (const id of pathLinks) {
        const edge = cy.getElementById(id)
        edge.addClass('path')
        edge.connectedNodes().addClass('path')
      }
      if (suspect) cy.getElementById(suspect).addClass('suspect')
    })
    // eslint-disable-next-line react-hooks/exhaustive-deps -- pathKey stands for pathLinks
  }, [pathKey, suspect, shape])

  // Selection from the page (for example the links table).
  useEffect(() => {
    const cy = cyRef.current
    if (!cy) return
    cy.edges().unselect()
    if (selected) cy.getElementById(selected).select()
  }, [selected, shape])

  return <div ref={container} className="h-[460px] w-full" role="img" aria-label={label} />
}
