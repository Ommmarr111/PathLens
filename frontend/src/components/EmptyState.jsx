export default function EmptyState({ title, text }) {
  return (
    <section className="rounded-lg border border-card bg-surface px-6 py-12 text-center">
      <h2 className="text-lg font-semibold">{title}</h2>
      <p className="mt-2 text-sm text-muted">{text}</p>
    </section>
  )
}
