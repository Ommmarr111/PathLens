import { useState } from 'react'
import { Link } from 'react-router'
import { PanelLeftClose, PanelLeftOpen } from 'lucide-react'
import { NAV } from '../nav.js'
import Logo from './Logo.jsx'
import NavItem from './NavItem.jsx'

// The collapsed choice is remembered in this browser.
const STORAGE_KEY = 'pathlens.sidebarCollapsed'

// Wide screens only (lg, 1024 px). Below that the pages are in the top bar's menu (MobileMenu.jsx).
export default function Sidebar() {
  const [collapsed, setCollapsed] = useState(() => localStorage.getItem(STORAGE_KEY) === 'true')

  function toggle() {
    localStorage.setItem(STORAGE_KEY, String(!collapsed))
    setCollapsed(!collapsed)
  }

  const ToggleIcon = collapsed ? PanelLeftOpen : PanelLeftClose

  return (
    <aside
      className={`glass sticky top-0 hidden h-screen shrink-0 border-r border-card/70 py-4 transition-[width] duration-200 lg:block ${
        collapsed ? 'w-18 px-3' : 'w-56 px-4'
      }`}
    >
      <div className={`mb-4 flex items-center gap-2 ${collapsed ? 'flex-col' : ''}`}>
        <Link to="/" title="PathLens" className="flex min-w-0 flex-1 items-center gap-2 px-1">
          <Logo className="size-8 shrink-0" />
          <span className={`text-lg font-semibold ${collapsed ? 'sr-only' : ''}`}>
            Path<span className="text-accent">Lens</span>
          </span>
        </Link>
        <button
          type="button"
          onClick={toggle}
          aria-label={collapsed ? 'Expand sidebar' : 'Collapse sidebar'}
          aria-expanded={!collapsed}
          title={collapsed ? 'Expand sidebar' : 'Collapse sidebar'}
          className="flex size-8 shrink-0 items-center justify-center rounded-md text-muted hover:bg-card hover:text-text"
        >
          <ToggleIcon className="size-4" aria-hidden="true" />
        </button>
      </div>
      <nav aria-label="Pages">
        <ul className="flex flex-col gap-1">
          {NAV.map((p) => (
            <NavItem key={p.path} page={p} group="sidebar" collapsed={collapsed} />
          ))}
        </ul>
      </nav>
    </aside>
  )
}
