import { getMttr, getUptime, listSlaReports } from '../api/client.generated.js'
import { eachDay, lastDays } from './days.js'

// Data of the Uptime / MTTR page (FE-12). The contract has no time-series endpoint for uptime or
// MTTR, so the trend is made of the same two endpoints asked once per slice of the range.
// /api/uptime reads Prometheus, which keeps 7 days: 30 days come from the daily SLA rows instead.
const HOUR_MS = 3600 * 1000

export const RANGES = {
  '24h': { label: 'Last 24 hours', hours: 24, slices: 12, slice: '2 hours' },
  '7d': { label: 'Last 7 days', hours: 7 * 24, slices: 14, slice: '12 hours' },
  '30d': { label: 'Last 30 days', days: 30, slice: 'day' },
}

const utc = (time) => new Date(time).toISOString().slice(5, 16).replace('T', ' ')

// Returns { uptime, mttr, points }.
//   uptime: { pct, samples, status, error }   mttr: { seconds, resolved, open, error }
//   points: [{ key, label, title, uptime, mttr }] oldest first; null where there is no value.
export function loadTrend(rangeKey, signal) {
  const range = RANGES[rangeKey]
  return range.days ? fromDays(range, signal) : fromSlices(range, signal)
}

// Uptime needs Prometheus and MTTR the platform database: if one is down, the other is still shown.
async function settle(promise) {
  try {
    return { data: await promise, error: null }
  } catch (error) {
    return { data: null, error }
  }
}

async function fromSlices({ hours, slices, slice }, signal) {
  const end = Date.now()
  const step = (hours * HOUR_MS) / slices
  const span = (start, stop) => ({ start: new Date(start).toISOString(), end: new Date(stop).toISOString() })
  const both = (params) => Promise.all([settle(getUptime(params, { signal })), settle(getMttr(params, { signal }))])

  // The whole range first: if both sources fail there, the slices are not asked for.
  const [uptime, mttr] = await both(span(end - hours * HOUR_MS, end))
  if (uptime.error && mttr.error) throw uptime.error

  const starts = Array.from({ length: slices }, (_, i) => end - (slices - i) * step)
  const parts = await Promise.all(
    starts.map((start) => {
      const params = span(start, start + step)
      return Promise.all([
        uptime.error ? null : settle(getUptime(params, { signal })),
        mttr.error ? null : settle(getMttr(params, { signal })),
      ])
    }),
  )
  // A slice that failed is reported, so its gap in the chart is not read as "no data".
  const failed = (i) => parts.map((p) => p[i]?.error).find(Boolean) ?? null

  return {
    uptime: { pct: uptime.data?.uptime_pct ?? null, samples: uptime.data?.probe_samples ?? null, status: uptime.data?.status, error: uptime.error ?? failed(0) },
    mttr: {
      seconds: mttr.data?.mttr_s ?? null,
      resolved: mttr.data?.incident_count ?? null,
      open: mttr.data?.open_count ?? null,
      error: mttr.error ?? failed(1),
    },
    points: starts.map((start, i) => ({
      key: String(start),
      // Two slices a day in the 7-day range: the day is written once.
      label: hours > 24 ? (i % 2 ? '' : utc(start).slice(0, 5)) : utc(start).slice(6),
      title: `${utc(start)} + ${slice} (UTC)`,
      uptime: parts[i][0]?.data?.uptime_pct ?? null,
      mttr: parts[i][1]?.data?.mttr_s ?? null,
    })),
  }
}

async function fromDays({ days }, signal) {
  const { from, to } = lastDays(days)
  const report = await listSlaReports({ from_day: from, to_day: to }, { signal })
  return {
    uptime: {
      pct: report.total.uptime_pct,
      samples: report.days.reduce((sum, d) => sum + d.probe_samples, 0),
      status: report.total.uptime_status,
      error: null,
    },
    mttr: { seconds: report.total.mttr_s, resolved: report.total.incidents_resolved, open: null, error: null },
    points: dayPoints(from, to, report.days),
  }
}

// One point per day of the period; a day without a stored row has no value.
export function dayPoints(from, to, rows) {
  const byDay = new Map(rows.map((r) => [r.day, r]))
  return eachDay(from, to).map((day) => ({
    key: day,
    label: day.slice(5),
    title: `${day} (UTC)`,
    uptime: byDay.get(day)?.uptime_pct ?? null,
    mttr: byDay.get(day)?.mttr_s ?? null,
  }))
}
