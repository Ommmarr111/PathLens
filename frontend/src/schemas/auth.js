import { z } from 'zod'

// People sign in and register with their email.
const email = z.string().trim().min(1, 'Enter your email').pipe(z.email('Enter a valid email address'))

// LoginRequest in the contract is { username, password }, both non-empty strings. The email is sent
// as `username` (see pages/auth/LoginPage.jsx), so the contract does not change.
export const loginSchema = z.object({
  email,
  password: z.string().min(1, 'Enter your password'),
})

// Register is not in the contract yet (see src/api/auth.js). Placeholder rules until the auth
// back-end defines them: names 1 to 50 characters, a standard email format check. The
// confirmation stays in the browser.
const name = (what) =>
  z.string().trim().min(1, `Enter your ${what}`).max(50, `Use at most 50 characters`)

export const registerSchema = z
  .object({
    firstName: name('first name'),
    lastName: name('last name'),
    email,
    password: z.string().min(1, 'Enter a password'),
    confirmPassword: z.string().min(1, 'Confirm your password'),
  })
  .refine((v) => v.password === v.confirmPassword, {
    message: 'Passwords do not match',
    path: ['confirmPassword'],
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
