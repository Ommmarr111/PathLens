// Runtime used by client.generated.js, built on axios. The contract's server URL is "/": same origin
// (in development Vite forwards /api to the back-end, see vite.config.js).
import axios from 'axios'
import { expireSession, loadSession } from '../auth/auth.js'
import { isDemo } from '../demo/demo.js'
import { demoAdapter } from '../demo/demoAdapter.js'

const api = axios.create({
  headers: { Accept: 'application/json, application/problem+json' },
})

// Thrown for every non-2xx response. `problem` is the ProblemDetails body (with its fixed `code`)
// when the back-end sent application/problem+json, otherwise null.
// Network errors and cancelled requests are rethrown as axios gives them (no `status`).
export class ApiError extends Error {
  constructor(status, problem) {
    super(problem?.title ?? `HTTP ${status}`)
    this.name = 'ApiError'
    this.status = status
    this.problem = problem
  }
}

export async function request(method, pathTemplate, { path = {}, query = {}, body, accept } = {}, { signal } = {}) {
  const url = pathTemplate.replace(/\{(\w+)\}/g, (_, name) => {
    if (path[name] === undefined || path[name] === null) throw new Error(`Missing path parameter "${name}"`)
    return encodeURIComponent(path[name])
  })

  // Built here, not by axios: array parameters use style form, explode false in the contract
  // (one comma-separated value), while axios would send link_ids[]=L2&link_ids[]=L3.
  const search = new URLSearchParams()
  for (const [name, value] of Object.entries(query)) {
    if (value === undefined || value === null) continue
    search.append(name, Array.isArray(value) ? value.join(',') : String(value))
  }
  const queryString = search.toString()

  // The JSON Web Token from login (FE-9). A real token is plain ASCII; the contract's example token
  // (served by the Prism mock) has a "…", which a browser refuses to put in a header.
  const demo = isDemo()
  const token = demo ? null : loadSession()?.access_token.replace(/[^\x21-\x7e]/g, '')
  const headers = {}
  if (token) headers.Authorization = `Bearer ${token}`
  if (accept) headers.Accept = `${accept}, application/problem+json`

  try {
    const response = await api.request({
      method,
      url: queryString ? `${url}?${queryString}` : url,
      data: body,
      headers,
      signal,
      // Demo mode (FE-7): answered in the browser from the contract's examples.
      adapter: demo ? demoAdapter : undefined,
    })
    return response.data
  } catch (error) {
    const apiError = toApiError(error)
    // The back-end no longer accepts this token (expired, or signed with an old key): sign out.
    // A failed login is also a 401, but with `invalid_credentials`.
    if (token && apiError.status === 401 && apiError.problem?.code !== 'invalid_credentials') expireSession(token)
    throw apiError
  }
}

function toApiError(error) {
  if (!axios.isAxiosError(error) || !error.response) return error
  const { status, data, headers } = error.response
  const isProblem = String(headers['content-type'] ?? '').includes('application/problem+json')
  return new ApiError(status, isProblem ? data : null)
}
