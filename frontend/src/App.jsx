import { lazy, useEffect } from 'react'
import { createBrowserRouter, Navigate, RouterProvider } from 'react-router'
import { MotionConfig } from 'motion/react'
import { useAuth } from './auth/auth.js'
import AuthProvider from './auth/AuthProvider.jsx'
import { PublicOnly, RequireAuth } from './auth/guards.jsx'
import Layout from './components/Layout.jsx'
import { NAV } from './nav.js'
import LoginPage from './pages/auth/LoginPage.jsx'
import IncidentsPage from './pages/IncidentsPage.jsx'
import NotFoundPage from './pages/NotFoundPage.jsx'
import OverviewPage from './pages/OverviewPage.jsx'
import TracesPage from './pages/TracesPage.jsx'

// Cytoscape (the map) is the largest library: it loads only with the pages that show it.
const TopologyPage = lazy(() => import('./pages/TopologyPage.jsx'))
const IncidentPage = lazy(() => import('./pages/IncidentPage.jsx'))
// These two bring Recharts.
const UptimePage = lazy(() => import('./pages/UptimePage.jsx'))
const SlaPage = lazy(() => import('./pages/SlaPage.jsx'))

// One element per page of nav.js.
const PAGES = {
  overview: <OverviewPage />,
  topology: <TopologyPage />,
  traces: <TracesPage />,
  incidents: <IncidentsPage />,
  uptime: <UptimePage />,
  sla: <SlaPage />,
}

// Unknown addresses: inside the dashboard when signed in, on their own page when signed out
// (instead of sending a signed-out visitor to Login for a page that does not exist).
function NotFound() {
  const { user } = useAuth()
  useEffect(() => {
    if (!user) document.title = 'Not found · PathLens'
  }, [user])
  if (user) return <Layout><NotFoundPage /></Layout>
  return (
    <main className="flex min-h-screen items-center p-6">
      <NotFoundPage />
    </main>
  )
}

const router = createBrowserRouter([
  // Public: only when signed out.
  { path: '/login', element: <PublicOnly><LoginPage /></PublicOnly> },
  // The dashboard pages need a signed-in user.
  {
    path: '/',
    element: <RequireAuth><Layout /></RequireAuth>,
    children: [
      { index: true, element: <Navigate to="/overview" replace /> },
      ...NAV.map((page) => ({
        path: page.path,
        handle: { title: page.label },
        element: PAGES[page.path],
      })),
      { path: 'incidents/:incidentId', handle: { title: 'Incident' }, element: <IncidentPage /> },
    ],
  },
  // Any other address.
  { path: '*', handle: { title: 'Not found' }, element: <NotFound /> },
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
