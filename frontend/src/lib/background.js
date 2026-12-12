import { useSyncExternalStore } from 'react'

// Whether the live background moves (components/LiveBackground.jsx). Off shows one still frame.
// Remembered in this browser; every tab follows a change.
const KEY = 'pathlens.backgroundAnimation'
const listeners = new Set()

const read = () => localStorage.getItem(KEY) !== 'off'

function subscribe(listener) {
  listeners.add(listener)
  const onStorage = (e) => e.key === KEY && listener()
  window.addEventListener('storage', onStorage)
  return () => {
    listeners.delete(listener)
    window.removeEventListener('storage', onStorage)
  }
}

export function setBackgroundAnimation(on) {
  if (on) localStorage.removeItem(KEY)
  else localStorage.setItem(KEY, 'off')
  listeners.forEach((listener) => listener())
}

export const useBackgroundAnimation = () => useSyncExternalStore(subscribe, read)

// The OS setting wins: with reduced motion the background never moves, whatever the button says.
export const prefersReducedMotion = () => window.matchMedia('(prefers-reduced-motion: reduce)').matches
