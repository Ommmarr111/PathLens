import { lazy, Suspense, useEffect } from 'react'
import { Outlet, useLocation, useMatches } from 'react-router'
import { motion } from 'motion/react'
import DemoBanner from './DemoBanner.jsx'
import Sidebar from './Sidebar.jsx'
import TopBar from './TopBar.jsx'

// three.js loads with the first dashboard page, not with the sign-in bundle.
const LiveBackground = lazy(() => import('./LiveBackground.jsx'))

// The dashboard frame. Pages come from the router (<Outlet />), or as children for the NotFound
// route, which lives outside the guarded routes (see App.jsx).
export default function Layout({ children }) {
  const { pathname } = useLocation()
  const title = useMatches().findLast((m) => m.handle?.title)?.handle.title ?? ''

  useEffect(() => {
    document.title = title ? `${title} · PathLens` : 'PathLens'
  }, [title])

  return (
    <div className="flex min-h-screen flex-col md:flex-row">
      {/* The live network behind every dashboard page. It lives here, not in a page, so it keeps
          running across page changes. The colour glow shows while it loads and without WebGL. */}
      <Suspense fallback={<div aria-hidden="true" className="bg-aurora pointer-events-none fixed inset-0 -z-10" />}>
        <LiveBackground intensity={0.8} />
      </Suspense>
      <Sidebar />
      <div className="flex min-w-0 flex-1 flex-col">
        <DemoBanner />
        <TopBar title={title} />
        {/* Subtle page fade. Only opacity is animated, never status colours. */}
        <motion.main
          key={pathname}
          initial={{ opacity: 0 }}
          animate={{ opacity: 1 }}
          transition={{ duration: 0.15 }}
          className="flex-1 p-6"
        >
          <Suspense fallback={<p className="text-sm text-muted">Loading…</p>}>{children ?? <Outlet />}</Suspense>
        </motion.main>
      </div>
    </div>
  )
}
