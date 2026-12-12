import { motion, useReducedMotion } from 'motion/react'

// The cat on its bike for the NotFound page, built from layers cut from
// design/Moonlit_Cat_Cyclist_Adventure.png (see README, "NotFound page"):
//   rider  cat, tail and bike frame in one piece (helmet holes filled), so nothing comes apart
//   scarf  the loose end of the scarf, behind the rider, fluttering from the neck
//   wheel  one wheel, used twice; it turns around its own centre
//   light  the headlight beam
// Every layer except the wheel is the same 637 x 465 box, so they stack exactly. Positions are in
// percent of that box, measured from the source picture. Size it with `className` (width).
const DIR = '/images/not-found'
const BOX = { width: 637, height: 465 }

// Wheel boxes (144 x 144 picture, the tyre is 132 px across).
const WHEELS = [
  { left: 7.96, top: 64.54 },
  { left: 45.7, top: 65.12 },
]
const WHEEL_W = 22.61
const WHEEL_H = 30.97
const TYRE_BOTTOM = (138 / 144) * WHEEL_H // from the top of the wheel box to the tyre's lowest point

// One full turn of the wheels, in seconds. NotFoundPage moves the bike at the matching speed.
export const TURN_S = 1.62

function Layer({ name, className = '', ...rest }) {
  return (
    <motion.img
      src={`${DIR}/${name}.webp`}
      alt=""
      {...BOX}
      draggable="false"
      className={`absolute inset-0 size-full ${className}`}
      {...rest}
    />
  )
}

export default function CatRider({ className = '' }) {
  const still = useReducedMotion()
  const loop = (duration, ease = 'linear') => ({ duration, ease, repeat: Infinity })

  return (
    <div className={`relative aspect-[637/465] ${className}`}>
      {/* Contact shadows: the tyres sit on the road. */}
      {WHEELS.map(({ left, top }) => (
        <span
          key={`shadow-${left}`}
          aria-hidden="true"
          className="absolute rounded-[50%] bg-[radial-gradient(closest-side,rgb(0_0_0/0.6),transparent)]"
          style={{ left: `${left + WHEEL_W * 0.1}%`, width: `${WHEEL_W * 0.8}%`, top: `${top + TYRE_BOTTOM - 2}%`, height: '5%' }}
        />
      ))}

      {/* The headlight hums a little. */}
      <Layer
        name="light"
        animate={still ? undefined : { opacity: [0.85, 1, 0.9, 1, 0.85] }}
        transition={loop(2.4, 'easeInOut')}
      />

      {/* Wheels turn around their own centre and stay on the road. */}
      {WHEELS.map(({ left, top }) => (
        <motion.img
          key={`wheel-${left}`}
          src={`${DIR}/wheel.webp`}
          alt=""
          width="144"
          height="144"
          draggable="false"
          className="absolute"
          style={{ left: `${left}%`, top: `${top}%`, width: `${WHEEL_W}%`, height: `${WHEEL_H}%` }}
          animate={still ? undefined : { rotate: 360 }}
          transition={loop(TURN_S)}
        />
      ))}

      {/* Rider and scarf dip slightly with each push on the pedals (twice per wheel turn). */}
      <motion.div
        className="absolute inset-0"
        animate={still ? undefined : { y: ['0%', '0.35%', '0%'] }}
        transition={loop(TURN_S / 2, 'easeInOut')}
      >
        <Layer
          name="scarf"
          style={{ originX: 0.31, originY: 0.35 }}
          animate={still ? undefined : { rotate: [-2.5, 2, -1, 2.5, -2.5], scaleY: [1, 0.94, 1.03, 0.96, 1] }}
          transition={loop(0.9, 'easeInOut')}
        />
        <Layer name="rider" />
      </motion.div>
    </div>
  )
}

export const SCENE_SRC = `${DIR}/scene.webp`
