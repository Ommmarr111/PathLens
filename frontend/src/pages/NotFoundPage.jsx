import { Link } from 'react-router'
import { motion, useReducedMotion } from 'motion/react'
import { ArrowLeft } from 'lucide-react'
import CatRider, { SCENE_SRC, TURN_S } from '../components/CatRider.jsx'

// The cat is 38.1% of the stage wide. It rides from just off the left edge to just off the right
// edge: 1.381 stage widths. At the wheel's size the tyre rolls 0.248 stage widths per turn, so at
// one turn per TURN_S the ride takes 1.381 / 0.248 × TURN_S ≈ 9 s and the wheels do not slip.
const RIDE_S = (1.381 / 0.2481) * TURN_S
const rise = (delay) => ({
  initial: { opacity: 0, y: 12 },
  animate: { opacity: 1, y: 0 },
  transition: { duration: 0.5, delay, ease: [0.22, 1, 0.36, 1] },
})

export default function NotFoundPage() {
  const still = useReducedMotion()

  return (
    <section className="mx-auto flex w-full max-w-5xl flex-col items-center text-center">
      {/* The stage keeps the picture's proportions (1672 x 730), so every layer lines up at any width. */}
      <motion.div
        role="img"
        aria-label="A cat in a helmet and scarf riding a bicycle at night"
        initial={{ opacity: 0, scale: 0.98 }}
        animate={{ opacity: 1, scale: 1 }}
        transition={{ duration: 0.6, ease: [0.22, 1, 0.36, 1] }}
        className="@container relative aspect-[1672/730] w-full overflow-hidden rounded-xl"
      >
        <img src={SCENE_SRC} alt="" width="1672" height="730" className="absolute inset-0 size-full" />
        <motion.p
          aria-hidden="true"
          initial={{ opacity: 0, y: '8%' }}
          animate={still ? { opacity: 1, y: 0 } : { opacity: 1, y: ['0%', '-3%', '0%'] }}
          transition={
            still
              ? { duration: 0 }
              : { opacity: { duration: 0.8, delay: 0.2 }, y: { duration: 6, ease: 'easeInOut', repeat: Infinity } }
          }
          className="absolute inset-x-0 top-[5%] text-[24cqw] leading-none font-extrabold text-accent-light/40 select-none"
        >
          404
        </motion.p>
        <motion.div
          className="absolute inset-0"
          initial={{ x: still ? '31%' : '-38.1%' }}
          animate={still ? undefined : { x: ['-38.1%', '100%'] }}
          transition={{ duration: RIDE_S, ease: 'linear', repeat: Infinity }}
        >
          <CatRider className="absolute top-[32.19%] left-0 w-[38.1%]" />
        </motion.div>
      </motion.div>

      <motion.h1 {...rise(0.15)} className="mt-6 text-3xl font-bold sm:text-4xl">
        Page Not Found
      </motion.h1>
      <motion.p {...rise(0.22)} className="mt-3 max-w-md text-muted">
        The page you’re looking for might have been removed, had its name changed, or is temporarily unavailable.
      </motion.p>
      <motion.div {...rise(0.3)}>
        <Link
          to="/"
          className="mt-6 inline-flex items-center gap-2 rounded-full bg-accent px-6 py-2.5 font-semibold transition-colors hover:bg-accent-light"
        >
          <ArrowLeft className="size-4" aria-hidden="true" />
          Go Back Home
        </Link>
      </motion.div>
    </section>
  )
}
