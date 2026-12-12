import { useCallback, useEffect, useRef, useState } from 'react'

// Longer than the back-end's own upstream timeouts (Prometheus 5 s, Tempo 10 s), so its 504
// `upstream_timeout` answer arrives instead of the request being cancelled first.
const TIMEOUT_MS = 12000

// Loads data with `fetcher(signal)` and, when `intervalMs` is set, reloads it on that interval.
// Returns { data, error, loading, updatedAt, refresh }.
//
// - The next request starts only after the previous one ends; each request is cancelled after 12 s.
// - Polling pauses while the browser tab is hidden and resumes at once when it is shown again.
// - `keepOnError: false` (default) clears `data` when a request fails, so a live status never
//   stays green after the back-end stopped answering (Unknown is never green). Static data such
//   as the topology can keep the last good answer with `keepOnError: true`.
// - `key` restarts loading when it changes (for example a new time range).
export function usePoll(fetcher, { intervalMs = 0, keepOnError = false, key = '' } = {}) {
  const [state, setState] = useState({ data: null, error: null, loading: true, updatedAt: null })
  const fetcherRef = useRef(fetcher)
  const runRef = useRef(() => {})

  useEffect(() => {
    fetcherRef.current = fetcher
  })

  useEffect(() => {
    let stopped = false
    let inFlight = false
    let timer
    let controller

    async function run() {
      if (stopped || inFlight) return
      clearTimeout(timer)
      inFlight = true
      controller = new AbortController()
      const timeout = setTimeout(() => controller.abort(), TIMEOUT_MS)
      setState((s) => ({ ...s, loading: true }))
      try {
        const data = await fetcherRef.current(controller.signal)
        if (!stopped) setState({ data, error: null, loading: false, updatedAt: new Date() })
      } catch (error) {
        if (!stopped) setState((s) => ({ data: keepOnError ? s.data : null, error, loading: false, updatedAt: s.updatedAt }))
      } finally {
        clearTimeout(timeout)
        inFlight = false
        if (!stopped && intervalMs && !document.hidden) timer = setTimeout(run, intervalMs)
      }
    }
    runRef.current = run

    function onVisibilityChange() {
      if (!document.hidden && intervalMs) run()
    }

    run()
    document.addEventListener('visibilitychange', onVisibilityChange)
    return () => {
      stopped = true
      clearTimeout(timer)
      controller?.abort()
      document.removeEventListener('visibilitychange', onVisibilityChange)
    }
  }, [intervalMs, keepOnError, key])

  const refresh = useCallback(() => runRef.current(), [])
  return { ...state, refresh }
}
