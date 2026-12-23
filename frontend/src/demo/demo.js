// Demo mode (FE-7): the app runs on the contract's example responses (demo/examples.js) instead of
// the back-end, for example when the lab is not running during a presentation. A banner on every
// page says so. It is on when either is true:
//   - this tab switched it on (sessionStorage): the button in the top bar, or "?demo=1";
//   - the signed-in session is a demo sign-in, so it survives closing the tab like any session.
import { deleteSessionCookie, readSessionCookie } from '../auth/sessionCookie.js'

const KEY = 'pathlens.demo'

// The token of a demo sign-in. The back-end does not know it, so it always means demo mode.
export const DEMO_TOKEN = 'demo-token'

const isDemoSession = () => readSessionCookie()?.access_token === DEMO_TOKEN

if (new URLSearchParams(window.location.search).get('demo') === '1') sessionStorage.setItem(KEY, '1')

export const isDemo = () => sessionStorage.getItem(KEY) === '1' || isDemoSession()

// Turn demo mode on without a reload (the login page has not loaded any data yet).
export const enableDemo = () => sessionStorage.setItem(KEY, '1')

// Switching reloads the page, so every request starts again from the right source.
export function setDemo(on, goTo) {
  if (on) sessionStorage.setItem(KEY, '1')
  else {
    sessionStorage.removeItem(KEY)
    // A demo sign-in ends with demo mode; a real one stays.
    if (isDemoSession()) deleteSessionCookie()
  }
  window.location.assign(goTo ?? window.location.pathname)
}
