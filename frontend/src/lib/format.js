// Missing values are shown as "—", never as 0.
export const MISSING = '—'
export const isMissing = (value) => value === null || value === undefined

export const formatMs = (value) => (isMissing(value) ? MISSING : `${+value.toFixed(3)} ms`)
export const formatPct = (value) => (isMissing(value) ? MISSING : `${+value.toFixed(1)} %`)
export const formatRate = (value) => (isMissing(value) ? MISSING : `${+value.toFixed(2)} /s`)

// Bits per second -> "8.4 Mbps" / "950 kbps".
export function formatBps(value) {
  if (isMissing(value)) return MISSING
  if (value >= 1e6) return `${+(value / 1e6).toFixed(2)} Mbps`
  if (value >= 1e3) return `${+(value / 1e3).toFixed(1)} kbps`
  return `${Math.round(value)} bps`
}

// ISO-8601 UTC -> "14:03:21.512 UTC".
export const formatTimeUtc = (iso) => `${new Date(iso).toISOString().slice(11, 23)} UTC`

// ISO-8601 UTC -> "2027-02-10 14:05:42 UTC".
export const formatDateTimeUtc = (iso) => (isMissing(iso) ? MISSING : `${new Date(iso).toISOString().slice(0, 19).replace('T', ' ')} UTC`)

// Uptime in percent, up to 3 decimals. Rounded down: 99.9996 % is not 100 %.
export const formatUptime = (value) => (isMissing(value) ? MISSING : `${+(Math.floor(value * 1000 + 1e-6) / 1000).toFixed(3)} %`)

// Seconds -> "42 s", "2 min 19 s", "3 h 5 min", "2 d 4 h".
export function formatDuration(seconds) {
  if (isMissing(seconds)) return MISSING
  if (seconds < 60) return `${+seconds.toFixed(1)} s`
  const s = Math.round(seconds)
  const pair = (big, bigUnit, small, smallUnit) => `${big} ${bigUnit}${small ? ` ${small} ${smallUnit}` : ''}`
  if (s < 3600) return pair(Math.floor(s / 60), 'min', s % 60, 's')
  if (s < 86400) return pair(Math.floor(s / 3600), 'h', Math.floor((s % 3600) / 60), 'min')
  return pair(Math.floor(s / 86400), 'd', Math.floor((s % 86400) / 3600), 'h')
}

// Analyzer confidence, 0 to 1 -> "82 %".
export const formatConfidence = (value) => (isMissing(value) ? MISSING : `${Math.round(value * 100)} %`)

// Link capacity: 100 Mbps, 1 Gbps.
export const formatCapacity = (mbps) => (mbps >= 1000 ? `${mbps / 1000} Gbps` : `${mbps} Mbps`)
