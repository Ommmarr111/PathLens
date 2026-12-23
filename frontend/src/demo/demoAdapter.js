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

// Phase 2 answers are loaded with the first request that needs them (the evidence bundle is large).
async function phase2Reply(config, url, route) {
  const demo = await import('./phase2.js')
  const answer = demo.answer(route, url, config.data)
  if (!answer) return problem(config, 404, 'internal_error', 'Not available in demo mode')
  if (answer.csv) return reply(config, 200, answer.csv, 'text/csv')
  return answer.code ? problem(config, answer.status, answer.code, answer.title) : reply(config, 200, answer.body)
}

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
      const path = ex.paths.find((p) => p.from === from && p.to === to)
      result = path ? reply(config, 200, path) : problem(config, 422, 'no_path', 'No path (not in the demo data)')
      break
    }
    case 'POST /api/auth/login': {
      const { username } = JSON.parse(config.data ?? '{}')
      result = reply(config, 200, { ...ex.loginResponse, user: { ...ex.loginResponse.user, username: username || 'demo' } })
      break
    }
    default:
      result = await phase2Reply(config, url, route)
  }
  // Same as axios' default: anything outside 2xx rejects.
  if (result.status >= 300) {
    throw new AxiosError(`Request failed with status code ${result.status}`, AxiosError.ERR_BAD_RESPONSE, config, {}, result)
  }
  return result
}
