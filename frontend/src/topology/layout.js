// Places the nodes of any network on a grid (FE-16, D-090), so the map needs no positions typed by hand.
//
// It searches for the drawing with the lowest cost: no crossing lines, no line behind a node that it
// does not belong to, short and straight lines, and traffic from left to right (top to bottom in a
// narrow panel). The search uses random moves from a fixed seed and sorted input: the same network
// always gives the same drawing. Plain functions without a browser, tested in layout.test.js.

// Distance between two neighbouring grid places, in Cytoscape model units (px at zoom 1).
const CELL = { wide: { x: 190, y: 130 }, narrow: { x: 150, y: 135 } }

const COST = {
  crossing: 12,
  behindNode: 14, // a line that runs behind a node it does not belong to
  labelsMeet: 8, // the labels of two lines, which stand in the middle of each, cover each other
  narrowAngle: 5, // two lines that leave a node almost in the same direction
  length: 1.6, // per grid place more than one
  diagonal: 0.35,
  flow: 2.6, // a host at the wrong end of the traffic
  spread: 0.12, // keeps the drawing together
}
const NARROW_COS = Math.cos(0.6) // about 34 degrees
const LABEL = { width: 104, height: 22 }
// Small networks: several short searches. Large ones: one long search, at most about a second.
const STARTS = 5
const LARGE = 24 // nodes
const MAX_STEPS = 40000

// A small generator of repeatable "random" numbers (mulberry32).
function random(seed) {
  let a = seed
  return () => {
    a = (a + 0x6d2b79f5) | 0
    let t = Math.imul(a ^ (a >>> 15), 1 | a)
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296
  }
}

// The network as numbers: neighbours, edges without parallel links, and which side a host belongs to.
function readGraph(nodes, links) {
  const ids = nodes.map((n) => n.id).sort()
  const index = new Map(ids.map((id, i) => [id, i]))
  const pairs = new Set()
  for (const { from, to } of links) {
    const [a, b] = [index.get(from), index.get(to)]
    if (a !== undefined && b !== undefined && a !== b) pairs.add(`${Math.min(a, b)},${Math.max(a, b)}`)
  }
  const edges = [...pairs].sort().map((p) => p.split(',').map(Number))
  const edgesOf = ids.map(() => [])
  edges.forEach(([a, b], e) => {
    edgesOf[a].push(e)
    edgesOf[b].push(e)
  })
  // Hosts that run a service belong at the end of the traffic, the other hosts at its start.
  const pull = ids.map(() => 0)
  for (const n of nodes) if (n.type !== 'router') pull[index.get(n.id)] = n.services?.length ? 1 : -1
  return { ids, edges, edgesOf, pull }
}

// The columns and rows to search in: enough places for every node, in the shape of the panel.
function gridFor(count, narrow) {
  const long = Math.max(2, Math.ceil(Math.sqrt(count * (narrow ? 1.9 : 2.1))) + 1)
  const short = Math.max(1, Math.ceil(count / long) + 1)
  return narrow ? { cols: Math.max(3, short), rows: long + 1 } : { cols: long, rows: Math.max(3, short) }
}

// One search from a random start. Everything is kept in flat arrays of numbers, because the cost is
// worked out some ten thousand times.
function search({ edges, edgesOf, pull }, { cols, rows }, cell, narrow, rand) {
  const count = pull.length
  const place = new Int32Array(count) // node -> place, places are numbered row by row
  const holder = new Int32Array(cols * rows).fill(-1) // place -> node
  const x = new Float64Array(count)
  const y = new Float64Array(count)
  const put = (v, to) => {
    holder[to] = v
    place[v] = to
    x[v] = (to % cols) * cell.x
    y[v] = Math.floor(to / cols) * cell.y
  }

  // Start: a walk through the network, beginning at the start of the traffic, fills the grid along
  // the direction of the traffic.
  const order = []
  const seen = new Set()
  const noise = pull.map(() => rand())
  const starts = [...pull.keys()].sort((a, b) => pull[a] - pull[b] || noise[a] - noise[b])
  for (const start of starts) {
    if (seen.has(start)) continue
    seen.add(start)
    const queue = [start]
    while (queue.length) {
      const v = queue.shift()
      order.push(v)
      for (const e of edgesOf[v]) {
        const next = edges[e][0] === v ? edges[e][1] : edges[e][0]
        if (!seen.has(next)) queue.push(next)
        seen.add(next)
      }
    }
  }
  const places = [...holder.keys()].sort((p, q) => (narrow ? p - q : (p % cols) - (q % cols) || p - q))
  order.forEach((v, i) => put(v, places[Math.floor((i * places.length) / count)]))

  const from = Int32Array.from(edges, (e) => e[0])
  const to = Int32Array.from(edges, (e) => e[1])
  const near = Math.min(cell.x, cell.y) * 0.42

  const lineCost = (e) => {
    const dc = Math.abs(x[from[e]] - x[to[e]]) / cell.x
    const dr = Math.abs(y[from[e]] - y[to[e]]) / cell.y
    return COST.length * (Math.sqrt(dc * dc + dr * dr) - 1) + (dc && dr ? COST.diagonal : 0)
  }
  // > 0 when r is on one side of the line p -> q, < 0 on the other.
  const side = (p, q, r) => (x[q] - x[p]) * (y[r] - y[p]) - (y[q] - y[p]) * (x[r] - x[p])
  const pairCost = (e, f) => {
    const a = from[e]
    const b = to[e]
    const c = from[f]
    const d = to[f]
    const shared = a === c || a === d ? a : b === c || b === d ? b : -1
    let cost = 0
    if (shared >= 0) {
      const p = a === shared ? b : a
      const q = c === shared ? d : c
      const px = x[p] - x[shared]
      const py = y[p] - y[shared]
      const qx = x[q] - x[shared]
      const qy = y[q] - y[shared]
      const cos = (px * qx + py * qy) / Math.sqrt((px * px + py * py) * (qx * qx + qy * qy))
      if (cos > NARROW_COS) cost += (COST.narrowAngle * (cos - NARROW_COS)) / (1 - NARROW_COS)
    } else if (side(a, b, c) * side(a, b, d) < 0 && side(c, d, a) * side(c, d, b) < 0) cost += COST.crossing
    if (
      Math.abs(x[a] + x[b] - x[c] - x[d]) < 2 * LABEL.width &&
      Math.abs(y[a] + y[b] - y[c] - y[d]) < 2 * LABEL.height
    )
      cost += COST.labelsMeet
    return cost
  }
  const behindCost = (e, v) => {
    const a = from[e]
    const b = to[e]
    if (v === a || v === b) return 0
    const dx = x[b] - x[a]
    const dy = y[b] - y[a]
    const t = Math.max(0, Math.min(1, ((x[v] - x[a]) * dx + (y[v] - y[a]) * dy) / (dx * dx + dy * dy)))
    const ex = x[v] - x[a] - t * dx
    const ey = y[v] - y[a] - t * dy
    return ex * ex + ey * ey < near * near ? COST.behindNode : 0
  }
  const nodeCost = (v) => {
    const col = place[v] % cols
    const row = (place[v] - col) / cols
    const along = narrow ? row / Math.max(1, rows - 1) : col / Math.max(1, cols - 1)
    const flow = pull[v] > 0 ? 1 - along : pull[v] < 0 ? along : 0
    return COST.flow * flow + COST.spread * (Math.abs(col - (cols - 1) / 2) + Math.abs(row - (rows - 1) / 2))
  }

  // The part of the cost that depends on the nodes in `moved`. Every pair is counted once.
  const isMine = new Uint8Array(edges.length)
  const costOf = (moved) => {
    const mine = []
    let cost = 0
    for (const v of moved) {
      cost += nodeCost(v)
      for (const e of edgesOf[v]) {
        if (!isMine[e]) mine.push(e)
        isMine[e] = 1
      }
    }
    for (const e of mine) {
      cost += lineCost(e)
      for (let f = 0; f < edges.length; f++) if (!isMine[f] || f > e) cost += pairCost(e, f)
      for (let v = 0; v < count; v++) cost += behindCost(e, v)
    }
    for (const v of moved) for (let e = 0; e < edges.length; e++) if (!isMine[e]) cost += behindCost(e, v)
    for (const e of mine) isMine[e] = 0
    return cost
  }

  let total = costOf([...pull.keys()])
  let best = { cost: total, place: place.slice() }
  const steps = Math.min(MAX_STEPS, (count > LARGE ? 1000 : 450) * count)
  for (let step = 0; step < steps; step++) {
    const heat = 6 * (1 - step / steps) ** 2 + 0.01
    const v = Math.floor(rand() * count)
    const old = place[v]
    // Mostly a near place, sometimes any place.
    let next = Math.floor(rand() * holder.length)
    if (rand() < 0.7) {
      const col = (old % cols) + Math.floor(rand() * 5) - 2
      const row = Math.floor(old / cols) + Math.floor(rand() * 5) - 2
      if (col < 0 || row < 0 || col >= cols || row >= rows) continue
      next = row * cols + col
    }
    if (next === old) continue
    const other = holder[next] // changes places with `v`, if there is one
    const moved = other < 0 ? [v] : [v, other]
    const before = costOf(moved)
    holder[old] = -1
    put(v, next)
    if (other >= 0) put(other, old)
    const change = costOf(moved) - before
    if (change <= 0 || rand() < Math.exp(-change / heat)) {
      total += change
      if (total < best.cost - 1e-9) best = { cost: total, place: place.slice() }
    } else {
      holder[next] = -1
      put(v, old)
      if (other >= 0) put(other, next)
    }
  }
  return best
}

// Positions { id: { x, y } } for `nodes` ({ id, type, services }) and `links` ({ from, to }).
// `narrow` draws from top to bottom, for a panel that is higher than wide.
export function layoutNetwork(nodes, links, { narrow = false } = {}) {
  if (!nodes.length) return {}
  const graph = readGraph(nodes, links)
  const grid = gridFor(nodes.length, narrow)
  const cell = narrow ? CELL.narrow : CELL.wide
  const starts = nodes.length > LARGE ? 1 : STARTS
  let best
  for (let start = 1; start <= starts; start++) {
    const found = search(graph, grid, cell, narrow, random(start * 7919))
    if (!best || found.cost < best.cost) best = found
  }
  // Leave out the columns and rows that nobody uses.
  const cols = Array.from(best.place, (p) => p % grid.cols)
  const rows = Array.from(best.place, (p) => Math.floor(p / grid.cols))
  const rank = (all, value) => new Set(all.filter((other) => other < value)).size
  return Object.fromEntries(graph.ids.map((id, v) => [id, { x: rank(cols, cols[v]) * cell.x, y: rank(rows, rows[v]) * cell.y }]))
}
