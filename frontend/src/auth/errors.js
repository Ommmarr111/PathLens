import { ApiError } from '../api/http.js'

// A short message for a failed login or register request.
export function authErrorMessage(error) {
  if (error instanceof ApiError) {
    if (error.problem?.code === 'invalid_credentials') return 'Wrong username or password.'
    return error.problem?.title ?? `The server answered with an error (HTTP ${error.status}).`
  }
  return 'Cannot reach the server. Check that the back-end is running.'
}
