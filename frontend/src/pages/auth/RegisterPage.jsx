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
  const [form, setForm] = useState({ username: '', password: '', confirmPassword: '' })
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
      const { username, password } = result.data
      // Once signed in, PublicOnly (auth/guards.jsx) opens Overview.
      signIn(await register({ username, password }))
    } catch (error) {
      setFormError(authErrorMessage(error))
      setBusy(false)
    }
  }

  return (
    <AuthCard
      title="Create an account"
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
        <TextField label="Username" name="username" autoComplete="username" value={form.username} onChange={onChange} error={errors.username} />
        <TextField label="Password" name="password" type="password" autoComplete="new-password" value={form.password} onChange={onChange} error={errors.password} />
        <TextField
          label="Repeat password"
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
          className="w-full rounded-md bg-accent px-3 py-2 text-sm font-medium hover:bg-accent-light disabled:opacity-60"
        >
          {busy ? 'Creating account…' : 'Create account'}
        </button>
      </form>
    </AuthCard>
  )
}
