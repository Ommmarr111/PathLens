// npm test (node --test): what is watched comes from the loaded network, never from fixed names (D-091).
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { nodeRows } from './health.js'
import { impactOf } from './impact.js'
import { mainPath, monitoredPaths } from './monitoring.js'

const v6 = {
  monitoring: { service: 'checkout', service_node: 'checkout', client_node: 'client', database_node: 'database', dns_node: 'dns' },
  nodes: [
    { id: 'R1', services: [] },
    { id: 'checkout', services: ['checkout'] },
    { id: 'database', services: ['database'] },
    { id: 'client', services: [] },
  ],
}
const SHOP = { service: 'orders', service_node: 'web1', client_node: 'desk', database_node: 'sql1', dns_node: 'ns1' }
const ends = (paths) => paths.map((p) => `${p.from}>${p.to}`)

test('the watched paths use the names of the network', () => {
  assert.deepEqual(ends(monitoredPaths(v6.monitoring)), ['client>checkout', 'checkout>database', 'checkout>dns'])
  assert.deepEqual(ends(monitoredPaths(SHOP)), ['desk>web1', 'web1>sql1', 'web1>ns1'])
  assert.equal(monitoredPaths(SHOP)[0].carries, 'requests to orders')
})

test('the database and the DNS server are optional', () => {
  const bare = { ...SHOP, database_node: null, dns_node: null }
  assert.deepEqual(ends(monitoredPaths(bare)), ['desk>web1'])
  assert.deepEqual(ends([mainPath(bare)]), ['desk>web1'])
})

test('the database on the node of the service has no path', () => {
  assert.deepEqual(ends(monitoredPaths({ ...SHOP, database_node: 'web1' })), ['desk>web1', 'web1>ns1'])
})

test('a network without a watched service has no paths', () => {
  assert.deepEqual(monitoredPaths(null), [])
  assert.equal(mainPath(undefined), null)
})

test('the main path is the one of the database calls', () => {
  assert.deepEqual(ends([mainPath(SHOP)]), ['web1>sql1'])
})

test('nodes get their role from the network, not from their names', () => {
  const nodes = ['desk', 'web1', 'sql1', 'ns1'].map((id) => ({ id, type: 'host', services: [], interfaces: [] }))
  const roles = nodeRows({ nodes, links: [], monitoring: SHOP }, null).map((n) => n.role)
  assert.deepEqual(roles, ['client', undefined, 'database', 'dns'])
})

test('the impact of a link names what each crossed path carries', () => {
  const [requests, calls] = monitoredPaths(v6.monitoring)
  const paths = [
    { ...requests, links: ['L7', 'L2', 'L5'], hops: [{ to_node: 'R1' }, { to_node: 'R2' }, { to_node: 'checkout' }] },
    { ...calls, links: ['L5', 'L2', 'L3', 'L6'], hops: [{ to_node: 'R2' }, { to_node: 'R1' }, { to_node: 'R3' }, { to_node: 'database' }] },
  ]
  const impact = impactOf({ kind: 'link', id: 'L3' }, paths, v6)
  assert.deepEqual(impact.paths.map((p) => [p.carries, p.affected]), [['requests to checkout', false], ['database calls', true]])
  assert.deepEqual(impact.services, ['checkout', 'database'])
})
