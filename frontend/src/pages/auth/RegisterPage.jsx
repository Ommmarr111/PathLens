import { useState } from 'react'
import { Link } from 'react-router'
import { register } from '../../api/auth.js'
import { useAuth } from '../../auth/auth.js'
import { authErrorMessage } from '../../auth/errors.js'
import AuthCard from '../../components/AuthCard.jsx'
import TextField from '../../components/TextField.jsx'
import { fieldErrors, registerSchema } from '../../schemas/auth.js'

export default function RegisterPage() {
  const { signIn } = useAuth()
  const [form, setForm] = useState({ firstName: '', lastName: '', email: '', password: '', confirmPassword: '' })
  const [errors, setErrors] = useState({})
  const [formError, setFormError] = useState('')
  const [busy, setBusy] = useState(false)

  const onChange = (e) => setForm({ ...form, [e.target.name]: e.target.value })

  async function onSubmit(e) {
    e.preventDefault()
    const result = registerSchema.safeParse(form)
    setErrors(fieldErrors(result))
    setFormError('')
    if (!result.success) return
    setBusy(true)
    try {
      // Placeholder request (src/api/auth.js): always succeeds until the real endpoint exists.
      const { firstName, lastName, email, password } = result.data
      // Once signed in, PublicOnly (auth/guards.jsx) opens Overview.
      signIn(await register({ first_name: firstName, last_name: lastName, email, password }))
    } catch (error) {
      setFormError(authErrorMessage(error))
      setBusy(false)
    }
  }

  return (
    <AuthCard
      title="Create an account"
      subtitle="Preview: registration is not connected to the back-end yet (not in Phase 1)."
      footer={
        <>
          Already registered?{' '}
          <Link to="/login" className="text-accent-light hover:underline">
            Sign in
          </Link>
        </>
      }
    >
      <form onSubmit={onSubmit} noValidate className="space-y-4">
        <div className="grid gap-4 sm:grid-cols-2">
          <TextField label="First name" name="firstName" autoComplete="given-name" value={form.firstName} onChange={onChange} error={errors.firstName} />
          <TextField label="Last name" name="lastName" autoComplete="family-name" value={form.lastName} onChange={onChange} error={errors.lastName} />
        </div>
        <TextField label="Email" name="email" type="email" autoComplete="email" value={form.email} onChange={onChange} error={errors.email} />
        <TextField label="Password" name="password" type="password" autoComplete="new-password" value={form.password} onChange={onChange} error={errors.password} />
        <TextField
          label="Confirm Password"
          name="confirmPassword"
          type="password"
          autoComplete="new-password"
          value={form.confirmPassword}
          onChange={onChange}
          error={errors.confirmPassword}
        />
        {formError && (
          <p role="alert" className="text-sm text-status-critical">
            {formError}
          </p>
        )}
        <button
          type="submit"
          disabled={busy}
          className="w-full rounded-lg bg-gradient-to-r from-accent to-glow-violet px-3 py-2.5 text-sm font-semibold shadow-lg shadow-accent/30 transition hover:brightness-110 active:scale-[0.99] disabled:opacity-60"
        >
          {busy ? 'Creating account…' : 'Create account'}
        </button>
      </form>
    </AuthCard>
  )
}
