import { z } from 'zod'

// LoginRequest in the contract: username and password, both required, at least 1 character.
export const loginSchema = z.object({
  username: z.string().min(1, 'Enter your username'),
  password: z.string().min(1, 'Enter your password'),
})

// Register is not in the contract yet (see src/api/auth.js). Same fields as LoginRequest, plus a
// confirmation that stays in the browser. Add the real rules when the auth back-end defines them.
export const registerSchema = loginSchema
  .extend({ confirmPassword: z.string().min(1, 'Repeat your password') })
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
