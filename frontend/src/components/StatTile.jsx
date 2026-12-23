import { motion } from 'motion/react'
import { panelVariants } from '../lib/motion.js'

// One headline number with its label and a short note under it.
export default function StatTile({ label, value, note }) {
  return (
    <motion.div variants={panelVariants} className="glass glow-border rounded-xl border border-card/70 p-5">
      <p className="text-xs text-muted">{label}</p>
      <p className="mt-1 text-3xl font-semibold">{value}</p>
      {note && <p className="mt-1 text-xs text-muted">{note}</p>}
    </motion.div>
  )
}
