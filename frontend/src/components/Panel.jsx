import { motion } from 'motion/react'
import { panelVariants } from '../lib/motion.js'

// A frosted card with a title, an optional action on the right (live badge, button), and content.
export default function Panel({ title, icon: Icon, action, children, className = '', id }) {
  return (
    <motion.section
      id={id}
      variants={panelVariants}
      className={`glass glow-border min-w-0 rounded-xl border border-card/70 p-5 shadow-lg shadow-black/20 ${className}`}
    >
      {(title || action) && (
        <div className="mb-4 flex flex-wrap items-center justify-between gap-2">
          {title && (
            <h2 className="flex items-center gap-2 text-sm font-semibold tracking-wide">
              {Icon && <Icon className="size-4 text-accent-light" aria-hidden="true" />}
              {title}
            </h2>
          )}
          {action}
        </div>
      )}
      {children}
    </motion.section>
  )
}
