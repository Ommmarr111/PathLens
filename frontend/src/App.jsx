import { createBrowserRouter, Navigate, RouterProvider } from 'react-router'
import { MotionConfig } from 'motion/react'
import AuthProvider from './auth/AuthProvider.jsx'
import { PublicOnly, RequireAuth } from './auth/guards.jsx'
import EmptyState from './components/EmptyState.jsx'
import Layout from './components/Layout.jsx'
import { NAV } from './nav.js'
import LoginPage from './pages/auth/LoginPage.jsx'
import RegisterPage from './pages/auth/RegisterPage.jsx'
import OverviewPage from './pages/OverviewPage.jsx'
import TopologyPage from './pages/TopologyPage.jsx'
import TracesPage from './pages/TracesPage.jsx'

const PHASE1_PAGES = { overview: <OverviewPage />, topology: <TopologyPage />, traces: <TracesPage /> }

const router = createBrowserRouter([
  // Public: only when signed out.
  { path: '/login', element: <PublicOnly><LoginPage /></PublicOnly> },
  { path: '/register', element: <PublicOnly><RegisterPage /></PublicOnly> },
  // Everything else needs a signed-in user.
  {
    path: '/',
    element: <RequireAuth><Layout /></RequireAuth>,
    children: [
      { index: true, element: <Navigate to="/overview" replace /> },
      ...NAV.map((page) => ({
        path: page.path,
        handle: { title: page.label },
        element: PHASE1_PAGES[page.path] ?? <EmptyState title="Coming in Phase 2" text={page.phase2} />,
      })),
      {
        path: '*',
        handle: { title: 'Not found' },
        element: <EmptyState title="Page not found" text="Choose a page from the menu." />,
      },
    ],
  },
])

export default function App() {
  return (
    // Respects the operating system's "reduce motion" setting.
    <MotionConfig reducedMotion="user">
      <AuthProvider>
        <RouterProvider router={router} />
      </AuthProvider>
    </MotionConfig>
  )
}
