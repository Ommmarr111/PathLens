import { Link } from 'react-router'
import { ArrowLeft } from 'lucide-react'
import CatRider, { SCENE_SRC } from '../components/CatRider.jsx'

// The riding cat: components/CatRider.jsx.
export default function NotFoundPage() {
  return (
    <section className="mx-auto flex w-full max-w-5xl flex-col items-center text-center">
      {/* The stage keeps the picture's proportions (1672 x 730), so every layer lines up at any width. */}
      <div
        role="img"
        aria-label="A cat in a helmet and scarf riding a bicycle at night"
        className="@container relative aspect-[1672/730] w-full overflow-hidden rounded-xl"
      >
        <img src={SCENE_SRC} alt="" width="1672" height="730" className="absolute inset-0 size-full" />
        <p
          aria-hidden="true"
          className="absolute inset-x-0 top-[5%] text-[24cqw] leading-none font-extrabold text-accent-light/40 select-none"
        >
          404
        </p>
        <div className="nf-ride absolute inset-0">
          <CatRider className="absolute top-[32.19%] left-0 w-[38.1%]" />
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
