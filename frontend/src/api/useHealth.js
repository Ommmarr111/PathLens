import { getHealth } from './client.generated.js'
import { usePoll } from './usePoll.js'

// GET /api/health every 5 s. Returns { health, error }: `health` is null while loading or after a
// failed request, so the pills show "unknown", never an old "ok".
export function useHealth() {
  const { data, error } = usePoll((signal) => getHealth({ signal }), { intervalMs: 5000 })
  return { health: data, error }
}
