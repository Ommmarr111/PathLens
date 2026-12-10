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
