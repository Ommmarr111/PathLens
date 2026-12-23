import { z } from 'zod'

// People sign in with their email.
const email = z.string().trim().min(1, 'Enter your email').pipe(z.email('Enter a valid email address'))

// LoginRequest in the contract is { username, password }, both non-empty strings. The email is sent
// as `username` (see pages/auth/LoginPage.jsx), so the contract does not change.
export const loginSchema = z.object({
  email,
  password: z.string().min(1, 'Enter your password'),
})

// Zod result -> { field: first message }, for showing one message under each input.
export function fieldErrors(result) {
  const errors = {}
  for (const issue of result.error?.issues ?? []) {
    const field = issue.path[0]
    if (field !== undefined && !errors[field]) errors[field] = issue.message
  }
  return errors
}
