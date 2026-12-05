// Runtime used by client.generated.js. The contract's server URL is "/": same origin
// (in development Vite forwards /api to the back-end, see vite.config.js).

// Thrown for every non-2xx response. `problem` is the ProblemDetails body (with its fixed `code`)
// when the back-end sent application/problem+json, otherwise null.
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

  const search = new URLSearchParams()
  for (const [name, value] of Object.entries(query)) {
    if (value === undefined || value === null) continue
    // Array parameters use style form, explode false in the contract: one comma-separated value.
    search.append(name, Array.isArray(value) ? value.join(',') : String(value))
  }
  const queryString = search.toString()

  const response = await fetch(queryString ? `${url}?${queryString}` : url, {
    method,
    signal,
    headers: {
      Accept: 'application/json, application/problem+json',
      ...(body !== undefined && { 'Content-Type': 'application/json' }),
    },
    body: body === undefined ? undefined : JSON.stringify(body),
  })

  const type = response.headers.get('Content-Type') ?? ''
  const data = type.includes('json') ? await response.json() : null
  if (!response.ok) {
    throw new ApiError(response.status, type.includes('application/problem+json') ? data : null)
  }
  return data
}
