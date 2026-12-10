// Runtime used by client.generated.js, built on axios. The contract's server URL is "/": same origin
// (in development Vite forwards /api to the back-end, see vite.config.js).
import axios from 'axios'
import { isDemo } from '../demo/demo.js'
import { demoAdapter } from '../demo/demoAdapter.js'

export const api = axios.create({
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

export async function request(method, pathTemplate, { path = {}, query = {}, body } = {}, { signal } = {}) {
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

  try {
    const response = await api.request({
      method,
      url: queryString ? `${url}?${queryString}` : url,
      data: body,
      signal,
      // Demo mode (FE-7): answered in the browser from the contract's examples.
      adapter: isDemo() ? demoAdapter : undefined,
    })
    return response.data
  } catch (error) {
    throw toApiError(error)
  }
}

export function toApiError(error) {
  if (!axios.isAxiosError(error) || !error.response) return error
  const { status, data, headers } = error.response
  const isProblem = String(headers['content-type'] ?? '').includes('application/problem+json')
  return new ApiError(status, isProblem ? data : null)
}
