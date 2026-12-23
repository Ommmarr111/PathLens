/* The browser cookie that says who is signed in (JSON: { user, expiresAt, demo }), for this page only.
   - The token is not here: the back-end keeps it in its own HttpOnly cookie, `pathlens_token`, which
     JavaScript cannot read and the browser sends by itself (D-078).
   - Max-Age is the token's own lifetime, so it survives closing the tab or the browser and the
     browser deletes it when the token ends.
   - SameSite=Strict: never sent with requests that other sites start. Secure on https.
   A cookie belongs to the host, not the port: localhost:5173 and localhost:4173 share it. */
const NAME = 'pathlens_session'
const attributes = () => `; Path=/; SameSite=Strict${window.location.protocol === 'https:' ? '; Secure' : ''}`

// Cookies have no change event (localStorage has "storage"), so tabs tell each other here.
const channel = new BroadcastChannel('pathlens.session')

export function readSessionCookie() {
  const pair = document.cookie.split('; ').find((c) => c.startsWith(`${NAME}=`))
  if (!pair) return null
  try {
    return JSON.parse(decodeURIComponent(pair.slice(NAME.length + 1)))
  } catch {
    return null // not written by this app
  }
}

export function writeSessionCookie(session, maxAgeS) {
  document.cookie = `${NAME}=${encodeURIComponent(JSON.stringify(session))}; Max-Age=${Math.floor(maxAgeS)}${attributes()}`
  channel.postMessage('changed')
}

export function deleteSessionCookie() {
  document.cookie = `${NAME}=; Max-Age=0${attributes()}`
  channel.postMessage('changed')
}

// Calls `listener` when another tab signs in or out. Returns the function that stops it.
export function onOtherTabChange(listener) {
  channel.addEventListener('message', listener)
  return () => channel.removeEventListener('message', listener)
}
