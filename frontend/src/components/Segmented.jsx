// A small group of choices, one of them active: options is [[value, label], …].
export default function Segmented({ label, options, value, onChange }) {
  return (
    <div role="group" aria-label={label} className="inline-flex flex-wrap rounded-lg border border-strong bg-background/50 p-0.5">
      {options.map(([v, text]) => (
        <button
          key={v}
          type="button"
          aria-pressed={v === value}
          onClick={() => onChange(v)}
          className={`rounded-md px-3 py-1 text-sm transition-colors ${v === value ? 'bg-nav-active text-text' : 'text-muted hover:text-text'}`}
        >
          {text}
        </button>
      ))}
    </div>
  )
}
