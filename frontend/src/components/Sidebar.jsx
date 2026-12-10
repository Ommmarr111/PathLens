import { useState } from 'react'
import { Link, NavLink } from 'react-router'
import { motion } from 'motion/react'
import { PanelLeftClose, PanelLeftOpen } from 'lucide-react'
import { NAV } from '../nav.js'
import Logo from './Logo.jsx'

// The collapsed choice is remembered in this browser.
const STORAGE_KEY = 'pathlens.sidebarCollapsed'

function Item({ page, collapsed }) {
  const Icon = page.icon
  return (
    <li>
      <NavLink
        to={`/${page.path}`}
        // Pages have no sub-pages: an unknown address like /overview/x highlights nothing.
        end
        // When collapsed, the label is still read by screen readers and shown as a tooltip.
        title={collapsed ? page.label : undefined}
        className={({ isActive }) =>
          `relative flex items-center gap-3 rounded-md px-3 py-2 text-sm hover:bg-card/60 ${isActive ? 'text-text' : ''} ${
            page.phase2 && !isActive ? 'text-muted' : ''
          } ${collapsed ? 'md:justify-center md:px-0' : ''}`
        }
      >
        {({ isActive }) => (
          <>
            {/* The active background slides from the old page to the new one. */}
            {isActive && (
              <motion.span
                layoutId="nav-active"
                transition={{ type: 'spring', stiffness: 420, damping: 34 }}
                className="absolute inset-0 rounded-md bg-nav-active shadow-[inset_0_0_0_1px] shadow-accent/40"
              />
            )}
            <Icon className="relative size-4 shrink-0" aria-hidden="true" />
            <span className={`relative ${collapsed ? 'md:sr-only' : ''}`}>{page.label}</span>
          </>
        )}
      </NavLink>
    </li>
  )
}

export default function Sidebar() {
  const [collapsed, setCollapsed] = useState(() => localStorage.getItem(STORAGE_KEY) === 'true')

  function toggle() {
    localStorage.setItem(STORAGE_KEY, String(!collapsed))
    setCollapsed(!collapsed)
  }

  const ToggleIcon = collapsed ? PanelLeftOpen : PanelLeftClose

  // On narrow screens the sidebar is a bar above the page, so it never collapses there:
  // every collapsed style is behind the md: prefix.
  return (
    <aside
      className={`glass border-b border-card/70 p-4 md:sticky md:top-0 md:h-screen md:shrink-0 md:border-r md:border-b-0 md:transition-[width] md:duration-200 ${
        collapsed ? 'md:w-18 md:px-3' : 'md:w-56'
      }`}
    >
      <div className={`mb-4 flex items-center gap-2 ${collapsed ? 'md:flex-col' : ''}`}>
        <Link to="/" title="PathLens" className="flex min-w-0 flex-1 items-center gap-2 px-1">
          <Logo className="size-8 shrink-0" />
          <span className={`text-lg font-semibold ${collapsed ? 'md:sr-only' : ''}`}>
            Path<span className="text-accent">Lens</span>
          </span>
        </Link>
        <button
          type="button"
          onClick={toggle}
          aria-label={collapsed ? 'Expand sidebar' : 'Collapse sidebar'}
          aria-expanded={!collapsed}
          title={collapsed ? 'Expand sidebar' : 'Collapse sidebar'}
          className="hidden size-8 shrink-0 items-center justify-center rounded-md text-muted hover:bg-card hover:text-text md:flex"
        >
          <ToggleIcon className="size-4" aria-hidden="true" />
        </button>
      </div>
      <nav aria-label="Pages">
        <ul className="flex flex-wrap gap-1 md:flex-col">
          {NAV.filter((p) => !p.phase2).map((p) => (
            <Item key={p.path} page={p} collapsed={collapsed} />
          ))}
        </ul>
        <p
          className={`mt-4 mb-1 px-3 text-xs font-medium tracking-wide text-muted uppercase ${
            collapsed ? 'md:sr-only' : ''
          }`}
        >
          Phase 2
        </p>
        {collapsed && <hr className="my-3 hidden border-card md:block" aria-hidden="true" />}
        <ul className="flex flex-wrap gap-1 md:flex-col">
          {NAV.filter((p) => p.phase2).map((p) => (
            <Item key={p.path} page={p} collapsed={collapsed} />
          ))}
        </ul>
      </nav>
    </aside>
  )
}
