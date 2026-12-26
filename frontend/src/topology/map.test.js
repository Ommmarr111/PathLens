// npm test (node --test): the plain functions behind the topology map (FE-16).
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { labelSpots, lineWidths, linkBends, linkCurve, pathFlows } from './geometry.js'
import { layoutNetwork } from './layout.js'

const router = (id) => ({ id, type: 'router', services: [] })
const host = (id, ...services) => ({ id, type: 'host', services })
const link = (id, from, to, capacity_mbps = 100) => ({ id, from, to, capacity_mbps })

// Topology v6, a ring with a cross link, and a chain of 40 nodes.
const V6 = {
  nodes: [router('R1'), router('R2'), router('R3'), host('checkout', 'checkout'), host('database', 'database'), host('client'), host('dns')],
  links: [
    link('L2', 'R1', 'R2', 10),
    link('L3', 'R1', 'R3', 10),
    link('L4', 'R1', 'dns'),
    link('L5', 'R2', 'checkout'),
    link('L6', 'R3', 'database'),
    link('L7', 'R1', 'client'),
  ],
}
const RING = {
  nodes: [...'ABCDE'].map(router).concat(host('client'), host('shop', 'shop')),
  links: [
    link('1', 'A', 'B'),
    link('2', 'B', 'C'),
    link('3', 'C', 'D'),
    link('4', 'D', 'E'),
    link('5', 'E', 'A'),
    link('6', 'B', 'E'),
    link('7', 'client', 'A'),
    link('8', 'shop', 'C'),
  ],
}
const CHAIN = {
  nodes: Array.from({ length: 40 }, (_, i) => router(`R${i}`)),
  links: Array.from({ length: 39 }, (_, i) => link(`L${i}`, `R${i}`, `R${i + 1}`)),
}

const side = (p, q, r) => Math.sign((q.x - p.x) * (r.y - p.y) - (q.y - p.y) * (r.x - p.x))

function crossings(at, links) {
  let count = 0
  links.forEach((e, i) =>
    links.slice(i + 1).forEach((f) => {
      const [a, b, c, d] = [e.from, e.to, f.from, f.to]
      if (new Set([a, b, c, d]).size < 4) return
      if (side(at[a], at[b], at[c]) * side(at[a], at[b], at[d]) < 0 && side(at[c], at[d], at[a]) * side(at[c], at[d], at[b]) < 0) count++
    }),
  )
  return count
}

for (const [name, { nodes, links }] of Object.entries({ V6, RING, CHAIN })) {
  for (const narrow of [false, true]) {
    test(`${name} ${narrow ? 'narrow' : 'wide'}: every node has its own place and no lines cross`, () => {
      const at = layoutNetwork(nodes, links, { narrow })
      assert.deepEqual(Object.keys(at).sort(), nodes.map((n) => n.id).sort())
      assert.equal(new Set(Object.values(at).map((p) => `${p.x},${p.y}`)).size, nodes.length)
      assert.equal(crossings(at, links), 0)
    })
  }
}

test('the same network gives the same drawing, in any order', () => {
  const first = layoutNetwork(V6.nodes, V6.links)
  assert.deepEqual(layoutNetwork(V6.nodes.toReversed(), V6.links.toReversed()), first)
})

test('traffic runs from left to right, or from top to bottom in a narrow panel', () => {
  const wide = layoutNetwork(V6.nodes, V6.links)
  assert.ok(wide.client.x < wide.checkout.x)
  const narrow = layoutNetwork(V6.nodes, V6.links, { narrow: true })
  assert.ok(narrow.client.y < narrow.database.y)
})

test('an empty network, one node and a node without links', () => {
  assert.deepEqual(layoutNetwork([], []), {})
  assert.deepEqual(layoutNetwork([router('R1')], []), { R1: { x: 0, y: 0 } })
  assert.equal(Object.keys(layoutNetwork([...V6.nodes, host('alone')], V6.links)).length, 8)
})

test('links between the same two nodes bend apart, also when typed in opposite directions', () => {
  const links = [link('1', 'A', 'B'), link('2', 'B', 'A'), link('3', 'B', 'C')]
  const at = { A: { x: 0, y: 0 }, B: { x: 200, y: 0 }, C: { x: 400, y: 0 } }
  const bends = linkBends(links)
  const middle = (l) => linkCurve(at[l.from], at[l.to], bends[l.id]).at(0.5)
  assert.ok(Math.abs(middle(links[0]).y - middle(links[1]).y) > 20)
  assert.deepEqual(middle(links[2]), { x: 300, y: 0 })
})

test('labels of crossing links do not cover each other', () => {
  const at = { A: { x: 0, y: 0 }, B: { x: 400, y: 260 }, C: { x: 0, y: 260 }, D: { x: 400, y: 0 } }
  const links = [link('1', 'A', 'B'), link('2', 'C', 'D')]
  const spots = labelSpots(links, at, linkBends(links), 92)
  assert.ok(Math.abs(spots[1].x - spots[2].x) >= 92 || Math.abs(spots[1].y - spots[2].y) >= 22)
})

test('path flows: each link and direction once, and links crossed both ways are known', () => {
  const hop = (link_id, from_node, to_node) => ({ link_id, from_node, to_node })
  const flows = pathFlows([
    { hops: [hop('L7', 'client', 'R1'), hop('L2', 'R1', 'R2')] },
    { hops: [hop('L2', 'R2', 'R1'), hop('L3', 'R1', 'R3')] },
    { hops: [hop('L2', 'R2', 'R1'), hop('L4', 'R1', 'dns')] },
  ])
  assert.deepEqual(flows.map((f) => `${f.from}>${f.to}${f.both ? ' both' : ''}`), ['client>R1', 'R1>R2 both', 'R2>R1 both', 'R1>R3', 'R1>dns'])
})

test('a faster link is drawn thicker', () => {
  const widths = lineWidths(V6.links)
  assert.ok(widths.L4 > widths.L2)
  assert.equal(new Set(Object.values(lineWidths([link('1', 'A', 'B'), link('2', 'B', 'C')]))).size, 1)
})
