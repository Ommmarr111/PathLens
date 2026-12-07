import { useId, useState } from 'react'
import { Eye, EyeOff } from 'lucide-react'

// A labelled input with one error message under it. Password fields get an eye button that
// shows or hides the text.
export default function TextField({ label, error, type = 'text', ...input }) {
  const id = useId()
  const [visible, setVisible] = useState(false)
  const isPassword = type === 'password'
  const EyeIcon = visible ? EyeOff : Eye

  return (
    <div>
      <label htmlFor={id} className="mb-1 block text-sm">
        {label}
      </label>
      <div className="relative">
        <input
          id={id}
          type={isPassword && visible ? 'text' : type}
          aria-invalid={Boolean(error)}
          aria-describedby={error ? `${id}-error` : undefined}
          className={`w-full rounded-md border border-strong bg-background px-3 py-2 text-sm outline-none focus:border-accent aria-invalid:border-status-critical ${
            isPassword ? 'pr-10' : ''
          }`}
          {...input}
        />
        {isPassword && (
          <button
            type="button"
            onClick={() => setVisible((v) => !v)}
            aria-label={visible ? 'Hide password' : 'Show password'}
            aria-controls={id}
            className="absolute inset-y-0 right-0 flex w-10 items-center justify-center rounded-r-md text-muted hover:text-text focus-visible:text-text focus-visible:outline-2 focus-visible:outline-accent"
          >
            <EyeIcon className="size-4" aria-hidden="true" />
          </button>
        )}
      </div>
      {error && (
        <p id={`${id}-error`} className="mt-1 text-xs text-status-critical">
          {error}
        </p>
      )}
    </div>
  )
}
