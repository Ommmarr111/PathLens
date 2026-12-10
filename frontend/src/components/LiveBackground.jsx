import { useEffect, useRef } from 'react'
import { createPortal } from 'react-dom'
import { useMotionValue, useSpring } from 'motion/react'
import {
  AdditiveBlending,
  BufferAttribute,
  BufferGeometry,
  Color,
  Group,
  LineBasicMaterial,
  LineSegments,
  PerspectiveCamera,
  Points,
  Scene,
  ShaderMaterial,
  Vector3,
  WebGLRenderer,
} from 'three'
import { HEX } from '../theme/colors.js'

// A live network behind the sign-in pages and Overview: glowing nodes, links to their nearest
// neighbours, and packets that hop from node to node like routed traffic.
//   - The network tilts towards the mouse (Motion springs smooth the pointer).
//   - Nodes near the pointer brighten and drift away from it; a click sends a ripple of light.
//   - Paused while the tab is hidden; one still frame when the OS asks for reduced motion;
//     nothing (the CSS gradient behind it) if WebGL is not available.
// Decorative only: the colours here never mean a status.

const NODE_COUNT = 150
const NEIGHBOURS = 3
const PACKET_COUNT = 70
const PALETTE = [HEX.glowIndigo, HEX.glowViolet, HEX.glowCyan, HEX.glowFuchsia].map((c) => new Color(c))

// Small seeded random generator, so the network looks the same on every visit.
function random(seed) {
  let s = seed
  return () => {
    s = (s * 16807) % 2147483647
    return (s - 1) / 2147483646
  }
}

const VERTEX = /* glsl */ `
  attribute float aSize;
  attribute vec3 aColor;
  attribute float aGlow;
  uniform float uPixelRatio;
  varying vec3 vColor;
  varying float vGlow;
  void main() {
    vColor = aColor;
    vGlow = aGlow;
    vec4 mv = modelViewMatrix * vec4(position, 1.0);
    gl_PointSize = aSize * (1.0 + aGlow * 1.4) * uPixelRatio * (300.0 / -mv.z);
    gl_Position = projectionMatrix * mv;
  }
`
const FRAGMENT = /* glsl */ `
  varying vec3 vColor;
  varying float vGlow;
  void main() {
    float d = length(gl_PointCoord - 0.5);
    if (d > 0.5) discard;
    float core = smoothstep(0.16, 0.0, d);
    float halo = smoothstep(0.5, 0.0, d) * 0.5;
    vec3 colour = vColor * (halo + core) + vec3(1.0) * core * (0.35 + vGlow * 0.65);
    gl_FragColor = vec4(colour, (halo + core) * (0.55 + vGlow * 0.45));
  }
`

function pointsMaterial(pixelRatio) {
  return new ShaderMaterial({
    vertexShader: VERTEX,
    fragmentShader: FRAGMENT,
    uniforms: { uPixelRatio: { value: pixelRatio } },
    transparent: true,
    depthWrite: false,
    blending: AdditiveBlending,
  })
}

function buildNetwork() {
  const rand = random(7)
  const base = []
  for (let i = 0; i < NODE_COUNT; i++) {
    base.push(new Vector3((rand() - 0.5) * 34, (rand() - 0.5) * 18, (rand() - 0.7) * 14))
  }
  const edges = []
  const seen = new Set()
  const adjacency = base.map(() => [])
  base.forEach((p, i) => {
    base
      .map((q, j) => ({ j, d: p.distanceToSquared(q) }))
      .filter(({ j }) => j !== i)
      .sort((a, b) => a.d - b.d)
      .slice(0, NEIGHBOURS)
      .forEach(({ j }) => {
        const key = i < j ? `${i}-${j}` : `${j}-${i}`
        if (seen.has(key)) return
        seen.add(key)
        adjacency[i].push(edges.length)
        adjacency[j].push(edges.length)
        edges.push([i, j])
      })
  })
  const colours = base.map((p, i) => {
    const t = (p.x + 17) / 34
    const a = PALETTE[Math.min(3, Math.floor(t * 3))]
    const b = PALETTE[Math.min(3, Math.floor(t * 3) + 1)]
    return a.clone().lerp(b, (t * 3) % 1).lerp(PALETTE[i % 4], 0.25)
  })
  return { base, edges, adjacency, colours, rand }
}

export default function LiveBackground({ intensity = 1, className = '' }) {
  const host = useRef(null)
  // Pointer in normalised device coordinates (-1..1), smoothed by Motion springs.
  const pointerX = useMotionValue(0)
  const pointerY = useMotionValue(0)
  const springX = useSpring(pointerX, { stiffness: 40, damping: 18, mass: 1 })
  const springY = useSpring(pointerY, { stiffness: 40, damping: 18, mass: 1 })

  useEffect(() => {
    const el = host.current
    const reduced = window.matchMedia('(prefers-reduced-motion: reduce)').matches
    let renderer
    try {
      renderer = new WebGLRenderer({ antialias: true, alpha: true, powerPreference: 'low-power' })
    } catch {
      return undefined // no WebGL: the CSS gradient stays
    }
    const pixelRatio = Math.min(window.devicePixelRatio || 1, 1.75)
    renderer.setPixelRatio(pixelRatio)
    renderer.setClearColor(0x000000, 0)
    el.appendChild(renderer.domElement)
    renderer.domElement.style.display = 'block'

    const scene = new Scene()
    const camera = new PerspectiveCamera(55, 1, 0.1, 100)
    camera.position.set(0, 0, 20)
    const group = new Group()
    scene.add(group)

    const { base, edges, adjacency, colours, rand } = buildNetwork()
    const n = base.length

    // Nodes
    const nodePositions = new Float32Array(n * 3)
    const nodeColours = new Float32Array(n * 3)
    const nodeSizes = new Float32Array(n)
    const nodeGlow = new Float32Array(n)
    const phase = base.map(() => rand() * Math.PI * 2)
    colours.forEach((c, i) => c.toArray(nodeColours, i * 3))
    base.forEach((_, i) => (nodeSizes[i] = 0.9 + rand() * 1.1))
    const nodeGeometry = new BufferGeometry()
    nodeGeometry.setAttribute('position', new BufferAttribute(nodePositions, 3))
    nodeGeometry.setAttribute('aColor', new BufferAttribute(nodeColours, 3))
    nodeGeometry.setAttribute('aSize', new BufferAttribute(nodeSizes, 1))
    nodeGeometry.setAttribute('aGlow', new BufferAttribute(nodeGlow, 1))
    const nodeMaterial = pointsMaterial(pixelRatio)
    group.add(new Points(nodeGeometry, nodeMaterial))

    // Links
    const linePositions = new Float32Array(edges.length * 6)
    const lineColours = new Float32Array(edges.length * 6)
    const lineGeometry = new BufferGeometry()
    lineGeometry.setAttribute('position', new BufferAttribute(linePositions, 3))
    lineGeometry.setAttribute('color', new BufferAttribute(lineColours, 3))
    const lineMaterial = new LineBasicMaterial({
      vertexColors: true,
      transparent: true,
      opacity: 0.55 * intensity,
      depthWrite: false,
      blending: AdditiveBlending,
    })
    group.add(new LineSegments(lineGeometry, lineMaterial))

    // Packets
    const packets = Array.from({ length: PACKET_COUNT }, () => ({
      edge: Math.floor(rand() * edges.length),
      forward: rand() > 0.5,
      t: rand(),
      speed: 0.25 + rand() * 0.6,
    }))
    const packetPositions = new Float32Array(PACKET_COUNT * 3)
    const packetColours = new Float32Array(PACKET_COUNT * 3)
    const packetSizes = new Float32Array(PACKET_COUNT).fill(1.1)
    const packetGlow = new Float32Array(PACKET_COUNT).fill(0.6)
    packets.forEach((_, i) => (i % 3 ? PALETTE[2] : new Color(HEX.glowWhite)).toArray(packetColours, i * 3))
    const packetGeometry = new BufferGeometry()
    packetGeometry.setAttribute('position', new BufferAttribute(packetPositions, 3))
    packetGeometry.setAttribute('aColor', new BufferAttribute(packetColours, 3))
    packetGeometry.setAttribute('aSize', new BufferAttribute(packetSizes, 1))
    packetGeometry.setAttribute('aGlow', new BufferAttribute(packetGlow, 1))
    const packetMaterial = pointsMaterial(pixelRatio)
    group.add(new Points(packetGeometry, packetMaterial))

    // State used by the frame loop
    const offset = base.map(() => new Vector3())
    const current = base.map((p) => p.clone())
    const projected = new Vector3()
    const ripples = []
    let width = 1
    let height = 1
    let frame = 0
    let last = performance.now()
    let elapsed = 0

    function resize() {
      width = el.clientWidth || window.innerWidth
      height = el.clientHeight || window.innerHeight
      renderer.setSize(width, height, false)
      renderer.domElement.style.width = '100%'
      renderer.domElement.style.height = '100%'
      camera.aspect = width / height
      camera.updateProjectionMatrix()
    }

    function step(dt) {
      elapsed += dt
      const px = springX.get()
      const py = springY.get()
      group.rotation.y = elapsed * 0.015 + px * 0.22
      group.rotation.x = -py * 0.14
      group.updateMatrixWorld()
      const aspect = width / height

      for (let i = 0; i < n; i++) {
        const p = current[i]
        // Where the node is on screen, to measure its distance to the pointer.
        projected.copy(p).applyMatrix4(group.matrixWorld).project(camera)
        const dx = (projected.x - px) * aspect
        const dy = projected.y - py
        const d = Math.hypot(dx, dy)
        let glow = Math.max(0, 1 - d / 0.35) ** 2
        for (const r of ripples) {
          const ring = Math.abs(Math.hypot((projected.x - r.x) * aspect, projected.y - r.y) - r.radius)
          glow = Math.max(glow, Math.max(0, 1 - ring / 0.12) * r.strength)
        }
        nodeGlow[i] += (glow - nodeGlow[i]) * Math.min(1, dt * 8)
        // Drift away from the pointer, then ease back.
        const push = Math.max(0, 1 - d / 0.3) * 1.6
        const tx = d > 0.0001 ? (dx / d) * push : 0
        const ty = d > 0.0001 ? (dy / d) * push : 0
        offset[i].x += (tx - offset[i].x) * Math.min(1, dt * 3)
        offset[i].y += (ty - offset[i].y) * Math.min(1, dt * 3)
        const b = base[i]
        p.set(
          b.x + offset[i].x + Math.sin(elapsed * 0.4 + phase[i]) * 0.25,
          b.y + offset[i].y + Math.cos(elapsed * 0.33 + phase[i]) * 0.25,
          b.z,
        )
        p.toArray(nodePositions, i * 3)
      }

      edges.forEach(([a, b], k) => {
        current[a].toArray(linePositions, k * 6)
        current[b].toArray(linePositions, k * 6 + 3)
        const glow = Math.max(nodeGlow[a], nodeGlow[b])
        const level = (0.22 + glow * 0.9) * intensity
        for (const [node, at] of [[a, k * 6], [b, k * 6 + 3]]) {
          lineColours[at] = colours[node].r * level
          lineColours[at + 1] = colours[node].g * level
          lineColours[at + 2] = colours[node].b * level
        }
      })

      packets.forEach((pk, i) => {
        pk.t += pk.speed * dt
        if (pk.t >= 1) {
          // Arrive at a node and leave on one of its other links, like a hop to the next router.
          const [a, b] = edges[pk.edge]
          const at = pk.forward ? b : a
          const options = adjacency[at].filter((e) => e !== pk.edge)
          pk.edge = options.length ? options[Math.floor(rand() * options.length)] : pk.edge
          pk.forward = edges[pk.edge][0] === at
          pk.t = 0
        }
        const [a, b] = edges[pk.edge]
        const from = current[pk.forward ? a : b]
        const to = current[pk.forward ? b : a]
        packetPositions[i * 3] = from.x + (to.x - from.x) * pk.t
        packetPositions[i * 3 + 1] = from.y + (to.y - from.y) * pk.t
        packetPositions[i * 3 + 2] = from.z + (to.z - from.z) * pk.t
      })

      for (let r = ripples.length - 1; r >= 0; r--) {
        ripples[r].radius += dt * 0.9
        ripples[r].strength -= dt * 0.55
        if (ripples[r].strength <= 0) ripples.splice(r, 1)
      }

      nodeGeometry.attributes.position.needsUpdate = true
      nodeGeometry.attributes.aGlow.needsUpdate = true
      lineGeometry.attributes.position.needsUpdate = true
      lineGeometry.attributes.color.needsUpdate = true
      packetGeometry.attributes.position.needsUpdate = true
      renderer.render(scene, camera)
    }

    function loop(now) {
      const dt = Math.min(0.05, (now - last) / 1000)
      last = now
      step(dt)
      frame = requestAnimationFrame(loop)
    }

    function start() {
      if (reduced || frame || document.hidden) return
      last = performance.now()
      frame = requestAnimationFrame(loop)
    }
    function stop() {
      cancelAnimationFrame(frame)
      frame = 0
    }

    function onPointerMove(e) {
      pointerX.set((e.clientX / window.innerWidth) * 2 - 1)
      pointerY.set(-((e.clientY / window.innerHeight) * 2 - 1))
    }
    function onPointerDown(e) {
      ripples.push({ x: (e.clientX / window.innerWidth) * 2 - 1, y: -((e.clientY / window.innerHeight) * 2 - 1), radius: 0, strength: 1 })
    }
    const onVisibility = () => (document.hidden ? stop() : start())

    resize()
    step(0.016) // first frame (the only one with reduced motion)
    window.addEventListener('resize', resize)
    document.addEventListener('visibilitychange', onVisibility)
    if (!reduced) {
      window.addEventListener('pointermove', onPointerMove)
      window.addEventListener('pointerdown', onPointerDown)
      start()
    }

    return () => {
      stop()
      window.removeEventListener('resize', resize)
      document.removeEventListener('visibilitychange', onVisibility)
      window.removeEventListener('pointermove', onPointerMove)
      window.removeEventListener('pointerdown', onPointerDown)
      ;[nodeGeometry, lineGeometry, packetGeometry, nodeMaterial, lineMaterial, packetMaterial].forEach((x) => x.dispose())
      renderer.dispose()
      renderer.domElement.remove()
    }
  }, [intensity, pointerX, pointerY, springX, springY])

  // Rendered at <body> level, so no page container (fading, transformed) can change its layer.
  return createPortal(
    <div aria-hidden="true" className={`pointer-events-none fixed inset-0 -z-10 overflow-hidden ${className}`}>
      {/* Soft colour glows under the network; also the fallback without WebGL. */}
      <div className="bg-aurora absolute inset-0" />
      <div ref={host} className="absolute inset-0" />
    </div>,
    document.body,
  )
}
