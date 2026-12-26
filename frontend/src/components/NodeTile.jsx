import { AlertTriangle, Database, Globe, Laptop, Router, Server, ShoppingCart } from 'lucide-react'

const ICONS = { router: Router, client: Laptop, dns: Globe, database: Database, shop: ShoppingCart, server: Server }
// What a host is when the network does not say it (`role`): from the words in its name and services. Any
// other host is a server.
const ROLES = [
  ['client', /client|user|laptop|desktop|\bpc/i],
  ['dns', /dns/i],
  ['database', /database|\bdb|sql|postgres|mongo|redis/i],
  ['shop', /checkout|cart|shop|store|payment/i],
]

function roleOf({ id, type, role, services = [] }) {
  if (type === 'router') return 'router'
  if (role) return role
  const words = [id, ...services].join(' ')
  return ROLES.find(([, pattern]) => pattern.test(words))?.[0] ?? 'server'
}

// Colours come only from `status` (D-015). Unknown, or a value we do not know, is dashed grey: never green.
const BORDER = {
  reachable: 'border-status-ok/50',
  unreachable: 'border-status-critical shadow-[0_0_28px_-4px] shadow-status-critical/80',
}

// A node of the network: its icon in a tile whose border shows the status. Used by the path on the
// Overview and by the topology map, where routers are round (`round`).
export default function NodeTile({ node, round = false, className = 'size-14', iconClassName = 'size-7' }) {
  const Icon = ICONS[roleOf(node)]
  return (
    <span
      className={`relative grid shrink-0 place-items-center border-2 bg-background/80 ${round ? 'rounded-full' : 'rounded-2xl'} ${
        BORDER[node.status] ?? 'border-dashed border-status-unknown'
      } ${className}`}
    >
      <Icon className={`text-accent-light ${iconClassName}`} aria-hidden="true" />
      {node.status === 'unreachable' && (
        <span className="absolute -top-2 -right-2 grid size-5 place-items-center rounded-full bg-status-critical text-background">
          <AlertTriangle className="size-3" aria-hidden="true" />
        </span>
      )}
    </span>
  )
}
