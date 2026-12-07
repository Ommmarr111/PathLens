import { useEffect } from 'react'
import { Outlet, useLocation, useMatches } from 'react-router'
import { motion } from 'motion/react'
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
      <Sidebar />
      <div className="flex min-w-0 flex-1 flex-col">
        <TopBar title={title} />
        {/* Subtle page fade. Only opacity is animated, never status colours. */}
        <motion.main
          key={pathname}
          initial={{ opacity: 0 }}
          animate={{ opacity: 1 }}
          transition={{ duration: 0.15 }}
          className="flex-1 p-6"
        >
          {children ?? <Outlet />}
        </motion.main>
      </div>
    </div>
  )
}
