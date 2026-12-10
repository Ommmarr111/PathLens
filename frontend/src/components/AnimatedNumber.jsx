import { useEffect } from 'react'
import { animate, motion, useMotionValue, useTransform } from 'motion/react'

// A whole number that counts up (or down) to `value`. `null` shows "—", never 0.
export default function AnimatedNumber({ value, className = '' }) {
  const motionValue = useMotionValue(0)
  const rounded = useTransform(motionValue, (v) => Math.round(v))

  useEffect(() => {
    if (value === null || value === undefined) return undefined
    const controls = animate(motionValue, value, { duration: 0.9, ease: [0.22, 1, 0.36, 1] })
    return () => controls.stop()
  }, [value, motionValue])

  if (value === null || value === undefined) return <span className={className}>—</span>
  return <motion.span className={className}>{rounded}</motion.span>
}
