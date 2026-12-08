import { motion } from 'motion/react'
import Logo from './Logo.jsx'

// Frame for the login and register pages: logo, title, form, footer link.
export default function AuthCard({ title, children, footer }) {
  return (
    <main className="grid min-h-screen place-items-center p-4">
      <motion.div
        initial={{ opacity: 0, y: 8 }}
        animate={{ opacity: 1, y: 0 }}
        transition={{ duration: 0.2 }}
        className="w-full max-w-sm rounded-lg border border-card bg-surface p-6"
      >
        <div className="mb-6 flex items-center gap-2">
          <Logo className="size-9" />
          <span className="text-xl font-semibold">
            Path<span className="text-accent">Lens</span>
          </span>
        </div>
        <h1 className="mb-4 text-lg font-semibold">{title}</h1>
        {children}
        <p className="mt-4 text-sm text-muted">{footer}</p>
      </motion.div>
    </main>
  )
}
