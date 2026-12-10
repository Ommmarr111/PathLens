// The cat on its bike, built from layers cut from design/Moonlit_Cat_Cyclist_Adventure.png (see
// README, "NotFound page"). Wheels turn, tail and scarf move (CSS nf-* in index.css). Every layer is
// the same 637 x 465 box, so they stack exactly; the wheel is 144 x 144. Positions are in percent
// of that box, measured from the source picture. Size it with `className` (width); the height follows.
const DIR = '/images/not-found'
const BOX = { width: 637, height: 465 }
const wheelStyle = (left, top) => ({ left: `${left}%`, top: `${top}%`, width: '22.61%', height: '30.97%' })

function Layer({ name, className = '', style }) {
  return <img src={`${DIR}/${name}.webp`} alt="" {...BOX} draggable="false" className={`absolute inset-0 size-full ${className}`} style={style} />
}

export default function CatRider({ className = '', light = true }) {
  return (
    <div className={`relative aspect-[637/465] ${className}`}>
      {light && <Layer name="light" />}
      <img src={`${DIR}/wheel.webp`} alt="" width="144" height="144" draggable="false" className="nf-wheel absolute" style={wheelStyle(7.96, 64.54)} />
      <img src={`${DIR}/wheel.webp`} alt="" width="144" height="144" draggable="false" className="nf-wheel absolute" style={wheelStyle(45.7, 65.12)} />
      {/* Tail and scarf sit behind the body and swing around the point where they join it. */}
      <Layer name="tail" className="nf-tail" style={{ transformOrigin: '23.55% 53.76%' }} />
      <Layer name="scarf" className="nf-scarf" style={{ transformOrigin: '30.93% 34.84%' }} />
      <Layer name="body" />
    </div>
  )
}

export const SCENE_SRC = `${DIR}/scene.webp`
