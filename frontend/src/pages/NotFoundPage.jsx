import { Link } from 'react-router'
import { ArrowLeft } from 'lucide-react'

// Layers cut from design/Moonlit_Cat_Cyclist_Adventure.png (see README, "NotFound page").
// Every layer of the cat is the same 637 x 465 box, so they stack exactly; the wheel is 144 x 144.
// Positions below are in percent of that box, measured from the source picture.
const DIR = '/images/not-found'
const BOX = { width: 637, height: 465 }
const wheelStyle = (left, top) => ({ left: `${left}%`, top: `${top}%`, width: '22.61%', height: '30.97%' })

function Layer({ name, className = '', style }) {
  return (
    <img
      src={`${DIR}/${name}.webp`}
      alt=""
      {...BOX}
      draggable="false"
      className={`absolute inset-0 size-full ${className}`}
      style={style}
    />
  )
}

export default function NotFoundPage() {
  return (
    <section className="mx-auto flex w-full max-w-5xl flex-col items-center text-center">
      {/* The stage keeps the picture's proportions (1672 x 730), so every layer lines up at any width. */}
      <div
        role="img"
        aria-label="A cat in a helmet and scarf riding a bicycle at night"
        className="@container relative aspect-[1672/730] w-full overflow-hidden rounded-xl"
      >
        <img src={`${DIR}/scene.webp`} alt="" width="1672" height="730" className="absolute inset-0 size-full" />
        <p
          aria-hidden="true"
          className="absolute inset-x-0 top-[5%] text-[24cqw] leading-none font-extrabold text-accent-light/40 select-none"
        >
          404
        </p>
        <div className="nf-ride absolute inset-0">
          <div className="absolute top-[32.19%] left-0 aspect-[637/465] w-[38.1%]">
            <Layer name="light" />
            <img src={`${DIR}/wheel.webp`} alt="" width="144" height="144" draggable="false" className="nf-wheel absolute" style={wheelStyle(7.96, 64.54)} />
            <img src={`${DIR}/wheel.webp`} alt="" width="144" height="144" draggable="false" className="nf-wheel absolute" style={wheelStyle(45.7, 65.12)} />
            {/* Tail and scarf sit behind the body and swing around the point where they join it. */}
            <Layer name="tail" className="nf-tail" style={{ transformOrigin: '23.55% 53.76%' }} />
            <Layer name="scarf" className="nf-scarf" style={{ transformOrigin: '30.93% 34.84%' }} />
            <Layer name="body" />
          </div>
        </div>
      </div>

      <h1 className="mt-6 text-3xl font-bold sm:text-4xl">Page Not Found</h1>
      <p className="mt-3 max-w-md text-muted">
        The page you’re looking for might have been removed, had its name changed, or is temporarily unavailable.
      </p>
      <Link
        to="/"
        className="mt-6 inline-flex items-center gap-2 rounded-full bg-accent px-6 py-2.5 font-semibold hover:bg-accent-light"
      >
        <ArrowLeft className="size-4" aria-hidden="true" />
        Go Back Home
      </Link>
    </section>
  )
}
