import { getLinkMetrics, getPath, getTopology, getTopologyHealth, listTraceRecords } from './client.generated.js'
import { usePoll } from './usePoll.js'

// Data hooks for the pages (FE-6). Each returns usePoll's { data, error, loading, updatedAt, refresh }.

// Live data is polled every 5 s (D-030: plain HTTP polling, no WebSockets).
export const LIVE_MS = 5000

// The demo path of Phase 1: checkout -> database.
export const DEMO_PATH = { from: 'checkout', to: 'database' }

// GET /api/topology: static, so the last good answer is kept if a reload fails.
export const useTopology = () => usePoll((signal) => getTopology({ signal }), { keepOnError: true })

// GET /api/topology/health every 5 s. On failure `data` is null and the map turns grey (contract).
export const useTopologyHealth = () => usePoll((signal) => getTopologyHealth({ signal }), { intervalMs: LIVE_MS })

// GET /api/links/metrics (all links) every 5 s.
export const useLinkMetrics = () => usePoll((signal) => getLinkMetrics({}, { signal }), { intervalMs: LIVE_MS })

// GET /api/paths?from=…&to=…: the path only changes with the topology, so it is loaded once.
export const usePath = ({ from, to } = DEMO_PATH) =>
  usePoll((signal) => getPath({ from, to }, { signal }), { keepOnError: true, key: `${from}>${to}` })

// GET /api/trace-records: default range (last 15 minutes), newest `limit` records (1 to 100).
export const useTraceRecords = (limit = 100) =>
  usePoll((signal) => listTraceRecords({ limit }, { signal }), { key: String(limit) })
