// Missing values are shown as "—", never as 0.
const MISSING = '—'
const isMissing = (value) => value === null || value === undefined

export const formatMs = (value) => (isMissing(value) ? MISSING : `${+value.toFixed(3)} ms`)
export const formatPct = (value) => (isMissing(value) ? MISSING : `${+value.toFixed(1)} %`)

// ISO-8601 UTC -> "14:03:21.512 UTC".
export const formatTimeUtc = (iso) => `${new Date(iso).toISOString().slice(11, 23)} UTC`
