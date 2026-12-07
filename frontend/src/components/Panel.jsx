export default function Panel({ title, children, className = '' }) {
  return (
    <section className={`rounded-lg border border-card bg-surface p-4 ${className}`}>
      {title && <h2 className="mb-3 text-sm font-semibold">{title}</h2>}
      {children}
    </section>
  )
}
