// UTC days as "yyyy-MM-dd", the form of from_day / to_day in the contract.
const DAY_MS = 24 * 3600 * 1000

export const toDay = (time) => new Date(time).toISOString().slice(0, 10)
export const addDays = (day, n) => toDay(Date.parse(day) + n * DAY_MS)
export const daysBetween = (from, to) => Math.round((Date.parse(to) - Date.parse(from)) / DAY_MS) + 1

// The last `n` UTC days that have ended. Today has no SLA row yet (contract: "Today is not included").
export function lastDays(n) {
  const to = addDays(toDay(Date.now()), -1)
  return { from: addDays(to, 1 - n), to }
}

export function eachDay(from, to) {
  return Array.from({ length: daysBetween(from, to) }, (_, i) => addDays(from, i))
}
