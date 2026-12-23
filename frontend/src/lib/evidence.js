import { formatDuration, formatMs, formatPct, formatRate, isMissing, MISSING } from './format.js'

// Evidence trail (FE-14, addition A2): turns the JSON Pointers a suspect cites
// (contracts/ai/analysis-result.schema.json) into the values of the evidence bundle.

// RFC 6901. Returns undefined when the bundle has no such value.
export function resolvePointer(document, pointer) {
  if (typeof pointer !== 'string' || !pointer.startsWith('/')) return undefined
  return pointer
    .slice(1)
    .split('/')
    .map((key) => key.replaceAll('~1', '/').replaceAll('~0', '~'))
    .reduce((node, key) => (node !== null && typeof node === 'object' && Object.hasOwn(node, key) ? node[key] : undefined), document)
}

const NAMES = {
  latency_ms: 'Round-trip time',
  loss_pct: 'Packet loss',
  util_pct: 'Utilisation',
  qdisc_drops_per_s: 'Queue drops',
  cpu_pct: 'CPU (of one core)',
  mem_bytes: 'Memory',
  container_up: 'Container running',
  reachability: 'Reachability',
  health: 'Link health',
  measured_at: 'Measured at',
  success_pct: 'Answered',
  duration_ms: 'Duration',
  lookup_ms: 'Lookup time',
  client_ms: 'Whole call (client_ms)',
  server_ms: 'Inside the database (server_ms)',
  outside_db_ms: 'Outside the database (outside_db_ms)',
}
const words = (key) => NAMES[key] ?? key.replaceAll('_', ' ')

// What the value belongs to: "L3 · R1:eth1 → R3", "database", "DB calls checkout → database".
function subjectOf(bundle, [section, index, part, partIndex]) {
  const item = bundle[section]?.[index]
  if (section === 'links' && item) {
    const sub = item[part]?.[partIndex]
    if (part === 'probes' && sub) return `${item.link_id} · probe ${sub.src_if} → ${sub.dst}`
    if (part === 'utilisation' && sub) return `${item.link_id} · ${sub.from_node} → ${sub.to_node}`
    return item.link_id
  }
  if (section === 'nodes' && item) return item.node_id
  if (section === 'db_calls') return `DB calls ${bundle.db_calls.from} → ${bundle.db_calls.to}`
  if (section === 'service_probes' && index === 'http_uptime') return 'HTTP uptime probe'
  if (section === 'service_probes' && index === 'dns') return 'DNS probe'
  return section
}

function formatterFor(key) {
  if (key === 'container_up') return (v) => (isMissing(v) ? MISSING : `${+(v * 100).toFixed(1)} % of the time`)
  if (key === 'mem_bytes') return (v) => (isMissing(v) ? MISSING : `${+(v / 1e6).toFixed(1)} MB`)
  if (key.endsWith('_per_s')) return formatRate
  if (key.endsWith('_ms')) return formatMs
  if (key.endsWith('_pct')) return formatPct
  if (key.endsWith('_s')) return formatDuration
  return (v) => (isMissing(v) ? MISSING : String(v))
}

const isObject = (v) => v !== null && typeof v === 'object' && !Array.isArray(v)
const isSignal = (v) => isObject(v) && 'baseline' in v && 'current' in v && !isObject(v.baseline)
const isStats = (v) => isObject(v) && isObject(v.baseline) && isObject(v.current)

// Rows { name, before, during, worst, note } for one value of the bundle.
function rowsOf(key, value) {
  const format = formatterFor(key)
  if (isSignal(value)) {
    return [
      {
        name: words(key),
        before: format(value.baseline),
        during: format(value.current),
        worst: format(value.max),
        note: value.status === 'ok' ? '' : value.status,
      },
    ]
  }
  if (isStats(value)) {
    return ['p50', 'p95'].map((p) => ({
      name: `${words(key)}, ${p}`,
      before: format(value.baseline[p]),
      during: format(value.current[p]),
      worst: p === 'p50' ? MISSING : format(value.current.max),
      note: value.current.count === 0 ? 'no values' : '',
    }))
  }
  if (isObject(value)) {
    if ('status' in value) {
      return [{ name: words(key), during: [value.status, ...(value.reasons ?? [])].join(', '), note: '' }]
    }
    // A pointer to a group, such as /service_probes/dns: every measured value in it.
    return Object.entries(value).flatMap(([k, v]) => (isSignal(v) || isStats(v) ? rowsOf(k, v) : []))
  }
  return [{ name: words(key), during: Array.isArray(value) ? value.join(', ') : format(value), note: '' }]
}

// One cited value -> { subject, rows }, or null when the pointer leads nowhere in this bundle.
export function describeEvidence(bundle, pointer) {
  const value = resolvePointer(bundle, pointer)
  if (value === undefined) return null
  const parts = pointer.slice(1).split('/')
  const rows = rowsOf(parts.at(-1), value)
  return rows.length ? { subject: subjectOf(bundle, parts), rows } : null
}
