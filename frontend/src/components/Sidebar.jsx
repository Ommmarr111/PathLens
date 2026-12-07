import { NavLink } from 'react-router'
import { PAGES } from '../pages.js'
import Logo from './Logo.jsx'

function Item({ page }) {
  return (
    <li>
      <NavLink
        to={`/${page.path}`}
        className={({ isActive }) =>
          `block rounded-md px-3 py-2 text-sm hover:bg-card ${isActive ? 'bg-nav-active text-text' : ''} ${
            page.phase2 && !isActive ? 'text-muted' : ''
          }`
        }
      >
        {page.label}
      </NavLink>
    </li>
  )
}

export default function Sidebar() {
  return (
    <aside className="border-b border-card bg-surface p-4 md:w-56 md:shrink-0 md:border-r md:border-b-0">
      <div className="mb-4 flex items-center gap-2 px-1">
        <Logo className="size-8" />
        <span className="text-lg font-semibold">
          Path<span className="text-accent">Lens</span>
        </span>
      </div>
      <nav aria-label="Pages">
        <ul className="flex flex-wrap gap-1 md:flex-col">
          {PAGES.filter((p) => !p.phase2).map((p) => (
            <Item key={p.path} page={p} />
          ))}
        </ul>
        <p className="mt-4 mb-1 px-3 text-xs font-medium tracking-wide text-muted uppercase">Phase 2</p>
        <ul className="flex flex-wrap gap-1 md:flex-col">
          {PAGES.filter((p) => p.phase2).map((p) => (
            <Item key={p.path} page={p} />
          ))}
        </ul>
      </nav>
    </aside>
  )
}
