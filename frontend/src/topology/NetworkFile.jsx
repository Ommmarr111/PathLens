import { useId, useMemo, useState } from 'react'
import { motion } from 'motion/react'
import { Activity, FileUp, FolderInput, TriangleAlert, X } from 'lucide-react'
import { checkTopology, importTopology } from '../api/client.generated.js'
import { fileProblems } from '../api/problems.js'
import ErrorNote from '../components/ErrorNote.jsx'
import Panel from '../components/Panel.jsx'
import { linkRows, nodeRows } from '../lib/health.js'
import { FILE_EXAMPLE, MAX_FILE_BYTES } from './fileFormat.js'
import TopologyMap from './TopologyMap.jsx'

const NOTHING = { name: '', content: null, network: null, problems: [], error: null }

function DropZone({ name, busy, onFile }) {
  const id = useId()
  const [over, setOver] = useState(false)
  const take = (files) => files.length > 0 && !busy && onFile(files[0])
  return (
    <label
      htmlFor={id}
      onDragOver={(e) => (e.preventDefault(), setOver(true))}
      onDragLeave={() => setOver(false)}
      onDrop={(e) => (e.preventDefault(), setOver(false), take(e.dataTransfer.files))}
      className={`flex cursor-pointer flex-col items-center gap-2 rounded-xl border-2 border-dashed px-4 py-8 text-center transition-colors focus-within:border-accent hover:border-accent/70 ${
        over ? 'border-accent bg-accent/10' : 'border-strong bg-background/40'
      }`}
    >
      <FileUp className="size-7 text-accent-light" aria-hidden="true" />
      <span className="text-sm font-medium">{busy ? 'Reading the file…' : name ? `${name}: choose another file` : 'Drop a topology file here, or choose one'}</span>
      <span className="text-xs text-muted">YAML or JSON, like the topology.yaml of the lab</span>
      <input
        id={id}
        type="file"
        accept=".yaml,.yml,.json"
        disabled={busy}
        className="sr-only"
        // Emptied, so the same file can be chosen again after it was changed.
        onChange={(e) => (take([...e.target.files]), (e.target.value = ''))}
      />
    </label>
  )
}

function Problems({ name, problems }) {
  return (
    <div role="alert" className="rounded-lg border border-status-critical/40 bg-status-critical/10 px-4 py-3 text-sm">
      <p className="flex items-center gap-2 font-medium">
        <TriangleAlert className="size-4 text-status-critical" aria-hidden="true" />
        {name} cannot be used yet:
      </p>
      <ul className="mt-2 max-h-64 list-disc space-y-1 overflow-y-auto pl-8 font-mono text-xs">
        {problems.map((problem) => (
          <li key={problem}>{problem}</li>
        ))}
      </ul>
    </div>
  )
}

function Watched({ monitoring }) {
  const names = monitoring && [monitoring.client_node, monitoring.service_node, monitoring.database_node].filter(Boolean)
  return (
    <p className="flex items-start gap-2 text-sm">
      <Activity className={`mt-0.5 size-4 shrink-0 ${monitoring ? 'text-accent-light' : 'text-status-warning'}`} aria-hidden="true" />
      {monitoring ? (
        <span>
          Watched service: <span className="font-medium">{monitoring.service}</span>{' '}
          <span className="font-mono text-xs text-muted">
            {names.join(' → ')}
            {monitoring.dns_node && `, names from ${monitoring.dns_node}`}
          </span>
        </span>
      ) : (
        <span>The file has no “monitoring” part: the network is drawn, but no service in it is watched.</span>
      )}
    </p>
  )
}

// Loads another network from a topology file (admin only): the back-end reads the file and lists its
// problems, the map shows it, and only then it replaces the network that everybody sees.
export default function NetworkFile({ onLoaded, onClose }) {
  const [file, setFile] = useState(NOTHING)
  const [busy, setBusy] = useState('') // '', 'check' or 'import'
  const { name, content, network, problems, error } = file
  const links = useMemo(() => linkRows(network, null, null), [network])
  const nodes = useMemo(() => nodeRows(network, null), [network])

  async function check(chosen) {
    const next = { ...NOTHING, name: chosen.name }
    if (chosen.size > MAX_FILE_BYTES) {
      setFile({ ...next, problems: ['the file is too large for a topology file'] })
      return
    }
    setBusy('check')
    setFile(next)
    try {
      next.content = await chosen.text()
      next.network = await checkTopology({ content: next.content })
    } catch (e) {
      Object.assign(next, { error: e, problems: fileProblems(e) })
    }
    setFile({ ...next })
    setBusy('')
  }

  async function load() {
    setBusy('import')
    try {
      onLoaded(await importTopology({ content }))
    } catch (e) {
      setFile({ ...file, error: e })
      setBusy('')
    }
  }

  return (
    <motion.div initial={{ opacity: 0, y: -8 }} animate={{ opacity: 1, y: 0 }}>
      <Panel
        title="Load a network from a file"
        icon={FolderInput}
        action={
          <button type="button" onClick={onClose} aria-label="Close" className="grid size-8 place-items-center rounded-md text-muted hover:bg-card hover:text-text">
            <X className="size-4" aria-hidden="true" />
          </button>
        }
      >
        <div className="space-y-4">
          <DropZone name={name} busy={busy !== ''} onFile={check} />
          {problems.length > 0 ? <Problems name={name} problems={problems} /> : <ErrorNote error={error} />}

          {network && (
            <>
              <h3 className="text-sm font-semibold">
                {network.version_label} <span className="font-normal text-muted">(preview)</span>
              </h3>
              <TopologyMap links={links} nodes={nodes} label={`Preview of the network ${network.version_label}.`} />
              <Watched monitoring={network.monitoring} />
              <div className="flex flex-wrap items-center gap-3">
                <button
                  type="button"
                  onClick={load}
                  disabled={busy !== ''}
                  className="rounded-lg bg-accent px-4 py-2 text-sm font-medium hover:brightness-110 disabled:cursor-not-allowed disabled:opacity-50"
                >
                  {busy === 'import' ? 'Loading…' : 'Use this network'}
                </button>
                <p className="max-w-xl text-xs text-muted">
                  It replaces the current network for everyone. Earlier incidents and SLA days are kept.
                </p>
              </div>
            </>
          )}

          <details className="text-sm">
            <summary className="cursor-pointer text-muted hover:text-text">What the file looks like</summary>
            <pre className="mt-3 max-h-96 overflow-auto rounded-lg border border-card bg-background/60 p-4 font-mono text-xs leading-relaxed">{FILE_EXAMPLE}</pre>
          </details>
        </div>
      </Panel>
    </motion.div>
  )
}
