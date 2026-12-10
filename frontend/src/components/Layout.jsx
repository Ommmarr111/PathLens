import { Suspense, useEffect } from 'react'
import { Outlet, useLocation, useMatches } from 'react-router'
import { motion } from 'motion/react'
import DemoBanner from './DemoBanner.jsx'
import Sidebar from './Sidebar.jsx'
import TopBar from './TopBar.jsx'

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
      {/* Soft colour glow behind every dashboard page (the 3D network is added by Overview). */}
      <div aria-hidden="true" className="bg-aurora pointer-events-none fixed inset-0 -z-20" />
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
