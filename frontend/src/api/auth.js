// Register is NOT in /contracts/openapi.yaml yet. Placeholder until the auth back-end adds it
// (owner: Abdaltwab). The request goes through axios with a fake adapter: nothing is sent over
// the network and it always succeeds, answering in the LoginResponse shape.
// When the real endpoint exists: add it to the contract, run "npm run api:gen", and call the
// generated function instead of this one.
//
// Request body sent now (a proposal for the contract, snake_case like the rest of it):
//   { first_name, last_name, email, password }
import { api, toApiError } from './http.js'

export const REGISTER_PATH = '/api/auth/register'

async function fakeRegisterAdapter(config) {
  const { email } = JSON.parse(config.data)
  return {
    status: 201,
    statusText: 'Created',
    headers: { 'content-type': 'application/json' },
    config,
    request: {},
    // The contract's User has only { username, role }, so the placeholder puts the email in
    // username. Roles are equal for now, so every new user gets "viewer".
    data: { access_token: 'fake-register-token', token_type: 'stub', user: { username: email, role: 'viewer' } },
  }
}

export async function register(body, { signal } = {}) {
  try {
    const response = await api.post(REGISTER_PATH, body, { signal, adapter: fakeRegisterAdapter })
    return response.data
  } catch (error) {
    throw toApiError(error)
  }
}
