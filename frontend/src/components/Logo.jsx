// PathLens logo: a lens with a 3-node path inside. Colours come from the theme tokens.
export default function Logo({ className }) {
  return (
    <svg viewBox="0 0 48 48" fill="none" aria-hidden="true" className={className}>
      <circle cx="20" cy="20" r="15" strokeWidth="3.5" className="stroke-accent" />
      <line x1="31" y1="31" x2="43" y2="43" strokeWidth="5" strokeLinecap="round" className="stroke-accent" />
      <polyline points="11,25 18,14 28,22" strokeWidth="2" strokeLinejoin="round" className="stroke-text" />
      <circle cx="11" cy="25" r="3" className="fill-text" />
      <circle cx="18" cy="14" r="3" className="fill-text" />
      <circle cx="28" cy="22" r="3" className="fill-text" />
    </svg>
  )
}
