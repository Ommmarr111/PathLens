import { Bar, BarChart, CartesianGrid, Line, LineChart, ReferenceLine, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts'
import { prefersReducedMotion } from '../lib/background.js'

const HEIGHT = 220
const MARGIN = { top: 16, right: 16, bottom: 0, left: 0 }
const TICK = { fill: 'var(--color-muted)', fontSize: 11 }

// Steps that read well as a duration in seconds, up to a day.
const SECONDS_STEPS = [1, 2, 5, 10, 15, 30, 60, 120, 300, 600, 900, 1800, 3600, 7200, 14400, 21600, 43200, 86400]

// "Nice" axis ticks that cover min to max: 1, 2 or 5 × 10^n apart, or whole minutes and hours.
// Recharts' own ticks know nothing about minutes and hours.
function ticksFor(min, max, seconds, count = 4) {
  const raw = (max - min) / count || 1
  const power = 10 ** Math.floor(Math.log10(raw))
  const step = (seconds && SECONDS_STEPS.find((s) => s >= raw)) || [1, 2, 5, 10].map((m) => m * power).find((s) => s >= raw)
  const ticks = []
  for (let i = Math.floor(min / step + 1e-9); (i - 1) * step < max - step * 1e-9; i++) ticks.push(+(i * step).toPrecision(12))
  return ticks
}

function ValueTip({ active, payload, format }) {
  const point = active ? payload?.[0]?.payload : null
  if (!point) return null
  return (
    <div role="status" className="rounded-lg border border-strong bg-surface px-3 py-2 text-xs whitespace-nowrap shadow-lg shadow-black/40">
      <p className="text-sm font-semibold">{point.value === null ? 'No data' : format(point.value)}</p>
      <p className="text-muted">{point.title}</p>
    </div>
  )
}

// One series over time, drawn with Recharts: a line (a level, such as uptime) or columns from zero (an
// amount, such as MTTR). points: [{ key, label, title, value }], oldest first. A null value is a gap, never 0.
// `seconds`: the values are durations in seconds, for the axis steps.
// `max` fixes the top of the axis (100 for a percent). `reference` is { value, label }: a dashed line.
// Pointer or arrow keys show one point's value; the "Show as table" list has all of them.
export default function TrendChart({ points, kind = 'line', format, seconds = false, max, reference, name, dimmed = false }) {
  const values = points.map((p) => p.value).filter((v) => v !== null)
  if (values.length === 0) {
    return (
      <div className="grid h-[220px] place-items-center rounded-lg border border-dashed border-strong text-sm text-muted">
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
  const allTicks = ticksFor(bottom, top, seconds)
  const domain = [Math.max(0, allTicks[0]), max ?? allTicks.at(-1)]
  const ticks = allTicks.filter((t) => t >= domain[0] && t <= domain[1])

  const labels = new Map(points.map((p) => [p.key, p.label]))
  const animate = !prefersReducedMotion()
  const Chart = kind === 'line' ? LineChart : BarChart

  // A value with gaps on both sides has no line to be on, so it is drawn as a dot.
  const lonelyDot = ({ key, cx, cy, index }) => {
    const alone = points[index].value !== null && (points[index - 1]?.value ?? null) === null && (points[index + 1]?.value ?? null) === null
    return alone ? <circle key={key} cx={cx} cy={cy} r="4" fill="var(--color-accent)" /> : null
  }

  return (
    <div className={dimmed ? 'opacity-60' : ''}>
      <div role="group" aria-label={`${name}. Use the left and right arrow keys to read the values.`} className="trend-chart">
        <ResponsiveContainer width="100%" height={HEIGHT}>
          <Chart data={points} margin={MARGIN} accessibilityLayer>
            <CartesianGrid vertical={false} stroke="var(--color-card)" />
            <XAxis
              dataKey="key"
              tickFormatter={(key) => labels.get(key)}
              interval="preserveStart"
              minTickGap={16}
              padding={kind === 'line' ? { left: 12, right: 12 } : undefined}
              tick={TICK}
              tickLine={false}
              axisLine={false}
            />
            <YAxis domain={domain} ticks={ticks} interval={0} tickFormatter={format} width={60} tick={TICK} tickLine={false} axisLine={false} />
            {/* filterNull: a gap still answers "No data". */}
            <Tooltip
              filterNull={false}
              isAnimationActive={false}
              content={<ValueTip format={format} />}
              cursor={kind === 'line' ? { stroke: 'var(--color-strong)' } : { fill: 'var(--color-card)', stroke: 'none', opacity: 0.5 }}
            />
            {reference && (
              <ReferenceLine
                y={reference.value}
                stroke="var(--color-muted)"
                strokeWidth={1.5}
                strokeDasharray="6 4"
                label={{
                  value: reference.label,
                  position: 'insideTopLeft',
                  fill: 'var(--color-muted)',
                  fontSize: 11,
                  stroke: 'var(--color-surface)',
                  strokeWidth: 4,
                  paintOrder: 'stroke',
                }}
              />
            )}
            {kind === 'line' ? (
              <Line
                dataKey="value"
                type="linear"
                connectNulls={false}
                stroke="var(--color-accent)"
                strokeWidth={2}
                strokeLinejoin="round"
                strokeLinecap="round"
                dot={lonelyDot}
                activeDot={{ r: 5, fill: 'var(--color-accent)', stroke: 'var(--color-surface)', strokeWidth: 2 }}
                isAnimationActive={animate}
                animationDuration={500}
              />
            ) : (
              <Bar
                dataKey="value"
                fill="var(--color-accent)"
                activeBar={{ fill: 'var(--color-accent-light)' }}
                maxBarSize={24}
                minPointSize={1}
                radius={[4, 4, 0, 0]}
                isAnimationActive={animate}
                animationDuration={500}
              />
            )}
          </Chart>
        </ResponsiveContainer>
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
