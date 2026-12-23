import { useState } from 'react'
import { login } from '../../api/client.generated.js'
import { FlaskConical } from 'lucide-react'
import { useAuth } from '../../auth/auth.js'
import { enableDemo } from '../../demo/demo.js'
import { authErrorMessage } from '../../auth/errors.js'
import AuthCard from '../../components/AuthCard.jsx'
import TextField from '../../components/TextField.jsx'
import { fieldErrors, loginSchema } from '../../schemas/auth.js'

export default function LoginPage() {
  const { signIn, expired } = useAuth()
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

  // Demo mode (FE-7): no back-end needed; every page shows the contract's examples with a banner.
  async function exploreDemo() {
    enableDemo()
    signIn(await login({ username: 'demo@pathlens.local', password: 'demo' }))
  }

  return (
    <AuthCard
      title="Welcome back"
      subtitle="Sign in with your PathLens account email."
      footer="Accounts are created by whoever runs PathLens (.env)."
    >
      {expired && (
        <p role="status" className="mb-4 rounded-lg border border-status-warning/50 bg-status-warning/10 px-3 py-2 text-sm">
          Your session has ended. Sign in again.
        </p>
      )}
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
          className="w-full rounded-lg bg-gradient-to-r from-accent to-glow-violet px-3 py-2.5 text-sm font-semibold shadow-lg shadow-accent/30 transition hover:brightness-110 active:scale-[0.99] disabled:opacity-60"
        >
          {busy ? 'Signing in…' : 'Sign in'}
        </button>
        <button
          type="button"
          onClick={exploreDemo}
          className="flex w-full items-center justify-center gap-2 rounded-lg border border-strong px-3 py-2.5 text-sm hover:bg-card"
        >
          <FlaskConical className="size-4 text-glow-fuchsia" aria-hidden="true" />
          Explore the demo (no lab needed)
        </button>
      </form>
    </AuthCard>
  )
}
