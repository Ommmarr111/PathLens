// Where the lines, labels and moving dots of the map go, from the node positions (layout.js or
// dragged by hand). Plain functions without a browser, tested in map.test.js. All in model units.

export const TILE = 56 // the box of a node
// What a node takes around its middle: the tile, and the name below it.
export const NODE_BOX = { x: 60, top: 32, bottom: 54 }
const LABEL_HEIGHT = 22
const LABEL_SPOTS = [0.5, 0.4, 0.6, 0.33, 0.67, 0.26, 0.74, 0.2, 0.8] // along the line, the middle first
const PARALLEL_GAP = 56

// How far each link bends: 0, except where several links join the same two nodes.
export function linkBends(links) {
  const groups = new Map()
  for (const l of links) {
    const key = [l.from, l.to].sort().join(' ')
    groups.set(key, [...(groups.get(key) ?? []), l])
  }
  const bends = {}
  for (const group of groups.values()) {
    group.forEach((l, i) => {
      const bend = (i - (group.length - 1) / 2) * PARALLEL_GAP
      // Seen from the other end left is right, so two links typed in opposite directions still part.
      bends[l.id] = l.from <= l.to ? bend : 0 - bend
    })
  }
  return bends
}

// The line of a link: straight, or a curve whose control point stands `bend` beside the middle.
// `shift` moves the whole line to its right, for dots that run in both directions.
export function linkCurve(a, b, bend = 0, shift = 0) {
  const length = Math.hypot(b.x - a.x, b.y - a.y) || 1
  const side = { x: -(b.y - a.y) / length, y: (b.x - a.x) / length }
  const from = { x: a.x + side.x * shift, y: a.y + side.y * shift }
  const to = { x: b.x + side.x * shift, y: b.y + side.y * shift }
  const control = { x: (from.x + to.x) / 2 + side.x * bend, y: (from.y + to.y) / 2 + side.y * bend }
  const at = (t) => ({
    x: (1 - t) ** 2 * from.x + 2 * t * (1 - t) * control.x + t ** 2 * to.x,
    y: (1 - t) ** 2 * from.y + 2 * t * (1 - t) * control.y + t ** 2 * to.y,
  })
  return { at, d: `M${from.x} ${from.y}Q${control.x} ${control.y} ${to.x} ${to.y}` }
}

const overlap = (p, q) => p.left < q.right && q.left < p.right && p.top < q.bottom && q.top < p.bottom

// The middle of every link's label: on its line, away from the nodes and from the other labels.
export function labelSpots(links, positions, bends, width) {
  const taken = Object.values(positions).map(({ x, y }) => ({
    left: x - TILE / 2,
    right: x + TILE / 2,
    top: y - NODE_BOX.top,
    bottom: y + NODE_BOX.bottom,
  }))
  const spots = {}
  for (const l of links) {
    const line = linkCurve(positions[l.from], positions[l.to], bends[l.id])
    const boxes = LABEL_SPOTS.map((t) => {
      const { x, y } = line.at(t)
      return { x, y, left: x - width / 2, right: x + width / 2, top: y - LABEL_HEIGHT / 2, bottom: y + LABEL_HEIGHT / 2 }
    })
    const box = boxes.find((b) => !taken.some((other) => overlap(b, other))) ?? boxes[0]
    taken.push(box)
    spots[l.id] = { x: box.x, y: box.y }
  }
  return spots
}

// The hops of the paths, each link and direction once. `both`: the link is crossed in both directions.
export function pathFlows(paths) {
  const flows = new Map()
  for (const hop of paths.flatMap((p) => p.hops)) {
    flows.set(`${hop.link_id} ${hop.from_node}`, { link: hop.link_id, from: hop.from_node, to: hop.to_node })
  }
  return [...flows].map(([key, f]) => ({ key, ...f, both: flows.has(`${f.link} ${f.to}`) }))
}

// Line width by capacity, on a log scale between the slowest and the fastest link of the network.
export function lineWidths(links) {
  const speeds = links.map((l) => Math.log(l.capacity_mbps))
  const [low, high] = [Math.min(...speeds), Math.max(...speeds)]
  return Object.fromEntries(links.map((l, i) => [l.id, high > low ? 2.5 + (3 * (speeds[i] - low)) / (high - low) : 3]))
}
