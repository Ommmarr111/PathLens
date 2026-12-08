import { useEffect, useState } from 'react'
import { getHealth } from './client.generated.js'

const POLL_MS = 5000

// Polls GET /api/health every 5 s. Returns { health, error }: `health` is the last response, or null
// while loading or after a failed request (so the UI shows "unknown", never an old "ok").
// The next request starts only after the previous one ends, a request is cancelled after 5 s,
// and polling pauses while the browser tab is hidden.
export function useHealth() {
  const [state, setState] = useState({ health: null, error: null })

  useEffect(() => {
    let stopped = false
    let inFlight = false
    let timer
    let controller

    async function poll() {
      if (stopped || inFlight || document.hidden) return
      inFlight = true
      controller = new AbortController()
      const timeout = setTimeout(() => controller.abort(), POLL_MS)
      try {
        const health = await getHealth({ signal: controller.signal })
        if (!stopped) setState({ health, error: null })
      } catch (error) {
        if (!stopped) setState({ health: null, error })
      } finally {
        clearTimeout(timeout)
        inFlight = false
        if (!stopped && !document.hidden) timer = setTimeout(poll, POLL_MS)
      }
    }

    function onVisibilityChange() {
      if (document.hidden) return
      clearTimeout(timer)
      poll()
    }

    poll()
    document.addEventListener('visibilitychange', onVisibilityChange)
    return () => {
      stopped = true
      clearTimeout(timer)
      controller?.abort()
      document.removeEventListener('visibilitychange', onVisibilityChange)
    }
  }, [])

  return state
}
