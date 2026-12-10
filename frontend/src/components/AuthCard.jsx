import { lazy, Suspense } from 'react'
import { motion } from 'motion/react'
import { Network, Route, ScrollText } from 'lucide-react'
import CatRider from './CatRider.jsx'
import Logo from './Logo.jsx'

// three.js is loaded only with the pages that show the live background.
const LiveBackground = lazy(() => import('./LiveBackground.jsx'))

const FEATURES = [
  { icon: ScrollText, text: 'Every checkout → database call, traced end to end' },
  { icon: Route, text: 'The exact links each call crossed, hop by hop' },
  { icon: Network, text: 'Live link health from the lab, every 5 seconds' },
]

const rise = (delay) => ({
  initial: { opacity: 0, y: 16 },
  animate: { opacity: 1, y: 0 },
  transition: { duration: 0.5, delay, ease: [0.22, 1, 0.36, 1] },
})

// Frame for the login and register pages: brand story on the left (wide screens), form on the right.
export default function AuthCard({ title, subtitle, children, footer }) {
  return (
    <main className="relative grid min-h-screen place-items-center p-4 lg:grid-cols-2 lg:gap-10 lg:px-12">
      <Suspense fallback={null}>
        <LiveBackground />
      </Suspense>

      <section className="hidden max-w-xl lg:block">
        <motion.div {...rise(0)} className="mb-8 flex items-center gap-3">
          <Logo className="size-12" />
          <span className="text-3xl font-semibold">
            Path<span className="text-accent">Lens</span>
          </span>
        </motion.div>
        <motion.h2 {...rise(0.08)} className="text-5xl leading-tight font-bold tracking-tight">
          See the <span className="text-gradient">network</span> behind every slow request.
        </motion.h2>
        <ul className="mt-8 space-y-3">
          {FEATURES.map(({ icon: Icon, text }, i) => (
            <motion.li key={text} {...rise(0.16 + i * 0.07)} className="flex items-center gap-3 text-muted">
              <span className="grid size-9 place-items-center rounded-lg border border-card bg-surface/60">
                <Icon className="size-4 text-accent-light" aria-hidden="true" />
              </span>
              {text}
            </motion.li>
          ))}
        </ul>
        <motion.div {...rise(0.4)} className="mt-6 w-80">
          <motion.div
            animate={{ y: [0, -4, 0] }}
            transition={{ duration: 0.9, repeat: Infinity, ease: 'easeInOut' }}
          >
            <CatRider className="w-full" />
          </motion.div>
        </motion.div>
      </section>

      <motion.div
        initial={{ opacity: 0, y: 16, scale: 0.98 }}
        animate={{ opacity: 1, y: 0, scale: 1 }}
        transition={{ duration: 0.45, ease: [0.22, 1, 0.36, 1] }}
        className="glass glow-border w-full max-w-md rounded-2xl border border-card/70 p-7 shadow-2xl shadow-black/40"
      >
        <div className="mb-6 flex items-center gap-2 lg:hidden">
          <Logo className="size-9" />
          <span className="text-xl font-semibold">
            Path<span className="text-accent">Lens</span>
          </span>
        </div>
        <h1 className="text-2xl font-semibold">{title}</h1>
        {subtitle && <p className="mt-1 mb-5 text-sm text-muted">{subtitle}</p>}
        {!subtitle && <div className="mb-5" />}
        {children}
        <p className="mt-5 text-sm text-muted">{footer}</p>
      </motion.div>
    </main>
  )
}
