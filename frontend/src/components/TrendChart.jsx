import { useEffect, useRef, useState } from 'react'

const HEIGHT = 220
const PAD = { top: 16, right: 16, bottom: 26, left: 56 }

// Steps that read well as a duration in seconds, up to a day.
const SECONDS_STEPS = [1, 2, 5, 10, 15, 30, 60, 120, 300, 600, 900, 1800, 3600, 7200, 14400, 21600, 43200, 86400]

// "Nice" axis ticks that cover min to max: 1, 2 or 5 × 10^n apart, or whole minutes and hours.
function ticksFor(min, max, seconds, count = 4) {
  const raw = (max - min) / count || 1
  const power = 10 ** Math.floor(Math.log10(raw))
  const step = (seconds && SECONDS_STEPS.find((s) => s >= raw)) || [1, 2, 5, 10].map((m) => m * power).find((s) => s >= raw)
  const ticks = []
  for (let i = Math.floor(min / step + 1e-9); (i - 1) * step < max - step * 1e-9; i++) ticks.push(+(i * step).toPrecision(12))
  return ticks
}

// One series over time, as a line (a level, such as uptime) or as columns from zero (an amount, such
// as MTTR). points: [{ key, label, title, value }], oldest first. A null value is a gap, never 0.
// `seconds`: the values are durations in seconds, for the axis steps.
// `max` fixes the top of the axis (100 for a percent). `reference` is { value, label }: a dashed line.
// Pointer or arrow keys show one point's value; the "Show as table" list has all of them.
export default function TrendChart({ points, kind = 'line', format, seconds = false, max, reference, name, dimmed = false }) {
  const box = useRef(null)
  const [width, setWidth] = useState(0)
  const [active, setActive] = useState(null)

  useEffect(() => {
    const observer = new ResizeObserver(([entry]) => setWidth(entry.contentRect.width))
    observer.observe(box.current)
    return () => observer.disconnect()
  }, [])

  const values = points.map((p) => p.value).filter((v) => v !== null)
  if (values.length === 0) {
    return (
      <div ref={box} className="grid h-[220px] place-items-center rounded-lg border border-dashed border-strong text-sm text-muted">
        No values in this period.
      </div>
    )
  }

  const all = reference ? [...values, reference.value] : values
  const top = max ?? (Math.max(...all) || 1)
  let bottom = 0
  if (kind === 'line') {
    // A level is read by its distance from the top: leave some room below the lowest value.
    const low = Math.min(...all)
    bottom = Math.max(0, low - Math.max((top - low) * 0.15, top * 0.001))
  }
  const ticks = ticksFor(bottom, top, seconds)
  const [y0, y1] = [Math.max(0, ticks[0]), max ?? ticks.at(-1)]
  const plotW = Math.max(0, width - PAD.left - PAD.right)
  const plotH = HEIGHT - PAD.top - PAD.bottom
  const band = plotW / points.length
  const x = (i) => PAD.left + band * (i + 0.5)
  const y = (v) => PAD.top + plotH * (1 - (v - y0) / (y1 - y0))

  // Lines are split at gaps; a value with gaps on both sides is drawn as a dot.
  const runs = []
  points.forEach((p, i) => {
    if (p.value === null) return
    if (i > 0 && points[i - 1].value !== null) runs.at(-1).push(i)
    else runs.push([i])
  })
  const labelEvery = Math.max(1, Math.ceil(56 / (band || 1)))
  const barW = Math.min(24, Math.max(2, band - 2))
  const point = active === null ? null : points[active]

  const onMove = (e) => {
    const { left } = box.current.getBoundingClientRect()
    const i = Math.floor((e.clientX - left - PAD.left) / band)
    setActive(Math.min(points.length - 1, Math.max(0, i)))
  }
  const onKeyDown = (e) => {
    const step = { ArrowLeft: -1, ArrowRight: 1 }[e.key]
    if (!step) return
    e.preventDefault()
    setActive((i) => Math.min(points.length - 1, Math.max(0, (i ?? (step > 0 ? -1 : points.length)) + step)))
  }

  return (
    <div className={dimmed ? 'opacity-60' : ''}>
      <div
        ref={box}
        className="relative rounded-md outline-none focus-visible:ring-2 focus-visible:ring-accent"
        tabIndex={0}
        role="group"
        aria-label={`${name}. Use the left and right arrow keys to read the values.`}
        onPointerMove={onMove}
        onPointerLeave={() => setActive(null)}
        onKeyDown={onKeyDown}
        onBlur={() => setActive(null)}
      >
        <svg width={width} height={HEIGHT} aria-hidden="true" className="block">
          {ticks
            .filter((t) => t >= y0 && t <= y1)
            .map((t) => (
              <g key={t}>
                <line x1={PAD.left} x2={width - PAD.right} y1={y(t)} y2={y(t)} className="stroke-card" />
                <text x={PAD.left - 8} y={y(t)} dy="0.32em" textAnchor="end" className="fill-muted text-[11px] tabular-nums">
                  {format(t)}
                </text>
              </g>
            ))}
          {points.map((p, i) =>
            i % labelEvery === 0 ? (
              <text key={p.key} x={x(i)} y={HEIGHT - 8} textAnchor="middle" className="fill-muted text-[11px] tabular-nums">
                {p.label}
              </text>
            ) : null,
          )}

          {active !== null && kind === 'line' && (
            <line x1={x(active)} x2={x(active)} y1={PAD.top} y2={PAD.top + plotH} className="stroke-strong" />
          )}

          {kind === 'bar' &&
            points.map((p, i) => {
              if (p.value === null) return null
              const h = Math.max(1, y(y0) - y(p.value))
              const r = Math.min(4, h, barW / 2)
              const [l, t, b] = [x(i) - barW / 2, y(y0) - h, y(y0)]
              return (
                <path
                  key={p.key}
                  d={`M${l},${b} V${t + r} Q${l},${t} ${l + r},${t} H${l + barW - r} Q${l + barW},${t} ${l + barW},${t + r} V${b} Z`}
                  className={active === i ? 'fill-accent-light' : 'fill-accent'}
                />
              )
            })}

          {reference && (
            <g>
              <line
                x1={PAD.left}
                x2={width - PAD.right}
                y1={y(reference.value)}
                y2={y(reference.value)}
                strokeWidth="1.5"
                strokeDasharray="6 4"
                className="stroke-muted"
              />
            </g>
          )}

          {kind === 'line' &&
            runs.map((run) =>
              run.length === 1 ? (
                <circle key={run[0]} cx={x(run[0])} cy={y(points[run[0]].value)} r="4" className="fill-accent" />
              ) : (
                <path
                  key={run[0]}
                  d={run.map((i, n) => `${n ? 'L' : 'M'}${x(i)},${y(points[i].value)}`).join(' ')}
                  fill="none"
                  strokeWidth="2"
                  strokeLinejoin="round"
                  strokeLinecap="round"
                  className="stroke-accent"
                />
              ),
            )}
          {kind === 'line' && point && point.value !== null && (
            <circle cx={x(active)} cy={y(point.value)} r="5" strokeWidth="2" className="fill-accent stroke-surface" />
          )}
          {reference && (
            <text x={width - PAD.right} y={y(reference.value) + 14} textAnchor="end" strokeWidth="4" paintOrder="stroke" className="fill-muted stroke-surface text-[11px]">
              {reference.label}
            </text>
          )}
        </svg>

        {point && (
          <div
            role="status"
            className="pointer-events-none absolute top-0 z-10 rounded-lg border border-strong bg-surface px-3 py-2 text-xs whitespace-nowrap shadow-lg shadow-black/40"
            style={x(active) > width / 2 ? { right: width - x(active) + 12 } : { left: x(active) + 12 }}
          >
            <p className="text-sm font-semibold">{point.value === null ? 'No data' : format(point.value)}</p>
            <p className="text-muted">{point.title}</p>
          </div>
        )}
      </div>

      <details className="mt-2 text-xs">
        <summary className="cursor-pointer text-muted hover:text-text">Show as table</summary>
        <div className="mt-2 max-h-56 overflow-y-auto">
          <table className="w-full text-left">
            <caption className="sr-only">{name}</caption>
            <tbody>
              {points.map((p) => (
                <tr key={p.key} className="border-b border-card last:border-0">
                  <th scope="row" className="py-1 pr-4 font-normal text-muted">
                    {p.title}
                  </th>
                  <td className="py-1 text-right font-mono tabular-nums">{p.value === null ? 'no data' : format(p.value)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </details>
    </div>
  )
}
