import { useState } from 'react'
import { Link } from 'react-router'
import { login } from '../../api/client.generated.js'
import { useAuth } from '../../auth/auth.js'
import { authErrorMessage } from '../../auth/errors.js'
import AuthCard from '../../components/AuthCard.jsx'
import TextField from '../../components/TextField.jsx'
import { fieldErrors, loginSchema } from '../../schemas/auth.js'

export default function LoginPage() {
  const { signIn } = useAuth()
  const [form, setForm] = useState({ email: '', password: '' })
  const [errors, setErrors] = useState({})
  const [formError, setFormError] = useState('')
  const [busy, setBusy] = useState(false)

  const onChange = (e) => setForm({ ...form, [e.target.name]: e.target.value })

  async function onSubmit(e) {
    e.preventDefault()
    const result = loginSchema.safeParse(form)
    setErrors(fieldErrors(result))
    setFormError('')
    if (!result.success) return
    setBusy(true)
    try {
      // POST /api/auth/login (contract: LoginRequest -> LoginResponse). The email goes in the
      // contract's `username` field. Once signed in, PublicOnly (auth/guards.jsx) sends the user
      // back to the page they asked for.
      const { email, password } = result.data
      signIn(await login({ username: email, password }))
    } catch (error) {
      setFormError(authErrorMessage(error))
      setBusy(false)
    }
  }

  return (
    <AuthCard
      title="Sign in"
      footer={
        <>
          No account?{' '}
          <Link to="/register" className="text-accent-light hover:underline">
            Register
          </Link>
        </>
      }
    >
      <form onSubmit={onSubmit} noValidate className="space-y-4">
        <TextField label="Email" name="email" type="email" autoComplete="email" value={form.email} onChange={onChange} error={errors.email} />
        <TextField label="Password" name="password" type="password" autoComplete="current-password" value={form.password} onChange={onChange} error={errors.password} />
        {formError && (
          <p role="alert" className="text-sm text-status-critical">
            {formError}
          </p>
        )}
        <button
          type="submit"
          disabled={busy}
          className="w-full rounded-md bg-accent px-3 py-2 text-sm font-medium hover:bg-accent-light disabled:opacity-60"
        >
          {busy ? 'Signing in…' : 'Sign in'}
        </button>
      </form>
    </AuthCard>
  )
}
