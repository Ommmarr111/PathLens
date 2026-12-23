// DEMO DATA for the Phase 2 endpoints. The incident, its evidence bundle and both answers are the
// examples in /contracts/ai/examples (copied to this folder). The contract has no example for daily
// rows, so uptime and SLA numbers are made up here. None of this is a lab result.
// The examples' day (2027-02-10) is moved to yesterday, so the period filters make sense.
import { addDays, eachDay, lastDays, toDay } from '../lib/days.js'
import aiResult from './analysis-ai.json'
import rulesResult from './analysis-rules.json'
import exampleBundle from './evidence-bundle.json'

const yesterday = lastDays(1).to
const moved = (value) => JSON.parse(JSON.stringify(value).replaceAll('2027-02-10', yesterday))
const bundle = moved(exampleBundle)

const analysis = (result) => ({
  analysis_id: `inc-0001-${result.analyzer.kind}-1`,
  incident_id: 'inc-0001',
  bundle_id: result.bundle_id,
  analyzer_kind: result.analyzer.kind,
  valid: true,
  errors: [],
  result,
  raw_output: null,
  stored_at: result.produced_at,
})
const latest = { rules: analysis(moved(rulesResult)), ai: analysis(moved(aiResult)) }
const top = latest.rules.result.suspects[0]

const incident = {
  incident_id: 'inc-0001',
  affected_service: 'checkout',
  symptom: bundle.incident.symptom,
  status: 'resolved',
  opened_at: bundle.incident.opened_at,
  resolved_at: `${yesterday}T14:08:01Z`,
  duration_s: 139,
  detector: { name: 'static', version: '1' },
  top_suspect: { analyzer_kind: 'rules', kind: top.kind, id: top.id, layer: top.layer, confidence: top.confidence },
}
const opened = Date.parse(incident.opened_at)
const resolved = Date.parse(incident.resolved_at)

// Made-up downtime in seconds and incidents for the days before the example incident.
const DAYS = { 1: [139, 1], 3: [62, 1], 6: [0, 0], 9: [411, 2], 14: [95, 1], 15: null, 22: [240, 1] }
function slaDay(day) {
  const ago = Math.round((Date.parse(toDay(Date.now())) - Date.parse(day)) / 86400000)
  const entry = ago in DAYS ? DAYS[ago] : [0, 0]
  if (!entry) return { day, uptime_pct: null, uptime_status: 'no_data', probe_samples: 0, incidents_opened: 0, incidents_resolved: 0, mttr_s: null }
  const [down, count] = entry
  return {
    day,
    uptime_pct: +((1 - down / 86400) * 100).toFixed(3),
    uptime_status: 'ok',
    probe_samples: 86400,
    incidents_opened: count,
    incidents_resolved: count,
    mttr_s: count ? +(down / count).toFixed(3) : null,
  }
}

function slaReport(url) {
  const from = url.searchParams.get('from_day')
  const to = url.searchParams.get('to_day')
  // The made-up history starts 60 days ago, as if PathLens was installed then.
  const start = addDays(toDay(Date.now()), -60)
  const days = eachDay(from, to).filter((d) => d >= start && d <= yesterday).map(slaDay)
  const withData = days.filter((d) => d.uptime_pct !== null)
  const sum = (field) => days.reduce((total, d) => total + d[field], 0)
  const resolvedCount = sum('incidents_resolved')
  const uptime = withData.length ? +(withData.reduce((t, d) => t + d.uptime_pct, 0) / withData.length).toFixed(3) : null
  return {
    service: 'checkout',
    from_day: from,
    to_day: to,
    sla_target_pct: 99.9,
    total: {
      uptime_pct: uptime,
      uptime_status: withData.length ? 'ok' : 'no_data',
      days_with_data: withData.length,
      incidents_opened: sum('incidents_opened'),
      incidents_resolved: resolvedCount,
      mttr_s: resolvedCount ? +(days.reduce((t, d) => t + (d.mttr_s ?? 0) * d.incidents_resolved, 0) / resolvedCount).toFixed(3) : null,
      met: uptime === null ? null : uptime >= 99.9,
    },
    days,
  }
}

function csvOf(report) {
  const columns = ['day', 'service', 'uptime_pct', 'uptime_status', 'probe_samples', 'incidents_opened', 'incidents_resolved', 'mttr_s']
  const lines = report.days.map((d) => columns.map((c) => (c === 'service' ? report.service : (d[c] ?? ''))).join(','))
  return `${[columns.join(','), ...lines].join('\r\n')}\r\n`
}

function rangeOf(url, defaultHours) {
  const end = url.searchParams.get('end') ?? new Date().toISOString()
  const start = url.searchParams.get('start') ?? new Date(Date.parse(end) - defaultHours * 3600000).toISOString()
  return { start, end, from: Date.parse(start), to: Date.parse(end) }
}

// { body } for 200, { csv } for a file, { status, code, title } for a problem, null when unknown.
export function answer(route, url, data) {
  if (route === 'GET /api/incidents') {
    const status = url.searchParams.get('status')
    const { from, to } = rangeOf(url, 24)
    const match = (!status || status === incident.status) && opened >= from && opened <= to
    return { body: { incidents: match ? [incident] : [], truncated: false } }
  }
  if (route === 'GET /api/uptime') {
    const { start, end, from, to } = rangeOf(url, 24)
    const down = Math.max(0, Math.min(to, resolved) - Math.max(from, opened)) / 1000
    const samples = Math.round((to - from) / 1000)
    return { body: { service: 'checkout', start, end, uptime_pct: +((1 - down / samples) * 100).toFixed(3), probe_samples: samples, status: 'ok' } }
  }
  if (route === 'GET /api/mttr') {
    const { start, end, from, to } = rangeOf(url, 168)
    const hit = resolved >= from && resolved <= to
    return { body: { service: 'checkout', start, end, mttr_s: hit ? incident.duration_s : null, incident_count: hit ? 1 : 0, open_count: 0 } }
  }
  if (route === 'GET /api/sla/reports') return { body: slaReport(url) }
  if (route === 'GET /api/sla/reports/export') return { csv: csvOf(slaReport(url)) }
  if (route === 'POST /api/analysis') return { body: latest[JSON.parse(data).analyzer] }

  const [, id, part] = route.match(/^GET \/api\/incidents\/([^/]+)(?:\/(evidence|analyses))?$/) ?? []
  if (!id) return null
  if (id !== incident.incident_id) return { status: 404, code: 'unknown_incident', title: 'Incident not found' }
  if (part === 'evidence') return { body: bundle }
  if (part === 'analyses') return { body: { analyses: [latest.rules, latest.ai] } }
  return { body: { ...incident, evidence_ready: true, latest_analyses: latest } }
}
