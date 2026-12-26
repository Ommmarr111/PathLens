import {
  getIncident,
  getIncidentEvidence,
  getLinkMetrics,
  getPath,
  getTopology,
  getTopologyHealth,
  listIncidentAnalyses,
  listIncidents,
  listSlaReports,
  listTraceRecords,
} from './client.generated.js'
import { monitoredPaths } from '../lib/monitoring.js'
import { loadTrend } from '../lib/trend.js'
import { usePoll } from './usePoll.js'

// Data hooks for the pages (FE-6). Each returns usePoll's { data, error, loading, updatedAt, refresh }.

// Live data is polled every 5 s (D-030: plain HTTP polling, no WebSockets).
export const LIVE_MS = 5000

// GET /api/topology: changes only when an admin loads another network, so it is loaded once per page.
export const useTopology = () => usePoll((signal) => getTopology({ signal }), { keepOnError: true })

// GET /api/topology/health every 5 s. On failure `data` is null and the map turns grey (contract).
export const useTopologyHealth = () => usePoll((signal) => getTopologyHealth({ signal }), { intervalMs: LIVE_MS })

// GET /api/links/metrics (all links) every 5 s.
export const useLinkMetrics = () => usePoll((signal) => getLinkMetrics({}, { signal }), { intervalMs: LIVE_MS })

// GET /api/paths?from=…&to=…: the path only changes with the topology, so it is loaded once. `path` is
// { from, to }, or null while the topology is loading or when the network has no such path.
export const usePath = (path) =>
  usePoll((signal) => (path ? getPath({ from: path.from, to: path.to }, { signal }) : null), { key: path ? `${path.from}>${path.to}` : '' })

// GET /api/trace-records: default range (last 15 minutes), newest `limit` records (1 to 100).
export const useTraceRecords = (limit = 100) =>
  usePoll((signal) => listTraceRecords({ limit }, { signal }), { key: String(limit) })

// ---------------- Phase 2

const HOUR_MS = 3600 * 1000

// GET /api/incidents every 5 s: incidents opened in the last `hours`, newest first (at most 100).
export const useIncidents = ({ status, hours }) =>
  usePoll(
    (signal) => {
      const end = new Date()
      const start = new Date(end - hours * HOUR_MS)
      return listIncidents({ status, start: start.toISOString(), end: end.toISOString(), limit: 100 }, { signal })
    },
    { intervalMs: LIVE_MS, key: `${status ?? 'all'}|${hours}` },
  )

// One incident with the latest answer of each analyzer, every 5 s: it can still be resolved, and
// answers arrive later. An incident is a record, not a live status, so a failed refresh keeps it
// on screen next to the error.
export const useIncident = (id) =>
  usePoll((signal) => getIncident({ incident_id: id }, { signal }), { intervalMs: LIVE_MS, keepOnError: true, key: id })

// The stored evidence bundle: it never changes once it exists, so it is loaded once.
export const useEvidence = (id, ready) =>
  usePoll((signal) => (ready ? getIncidentEvidence({ incident_id: id }, { signal }) : null), { keepOnError: true, key: `${id}|${ready}` })

// Every stored answer, oldest first. `version` reloads it when a new answer is known to exist; null
// waits (the incident is not loaded yet).
export const useAnalyses = (id, version) =>
  usePoll((signal) => (version === null ? null : listIncidentAnalyses({ incident_id: id }, { signal })), { keepOnError: true, key: `${id}|${version}` })

// The paths whose traffic PathLens watches (lib/monitoring.js), from GET /api/paths, each with what it
// `carries`. Null while `topology` is loading.
export const useMonitoredPaths = (topology) => {
  const wanted = monitoredPaths(topology?.monitoring)
  return usePoll(
    (signal) =>
      topology && Promise.all(wanted.map(async ({ from, to, carries }) => ({ ...(await getPath({ from, to }, { signal })), carries }))),
    { key: topology ? wanted.map((p) => `${p.from}>${p.to}`).join() : 'waiting' },
  )
}

// Uptime and MTTR over a range, with their trend (lib/trend.js), every minute.
export const useTrend = (rangeKey) =>
  usePoll((signal) => loadTrend(rangeKey, signal), { intervalMs: 60_000, key: rangeKey })

// GET /api/sla/reports for a period of UTC days. A stored day never changes.
export const useSlaReport = ({ from, to }) =>
  usePoll((signal) => listSlaReports({ from_day: from, to_day: to }, { signal }), { key: `${from}|${to}` })
