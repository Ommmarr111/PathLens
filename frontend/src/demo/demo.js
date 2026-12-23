// Demo mode (FE-7): the app runs on the contract's example responses (demo/examples.js) instead of
// the back-end, for example when the lab is not running during a presentation. It is kept for the
// browser tab (sessionStorage) and shown by a banner on every page. "?demo=1" in the address
// turns it on.
const KEY = 'pathlens.demo'

// The token of a demo sign-in. It only works in a tab in demo mode (auth/auth.js).
export const DEMO_TOKEN = 'demo-token'

if (new URLSearchParams(window.location.search).get('demo') === '1') sessionStorage.setItem(KEY, '1')

export const isDemo = () => sessionStorage.getItem(KEY) === '1'

// Turn demo mode on without a reload (the login page has not loaded any data yet).
export const enableDemo = () => sessionStorage.setItem(KEY, '1')

// Switching reloads the page, so every request starts again from the right source.
export function setDemo(on, goTo) {
  if (on) sessionStorage.setItem(KEY, '1')
  else sessionStorage.removeItem(KEY)
  window.location.assign(goTo ?? window.location.pathname)
}
