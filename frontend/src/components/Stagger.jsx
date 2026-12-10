import { motion } from 'motion/react'

// Wraps a page: its <Panel>s (and anything with `variants={panelVariants}` from lib/motion.js) appear one after another.
export default function Stagger({ children, className = '' }) {
  return (
    <motion.div
      initial="hidden"
      animate="show"
      variants={{ hidden: {}, show: { transition: { staggerChildren: 0.07 } } }}
      className={className}
    >
      {children}
    </motion.div>
  )
}
