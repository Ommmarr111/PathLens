// axios adapter for demo mode: answers the API in the browser from the contract's examples, with
// the same shapes and ProblemDetails errors as the back-end. Nothing is sent over the network.
import { AxiosError } from 'axios'
import * as ex from './examples.js'

const delay = (ms) => new Promise((r) => setTimeout(r, ms))

function reply(config, status, data, type = 'application/json') {
  return { status, statusText: String(status), headers: { 'content-type': type }, config, request: {}, data }
}
const problem = (config, status, code, title) =>
  reply(config, status, { title, status, code }, 'application/problem+json')

export async function demoAdapter(config) {
  await delay(120) // a small wait, so loading states are visible as with a real server
  const url = new URL(config.url, window.location.origin)
  const route = `${config.method.toUpperCase()} ${url.pathname}`
  let result
  switch (route) {
    case 'GET /api/health':
      result = reply(config, 200, ex.health)
      break
    case 'GET /api/topology':
      result = reply(config, 200, ex.topology)
      break
    case 'GET /api/topology/health':
      result = reply(config, 200, ex.topologyHealth)
      break
    case 'GET /api/links/metrics':
      result = reply(config, 200, ex.linkMetrics)
      break
    case 'GET /api/trace-records':
      result = reply(config, 200, ex.traceRecords)
      break
    case 'GET /api/paths': {
      const { from, to } = Object.fromEntries(url.searchParams)
      result =
        from === ex.path.from && to === ex.path.to
          ? reply(config, 200, ex.path)
          : problem(config, 422, 'no_path', 'No path (demo data has only checkout → database)')
      break
    }
    case 'POST /api/auth/login': {
      const { username } = JSON.parse(config.data ?? '{}')
      result = reply(config, 200, { ...ex.loginResponse, user: { ...ex.loginResponse.user, username: username || 'demo' } })
      break
    }
    default:
      result = problem(config, 404, 'internal_error', 'Not available in demo mode')
  }
  // Same as axios' default: anything outside 2xx rejects.
  if (result.status >= 300) {
    throw new AxiosError(`Request failed with status code ${result.status}`, AxiosError.ERR_BAD_RESPONSE, config, {}, result)
  }
  return result
}
