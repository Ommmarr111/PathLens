import { createBrowserRouter, Navigate, RouterProvider } from 'react-router'
import { MotionConfig } from 'motion/react'
import EmptyState from './components/EmptyState.jsx'
import Layout from './components/Layout.jsx'
import { PAGES } from './pages.js'

const router = createBrowserRouter([
  {
    path: '/',
    element: <Layout />,
    children: [
      { index: true, element: <Navigate to="/overview" replace /> },
      ...PAGES.map((page) => ({
        path: page.path,
        handle: { title: page.label },
        element: <EmptyState title={page.empty[0]} text={page.empty[1]} />,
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
      <RouterProvider router={router} />
    </MotionConfig>
  )
}
