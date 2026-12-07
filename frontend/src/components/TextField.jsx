import { useId } from 'react'

export default function TextField({ label, error, ...input }) {
  const id = useId()
  return (
    <div>
      <label htmlFor={id} className="mb-1 block text-sm">
        {label}
      </label>
      <input
        id={id}
        aria-invalid={Boolean(error)}
        aria-describedby={error ? `${id}-error` : undefined}
        className="w-full rounded-md border border-strong bg-background px-3 py-2 text-sm outline-none focus:border-accent aria-invalid:border-status-critical"
        {...input}
      />
      {error && (
        <p id={`${id}-error`} className="mt-1 text-xs text-status-critical">
          {error}
        </p>
      )}
    </div>
  )
}
