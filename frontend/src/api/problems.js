import { ApiError } from './http.js'

// One sentence per ProblemCode in the contract (enum ProblemCode).
const MESSAGES = {
  validation_failed: 'The request was not valid.',
  invalid_time_range: 'The time range is not valid.',
  invalid_credentials: 'Wrong email or password.',
  unauthorized: 'Your session has ended. Sign in again.',
  forbidden: 'Your role does not allow this. It needs an admin.',
  unknown_node: 'That node is not in the topology.',
  unknown_link: 'That link is not in the topology.',
  unknown_trace: 'Trace not found yet. A very recent trace may need a few seconds.',
  unknown_incident: 'This incident does not exist.',
  evidence_not_ready: 'The evidence for this incident has not been collected yet. Try again in a minute.',
  no_path: 'There is no path between these nodes.',
  topology_not_loaded: 'The back-end has not loaded the topology.',
  internal_error: 'The back-end hit an internal error.',
  upstream_error: 'A data source (Prometheus or Tempo) answered with an error.',
  upstream_unavailable: 'A data source (Prometheus or Tempo) is unavailable.',
  platform_db_unavailable: 'The platform database is unavailable.',
  upstream_timeout: 'A data source (Prometheus or Tempo) did not answer in time.',
}

// Any error from the API client -> a short message for the page.
export function problemMessage(error) {
  if (!error) return ''
  if (error instanceof ApiError) {
    return MESSAGES[error.problem?.code] ?? error.problem?.title ?? `The back-end answered with an error (HTTP ${error.status}).`
  }
  if (error.name === 'CanceledError' || error.name === 'AbortError') return 'The back-end did not answer in time.'
  return 'Cannot reach the back-end. Check that it is running.'
}

// The problems of a refused topology file, one sentence each; empty for any other error.
export const fileProblems = (error) => (error instanceof ApiError ? error.problem?.errors?.content : null) ?? []

export const problemCode = (error) => (error instanceof ApiError ? error.problem?.code ?? null : null)
