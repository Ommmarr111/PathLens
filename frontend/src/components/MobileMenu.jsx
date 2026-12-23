import { useEffect, useRef, useState } from 'react'
import { Menu, X } from 'lucide-react'
import { NAV } from '../nav.js'
import NavItem from './NavItem.jsx'

// The menu button of narrow screens (below lg, where the sidebar is hidden). It opens a panel under
// the top bar with the pages, then `children`: the top bar's own controls.
// Closes on a choice, on Escape and on a press outside.
export default function MobileMenu({ children }) {
  const [open, setOpen] = useState(false)
  const ref = useRef(null)
  const buttonRef = useRef(null)

  useEffect(() => {
    if (!open) return undefined
    const onKey = (e) => {
      if (e.key !== 'Escape') return
      setOpen(false)
      buttonRef.current?.focus()
    }
    const onPress = (e) => {
      if (!ref.current?.contains(e.target)) setOpen(false)
    }
    window.addEventListener('keydown', onKey)
    window.addEventListener('pointerdown', onPress)
    return () => {
      window.removeEventListener('keydown', onKey)
      window.removeEventListener('pointerdown', onPress)
    }
  }, [open])

  const Icon = open ? X : Menu

  return (
    <div ref={ref} className="lg:hidden">
      <button
        id="tour-menu"
        ref={buttonRef}
        type="button"
        onClick={() => setOpen(!open)}
        aria-expanded={open}
        aria-controls="mobile-menu"
        aria-label={open ? 'Close menu' : 'Open menu'}
        className="flex size-10 items-center justify-center rounded-lg border border-strong hover:bg-card"
      >
        <Icon className="size-5" aria-hidden="true" />
      </button>
      {open && (
        <div
          id="mobile-menu"
          className="absolute inset-x-0 top-full max-h-[calc(100dvh-4rem)] overflow-y-auto border-b border-strong bg-surface p-4 shadow-2xl shadow-black/60"
        >
          <nav aria-label="Pages">
            {/* A press on a link closes the menu; the page changes under it. */}
            <ul className="grid grid-cols-2 gap-1" onClick={(e) => e.target.closest('a') && setOpen(false)}>
              {NAV.map((p) => (
                <NavItem key={p.path} page={p} group="menu" />
              ))}
            </ul>
          </nav>
          <div className="mt-4 flex flex-wrap items-center gap-2">{children(() => setOpen(false))}</div>
        </div>
      )}
    </div>
  )
}
