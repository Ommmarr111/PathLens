import { useCallback, useEffect, useLayoutEffect, useMemo, useRef, useState } from 'react'
import cytoscape from 'cytoscape'
import { Expand, Minus, Plus, RotateCcw, Scan, Shrink } from 'lucide-react'
import { prefersReducedMotion, useBackgroundAnimation } from '../lib/background.js'
import { HEX } from '../theme/colors.js'
import { labelSpots, lineWidths, linkBends, NODE_BOX, pathFlows, TILE } from './geometry.js'
import { layoutNetwork } from './layout.js'
import MapOverlay from './MapOverlay.jsx'
import MapTooltip from './MapTooltip.jsx'

const COLOUR = { ok: HEX.statusOk, warning: HEX.statusWarning, critical: HEX.statusCritical }
// Unknown, or any value we do not know: grey and dashed, never green.
const paintOf = (link) => ({ colour: COLOUR[link.status] ?? HEX.statusUnknown, lineStyle: link.status in COLOUR ? 'solid' : 'dashed' })

const NARROW = 520 // px: a map narrower than this is drawn from top to bottom
const HEIGHT = { min: 380, max: 680 }
const MARGIN = { side: 20, top: 56, bottom: 16 } // px around the drawing; the buttons stand in the top one
const MAX_FIT = { page: 1.15, fullscreen: 1.9 } // a small network is not blown up further than this
const MANY_LINKS = 24 // more than this: the labels show only the link's name
const LABEL_WIDTH = { long: 92, short: 40 }

const underlay = (color, padding, opacity) => ({ 'underlay-color': color, 'underlay-padding': padding, 'underlay-opacity': opacity })

// Cytoscape draws the lines and handles zoom, drag and clicks. Its nodes are see-through: the tiles
// on top of them are MapOverlay's.
const STYLE = [
  { selector: 'core', style: { 'active-bg-opacity': 0 } },
  { selector: 'node', style: { width: TILE, height: TILE, shape: 'round-rectangle', 'background-opacity': 0, 'overlay-opacity': 0 } },
  {
    selector: 'edge',
    style: {
      width: 'data(width)',
      'line-color': 'data(colour)',
      'line-style': 'data(lineStyle)',
      'line-dash-pattern': [7, 5],
      'curve-style': 'unbundled-bezier',
      'control-point-distances': 'data(bend)',
      'control-point-weights': 0.5,
      'edge-distances': 'node-position',
      'source-endpoint': '0 0',
      'target-endpoint': '0 0',
      'overlay-opacity': 0,
    },
  },
  { selector: '.ok', style: { 'line-opacity': 0.75 } }, // healthy links step back a little
  // Glows under the line; the last one that fits wins. The status colour of the line never changes.
  { selector: '.path', style: underlay(HEX.accent, 7, 0.35) },
  { selector: '.warning', style: underlay(HEX.statusWarning, 6, 0.25) },
  { selector: '.critical', style: underlay(HEX.statusCritical, 8, 0.4) },
  { selector: '.selected', style: underlay(HEX.glowCyan, 9, 0.55) },
  { selector: '.suspect', style: underlay(HEX.glowFuchsia, 9, 0.65) },
  { selector: '.dimmed', style: { opacity: 0.2, 'underlay-opacity': 0.06 } },
]

const boundsOf = (positions) => {
  const all = Object.values(positions)
  const [xs, ys] = [all.map((p) => p.x), all.map((p) => p.y)]
  const left = Math.min(...xs) - NODE_BOX.x
  const top = Math.min(...ys) - NODE_BOX.top
  return { left, top, width: Math.max(...xs) + NODE_BOX.x - left, height: Math.max(...ys) + NODE_BOX.bottom - top }
}

const count = (n, word) => `${n} ${word}${n === 1 ? '' : 's'}`

function MapButton({ icon: Icon, label, onClick }) {
  return (
    <button
      type="button"
      onClick={onClick}
      aria-label={label}
      title={label}
      className="grid size-8 place-items-center rounded-md text-muted hover:bg-card hover:text-text focus-visible:outline-2 focus-visible:outline-accent"
    >
      <Icon className="size-4" aria-hidden="true" />
    </button>
  )
}

// The map of any network (FE-16). links and nodes: rows from lib/health.js (each with its status).
// paths: answers of GET /api/paths, highlighted with dots that run in their direction.
// onSelect(linkId | null) when a link (or the empty background) is clicked; without it links cannot be
// selected. suspect: id of the link or node to mark (impact view).
export default function TopologyMap({ links, nodes, paths = [], selected, onSelect, suspect, label = 'Topology map. Select a link for its metrics.' }) {
  const frame = useRef(null)
  const canvas = useRef(null)
  const overlay = useRef(null)
  const cyRef = useRef(null)
  const fitZoom = useRef(1)
  const ownView = useRef(false) // the user zoomed or moved the map: do not fit it again by ourselves
  const [size, setSize] = useState({ width: 0, height: 0 })
  const [fullscreen, setFullscreen] = useState(false)
  const [hover, setHover] = useState(null) // { kind: 'node' | 'link', id, at }
  const [dragged, setDragged] = useState({ key: '', at: {} }) // nodes the user moved
  const animation = useBackgroundAnimation()

  // Polling changes statuses, not the network: a new layout only for new nodes, links or shape.
  const shape = JSON.stringify([
    nodes.map((n) => [n.id, n.type, n.services]),
    links.map((l) => [l.id, l.from, l.to, l.capacity_mbps]),
  ])
  const ready = size.width > 0 && nodes.length > 0
  const narrow = size.width < NARROW
  const layoutKey = `${narrow} ${shape}`
  // eslint-disable-next-line react-hooks/exhaustive-deps -- `shape` stands for nodes and links
  const placed = useMemo(() => (ready ? layoutNetwork(nodes, links, { narrow }) : {}), [shape, ready, narrow])
  // eslint-disable-next-line react-hooks/exhaustive-deps -- `shape` stands for links
  const drawing = useMemo(() => ({ bends: linkBends(links), widths: lineWidths(links) }), [shape])
  const moved = dragged.key === layoutKey
  const positions = useMemo(() => (moved ? { ...placed, ...dragged.at } : placed), [placed, moved, dragged])
  const withCapacity = links.length <= MANY_LINKS
  const spots = useMemo(
    () => (ready ? labelSpots(links, positions, drawing.bends, withCapacity ? LABEL_WIDTH.long : LABEL_WIDTH.short) : {}),
    [ready, links, positions, drawing, withCapacity],
  )
  const flows = useMemo(() => pathFlows(paths), [paths])

  // As high as the drawing needs at this width.
  const bounds = useMemo(() => (ready ? boundsOf(placed) : null), [ready, placed])
  const fitTo = useCallback(
    (width, height) =>
      Math.min(
        fullscreen ? MAX_FIT.fullscreen : MAX_FIT.page,
        (width - 2 * MARGIN.side) / bounds.width,
        (height - MARGIN.top - MARGIN.bottom) / bounds.height,
      ),
    [bounds, fullscreen],
  )
  const wanted = bounds ? bounds.height * fitTo(size.width, Infinity) + MARGIN.top + MARGIN.bottom : 0
  const height = Math.round(Math.min(HEIGHT.max, Math.max(HEIGHT.min, wanted)))

  const fit = useCallback(() => {
    const cy = cyRef.current
    if (!cy || !bounds) return
    const zoom = fitTo(size.width, size.height)
    fitZoom.current = zoom
    ownView.current = false
    cy.viewport({
      zoom,
      pan: {
        x: size.width / 2 - (bounds.left + bounds.width / 2) * zoom,
        y: MARGIN.top + (size.height - MARGIN.top - MARGIN.bottom - bounds.height * zoom) / 2 - bounds.top * zoom,
      },
    })
  }, [bounds, fitTo, size])

  useLayoutEffect(() => {
    const measure = () => {
      const { clientWidth, clientHeight } = frame.current
      setSize((s) => (s.width === clientWidth && s.height === clientHeight ? s : { width: clientWidth, height: clientHeight }))
    }
    const observer = new ResizeObserver(measure)
    observer.observe(frame.current)
    const onFullscreen = () => setFullscreen(document.fullscreenElement === frame.current)
    document.addEventListener('fullscreenchange', onFullscreen)
    return () => {
      observer.disconnect()
      document.removeEventListener('fullscreenchange', onFullscreen)
    }
  }, [])

  // What the events of the graph below need to know now.
  const now = useRef({})
  useLayoutEffect(() => {
    now.current = { onSelect, layoutKey }
  })

  // Build the graph once per network; the effects below only update it.
  useLayoutEffect(() => {
    if (!nodes.length) return undefined
    const cy = cytoscape({
      container: canvas.current,
      elements: [
        ...nodes.map((n) => ({ data: { id: `n:${n.id}` } })),
        ...links.map((l) => ({
          data: {
            id: `l:${l.id}`,
            source: `n:${l.from}`,
            target: `n:${l.to}`,
            bend: drawing.bends[l.id],
            width: drawing.widths[l.id],
            ...paintOf(l),
          },
        })),
      ],
      style: STYLE,
      minZoom: 0.15,
      maxZoom: 3,
      boxSelectionEnabled: false,
      autounselectify: true,
    })
    const idOf = (element) => element.id().slice(2)
    // On a phone one finger scrolls the page, until the map is zoomed in.
    const free = () => cy.zoom() > fitZoom.current * 1.02 || document.fullscreenElement === frame.current
    const touch = () => window.matchMedia('(pointer: coarse)').matches
    const follow = () => {
      const { x, y } = cy.pan()
      const zoom = cy.zoom()
      overlay.current.style.transform = `translate(${x}px, ${y}px) scale(${zoom})`
      Object.assign(frame.current.style, { backgroundPosition: `${x}px ${y}px`, backgroundSize: `${28 * zoom}px ${28 * zoom}px` })
      cy.userPanningEnabled(!touch() || free())
      cy.autoungrabify(touch() && !free())
      setHover(null)
    }
    const point = (e) => {
      const isNode = e.target.isNode()
      setHover({ kind: isNode ? 'node' : 'link', id: idOf(e.target), at: isNode ? e.target.renderedPosition() : e.target.renderedMidpoint() })
      canvas.current.style.cursor = isNode ? 'grab' : now.current.onSelect ? 'pointer' : ''
    }
    const leave = () => {
      setHover(null)
      canvas.current.style.cursor = ''
    }
    cy.on('viewport', follow)
    cy.on('dragpan scrollzoom pinchzoom', () => (ownView.current = true))
    cy.on('mouseover', 'node, edge', point)
    cy.on('mouseout', 'node, edge', leave)
    cy.on('drag', 'node', (e) => {
      const key = now.current.layoutKey
      const at = { ...e.target.position() }
      setHover(null)
      setDragged((d) => ({ key, at: { ...(d.key === key ? d.at : {}), [idOf(e.target)]: at } }))
    })
    cy.on('tap', (e) => {
      if (e.target === cy) leave()
      else if (touch()) point(e)
      if (e.target === cy || e.target.isEdge()) now.current.onSelect?.(e.target === cy ? null : idOf(e.target))
    })
    cyRef.current = cy
    ownView.current = false
    return () => {
      cy.destroy()
      cyRef.current = null
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps -- rebuilt only for another network
  }, [shape])

  useLayoutEffect(() => {
    if (ready) cyRef.current?.nodes().positions((n) => ({ ...positions[n.id().slice(2)] }))
  }, [ready, positions, shape])

  useLayoutEffect(() => {
    cyRef.current?.resize()
    if (!ownView.current) fit()
  }, [fit])

  // With the wheel alone the page scrolls; with Ctrl (or a pinch on a touchpad), or in full screen, the
  // map zooms. Listens before Cytoscape does.
  useEffect(() => {
    const box = frame.current
    const onWheel = (e) => cyRef.current?.userZoomingEnabled(e.ctrlKey || e.metaKey || document.fullscreenElement === box)
    const onTouch = () => cyRef.current?.userZoomingEnabled(true)
    box.addEventListener('wheel', onWheel, { capture: true, passive: true })
    box.addEventListener('touchstart', onTouch, { capture: true, passive: true })
    return () => {
      box.removeEventListener('wheel', onWheel, { capture: true })
      box.removeEventListener('touchstart', onTouch, { capture: true })
    }
  }, [])

  // What the pointer is not about steps back.
  const near = useMemo(() => {
    if (!hover) return null
    const about = links.filter((l) => (hover.kind === 'link' ? l.id === hover.id : l.from === hover.id || l.to === hover.id))
    return new Set([`${hover.kind} ${hover.id}`, ...about.flatMap((l) => [`link ${l.id}`, `node ${l.from}`, `node ${l.to}`])])
  }, [hover, links])
  const isDimmed = (kind, id) => near !== null && !near.has(`${kind} ${id}`)

  // Colours and glows of the lines (no transition: status colours are never animated).
  useEffect(() => {
    const cy = cyRef.current
    if (!cy) return
    const onPath = new Set(flows.map((f) => f.link))
    cy.batch(() => {
      for (const l of links) {
        const classes = {
          path: onPath.has(l.id),
          [l.status]: true, // ok, warning, critical or unknown
          selected: selected === l.id,
          suspect: suspect === l.id,
          dimmed: near !== null && !near.has(`link ${l.id}`),
        }
        cy.getElementById(`l:${l.id}`)
          .data(paintOf(l))
          .classes(Object.keys(classes).filter((name) => classes[name]))
      }
    })
  }, [links, flows, selected, suspect, near, shape])

  const zoomBy = (factor) => {
    ownView.current = true
    cyRef.current?.zoom({ level: cyRef.current.zoom() * factor, renderedPosition: { x: size.width / 2, y: size.height / 2 } })
  }
  const toggleFullscreen = () => (fullscreen ? document.exitFullscreen() : frame.current.requestFullscreen())

  const problems = [...links, ...nodes].filter((x) => ['warning', 'critical', 'unreachable'].includes(x.status)).length
  const hovered = hover && (hover.kind === 'node' ? nodes : links).find((x) => x.id === hover.id)

  return (
    <div
      ref={frame}
      style={fullscreen ? undefined : { height }}
      className="map-grid relative w-full overflow-hidden rounded-xl border border-card/70 bg-background/60"
    >
      <div role="img" aria-label={label} className="absolute inset-0">
        <div ref={canvas} className="size-full" />
        <div ref={overlay} className="pointer-events-none absolute top-0 left-0 origin-top-left" aria-hidden="true">
          {ready && (
            <MapOverlay
              nodes={nodes}
              links={links}
              positions={positions}
              bends={drawing.bends}
              spots={spots}
              flows={flows}
              moving={animation && !prefersReducedMotion()}
              withCapacity={withCapacity}
              selected={selected}
              suspect={suspect}
              isDimmed={isDimmed}
            />
          )}
        </div>
      </div>

      <p className="pointer-events-none absolute top-3 left-3 flex min-h-8 max-w-[calc(100%-12rem)] flex-wrap items-center gap-x-3 text-xs text-muted">
        <span>
          {count(nodes.length, 'node')} · {count(links.length, 'link')}
        </span>
        {problems > 0 && <span className="font-medium text-text">{count(problems, 'problem')}</span>}
      </p>
      <div className="absolute top-3 right-3 z-10 flex rounded-lg border border-card bg-surface/90 p-0.5">
        {moved && <MapButton icon={RotateCcw} label="Undo moved nodes" onClick={() => setDragged({ key: '', at: {} })} />}
        <MapButton icon={Minus} label="Zoom out" onClick={() => zoomBy(1 / 1.3)} />
        <MapButton icon={Plus} label="Zoom in" onClick={() => zoomBy(1.3)} />
        <MapButton icon={Scan} label="Show the whole map" onClick={fit} />
        {document.fullscreenEnabled && (
          <MapButton icon={fullscreen ? Shrink : Expand} label={fullscreen ? 'Leave full screen' : 'Full screen'} onClick={toggleFullscreen} />
        )}
      </div>
      {hovered && (
        <MapTooltip
          node={hover.kind === 'node' ? hovered : undefined}
          link={hover.kind === 'link' ? hovered : undefined}
          at={hover.at}
          gap={hover.kind === 'node' ? 56 : 20}
          size={size}
        />
      )}
    </div>
  )
}
