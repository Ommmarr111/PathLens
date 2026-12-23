import { NavLink } from 'react-router'
import { motion } from 'motion/react'

// One page link, used by the sidebar (wide screens) and the mobile menu.
// `group` keeps the sliding highlight inside its own list.
export default function NavItem({ page, group, collapsed = false }) {
  const Icon = page.icon
  return (
    <li>
      <NavLink
        to={`/${page.path}`}
        // Only Incidents has sub-pages: an unknown address like /overview/x highlights nothing.
        end={!page.subPages}
        // When collapsed, the label is still read by screen readers and shown as a tooltip.
        title={collapsed ? page.label : undefined}
        className={({ isActive }) =>
          `relative flex items-center gap-3 rounded-md py-2 text-sm hover:bg-card/60 ${isActive ? 'text-text' : ''} ${collapsed ? 'justify-center' : 'px-3'}`
        }
      >
        {({ isActive }) => (
          <>
            {/* The active background slides from the old page to the new one. */}
            {isActive && (
              <motion.span
                layoutId={`nav-active-${group}`}
                transition={{ type: 'spring', stiffness: 420, damping: 34 }}
                className="absolute inset-0 rounded-md bg-nav-active shadow-[inset_0_0_0_1px] shadow-accent/40"
              />
            )}
            <Icon className="relative size-4 shrink-0" aria-hidden="true" />
            <span className={collapsed ? 'sr-only' : 'relative'}>{page.label}</span>
          </>
        )}
      </NavLink>
    </li>
  )
}
