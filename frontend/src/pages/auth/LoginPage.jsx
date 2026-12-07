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
  const [form, setForm] = useState({ username: '', password: '' })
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
      // POST /api/auth/login (contract: LoginRequest -> LoginResponse). Once signed in, PublicOnly
      // (auth/guards.jsx) sends the user back to the page they asked for.
      signIn(await login(result.data))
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
        <TextField label="Username" name="username" autoComplete="username" value={form.username} onChange={onChange} error={errors.username} />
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
