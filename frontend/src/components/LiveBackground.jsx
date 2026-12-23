import { useEffect, useRef } from 'react'
import { createPortal } from 'react-dom'
import { HEX } from '../theme/colors.js'
import { prefersReducedMotion, useBackgroundAnimation } from '../lib/background.js'

// A live network behind the sign-in pages and the dashboard, built like Stockly's background:
// blurred colour blobs drift (CSS, animate-blob), and on a 2D canvas nodes drift, nodes close to
// each other are linked, and pulses of light travel along the links.
//   - Pointer: a soft light follows it; nodes within reach are pulled towards it, light up
//     and link to it, and pulses start more often near it.
//   - Two levels: normal (sign-in pages) and subtle (dashboard): fewer, fainter nodes.
//   - Over the canvas: a vignette and film grain (index.css).
//   - Still (one frame) when switched off (BackgroundToggle, lib/background.js) or when the OS asks
//     for reduced motion; paused while the tab is hidden.
// Decorative only: the colours here never mean a status.

const LINK_DISTANCE = 150 // px: nodes closer than this are linked
const POINTER_REACH = 190 // px: nodes closer than this to the pointer react to it
// Pull of the pointer, in px per frame² at its strongest. Raise it to bring the nodes in faster.
const PULL = 0.2
const MAX_NODES = 140
const MAX_PULSES = 18
// density: screen area (px²) per node. The alphas scale the nodes, links and pointer light.
const LEVELS = {
  normal: { density: 15000, node: 0.85, link: 0.22, light: 0.34 },
  subtle: { density: 32000, node: 0.6, link: 0.13, light: 0.24 },
}

function rgb(hex) {
  const n = parseInt(hex.slice(1), 16)
  return `${(n >> 16) & 255}, ${(n >> 8) & 255}, ${n & 255}`
}
const LINK = rgb('#818cf8') // indigo-400, the accent-light token
const NODE = rgb('#a5b4fc') // indigo-300
const LIGHT = rgb('#e0e7ff') // indigo-100: the middle of the pointer light
const HOT = rgb(HEX.glowCyan)
const ACCENT = HEX.accent

// Own drift of each node, in px per frame at 60 fps: a random direction at
// 0.08 to 0.30 px, so every node visibly moves. Raise both numbers to speed the network up.
const MIN_SPEED = 0.08
const MAX_SPEED = 0.3

function makeNodes(width, height, density) {
  const count = Math.min(MAX_NODES, Math.round((width * height) / density))
  return Array.from({ length: count }, () => {
    const angle = Math.random() * Math.PI * 2
    const speed = MIN_SPEED + Math.random() * (MAX_SPEED - MIN_SPEED)
    return {
      x: Math.random() * width,
      y: Math.random() * height,
      vx: Math.cos(angle) * speed,
      vy: Math.sin(angle) * speed,
      ox: 0, // extra velocity from the pointer; decays back to the drift
      oy: 0,
      r: 1.4 + Math.random() * 1.8,
      phase: Math.random() * Math.PI * 2, // for the gentle brightness pulse
      heat: 0, // 0..1: how lit the node is (near the pointer)
    }
  })
}

export default function LiveBackground({ subtle = false, className = '' }) {
  const canvasRef = useRef(null)
  const controls = useRef(null)
  const animationOn = useBackgroundAnimation()
  const reduced = prefersReducedMotion()
  const animate = animationOn && !reduced
  const animateRef = useRef(animate)

  // The switch stops or restarts the running network in place, without building a new one.
  useEffect(() => {
    animateRef.current = animate
    controls.current?.setStill(!animate)
  }, [animate])

  useEffect(() => {
    const canvas = canvasRef.current
    const ctx = canvas.getContext('2d')
    if (!ctx) return undefined // no canvas: the CSS glows stay
    let still = !animateRef.current
    const dpr = Math.min(window.devicePixelRatio || 1, 2)
    const level = subtle ? LEVELS.subtle : LEVELS.normal

    let width = 0
    let height = 0
    let nodes = []
    const pulses = []
    // Raw pointer, and a smoothed copy that the drawing follows.
    const pointer = { x: 0, y: 0, sx: 0, sy: 0, active: false, presence: 0 }
    let frame = 0
    let last = performance.now()
    let time = 0

    function resize() {
      width = window.innerWidth
      height = window.innerHeight
      canvas.width = width * dpr
      canvas.height = height * dpr
      ctx.setTransform(dpr, 0, 0, dpr, 0, 0)
      nodes = makeNodes(width, height, level.density)
      pulses.length = 0
      if (still) draw(0)
    }

    function update(k) {
      // k = frames elapsed at 60 fps, so speeds do not depend on the screen's refresh rate.
      const follow = Math.min(1, 0.35 * k)
      pointer.sx += (pointer.x - pointer.sx) * follow
      pointer.sy += (pointer.y - pointer.sy) * follow
      pointer.presence += ((pointer.active ? 1 : 0) - pointer.presence) * Math.min(1, 0.08 * k)
      const decay = Math.pow(0.93, k)
      time += k / 60

      for (const n of nodes) {
        const dx = pointer.sx - n.x
        const dy = pointer.sy - n.y
        const d = Math.hypot(dx, dy)
        let heat = 0
        if (pointer.presence > 0.01 && d < POINTER_REACH && d > 0.001) {
          const pull = (1 - d / POINTER_REACH) * pointer.presence
          // Pulled in, but never onto the pointer: the pull fades out in the last 40 px.
          const toward = d > 40 ? PULL * pull : -PULL * 0.7 * pull
          n.ox += (dx / d) * toward * k
          n.oy += (dy / d) * toward * k
          heat = pull
        }
        n.heat += (heat - n.heat) * Math.min(1, 0.15 * k)
        n.ox *= decay
        n.oy *= decay
        n.x += (n.vx + n.ox) * k
        n.y += (n.vy + n.oy) * k
        // Leave one edge, come back at the other.
        if (n.x < -10) n.x = width + 10
        else if (n.x > width + 10) n.x = -10
        if (n.y < -10) n.y = height + 10
        else if (n.y > height + 10) n.y = -10
      }

      for (let i = pulses.length - 1; i >= 0; i--) {
        pulses[i].t += 0.012 * k
        if (pulses[i].t >= 1) pulses.splice(i, 1)
      }
    }

    function draw(k) {
      ctx.clearRect(0, 0, width, height)
      const px = pointer.sx
      const py = pointer.sy
      const presence = pointer.presence

      // Soft light under the pointer.
      if (presence > 0.01) {
        const light = ctx.createRadialGradient(px, py, 0, px, py, POINTER_REACH * 1.3)
        light.addColorStop(0, `rgba(${LIGHT}, ${level.light * presence})`)
        light.addColorStop(0.35, `rgba(${NODE}, ${level.light * 0.45 * presence})`)
        light.addColorStop(1, `rgba(${LINK}, 0)`)
        ctx.fillStyle = light
        ctx.fillRect(px - POINTER_REACH * 1.3, py - POINTER_REACH * 1.3, POINTER_REACH * 2.6, POINTER_REACH * 2.6)
      }

      // Links between nodes; brighter where either end is lit.
      ctx.lineWidth = 1
      for (let i = 0; i < nodes.length; i++) {
        const a = nodes[i]
        for (let j = i + 1; j < nodes.length; j++) {
          const b = nodes[j]
          const d = Math.hypot(a.x - b.x, a.y - b.y)
          if (d >= LINK_DISTANCE) continue
          const near = 1 - d / LINK_DISTANCE
          const lit = Math.max(a.heat, b.heat)
          ctx.strokeStyle = `rgba(${lit > 0.05 ? HOT : LINK}, ${(level.link + lit * 0.5) * near})`
          ctx.beginPath()
          ctx.moveTo(a.x, a.y)
          ctx.lineTo(b.x, b.y)
          ctx.stroke()
          // More traffic near the pointer.
          const chance = 0.0007 * (1 + lit * 25)
          if (k > 0 && pulses.length < MAX_PULSES && Math.random() < chance * k) {
            pulses.push(Math.random() < 0.5 ? { a, b, t: 0 } : { a: b, b: a, t: 0 })
          }
        }
      }

      // Threads from the pointer to the nodes it reaches.
      if (presence > 0.01) {
        for (const n of nodes) {
          const d = Math.hypot(n.x - px, n.y - py)
          if (d >= POINTER_REACH) continue
          ctx.strokeStyle = `rgba(${HOT}, ${level.link * 2 * (1 - d / POINTER_REACH) * presence})`
          ctx.beginPath()
          ctx.moveTo(px, py)
          ctx.lineTo(n.x, n.y)
          ctx.stroke()
        }
      }

      // Nodes.
      ctx.shadowColor = ACCENT
      for (const n of nodes) {
        ctx.shadowBlur = 10 + n.heat * 14
        const pulse = 0.8 + 0.2 * Math.sin(time * 1.6 + n.phase)
        ctx.fillStyle = `rgba(${n.heat > 0.05 ? HOT : NODE}, ${Math.min(1, level.node * pulse + n.heat * 0.4)})`
        ctx.beginPath()
        ctx.arc(n.x, n.y, n.r * (1 + n.heat * 0.9), 0, Math.PI * 2)
        ctx.fill()
      }

      // Pulses.
      ctx.shadowColor = '#818cf8'
      ctx.shadowBlur = 16
      ctx.fillStyle = '#ffffff'
      for (const p of pulses) {
        ctx.beginPath()
        ctx.arc(p.a.x + (p.b.x - p.a.x) * p.t, p.a.y + (p.b.y - p.a.y) * p.t, 2.4, 0, Math.PI * 2)
        ctx.fill()
      }
      ctx.shadowBlur = 0
    }

    function loop(now) {
      const k = Math.min(3, (now - last) / (1000 / 60))
      last = now
      update(k)
      draw(k)
      frame = requestAnimationFrame(loop)
    }
    function start() {
      if (still || frame || document.hidden) return
      last = performance.now()
      frame = requestAnimationFrame(loop)
    }
    function stop() {
      cancelAnimationFrame(frame)
      frame = 0
    }

    function setStill(value) {
      still = value
      if (still) {
        stop()
        pointer.active = false
        pointer.presence = 0
        pulses.length = 0
        draw(0)
      } else {
        start()
      }
    }
    controls.current = { setStill }

    function onPointerMove(e) {
      if (still || e.pointerType === 'touch') return // no hover on touch screens
      if (!pointer.active && pointer.presence < 0.05) {
        pointer.sx = e.clientX // appear where the pointer is, not slide in from the last spot
        pointer.sy = e.clientY
      }
      pointer.x = e.clientX
      pointer.y = e.clientY
      pointer.active = true
    }
    const onPointerLeave = () => (pointer.active = false)
    const onVisibility = () => (document.hidden ? stop() : start())

    resize()
    window.addEventListener('resize', resize)
    document.addEventListener('visibilitychange', onVisibility)
    window.addEventListener('pointermove', onPointerMove)
    document.documentElement.addEventListener('pointerleave', onPointerLeave)
    window.addEventListener('blur', onPointerLeave)
    start()

    return () => {
      controls.current = null
      stop()
      window.removeEventListener('resize', resize)
      document.removeEventListener('visibilitychange', onVisibility)
      window.removeEventListener('pointermove', onPointerMove)
      document.documentElement.removeEventListener('pointerleave', onPointerLeave)
      window.removeEventListener('blur', onPointerLeave)
    }
  }, [subtle])

  const blobState = { animationPlayState: animate ? 'running' : 'paused' }

  // Rendered at <body> level, so no page container (fading, transformed) can change its layer.
  return createPortal(
    <div aria-hidden="true" className={`pointer-events-none fixed inset-0 -z-10 overflow-hidden ${className}`}>
      {/* Soft colour glows under the network; also what is left without a canvas. */}
      <div className="bg-aurora absolute inset-0" />
      {/* Drifting colour blobs, as in Stockly; the negative delays start them at different points. */}
      <div style={blobState} className="animate-blob absolute -top-40 -left-32 h-[34rem] w-[34rem] rounded-full bg-glow-indigo/25 blur-3xl" />
      <div style={blobState} className="animate-blob absolute top-1/3 -right-40 h-[30rem] w-[30rem] rounded-full bg-glow-violet/20 blur-3xl [animation-delay:-6s]" />
      <div style={blobState} className="animate-blob absolute -bottom-48 left-1/4 h-[28rem] w-[28rem] rounded-full bg-glow-cyan/10 blur-3xl [animation-delay:-12s]" />
      <canvas ref={canvasRef} className="absolute inset-0 block h-full w-full" />
      <div className="bg-vignette absolute inset-0" />
      <div className="bg-grain absolute inset-0" />
    </div>,
    document.body,
  )
}
