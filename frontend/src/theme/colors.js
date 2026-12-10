// Hex values of the approved design tokens, for Cytoscape (it cannot read Tailwind classes or
// CSS variables). Keep in step with src/index.css.
export const HEX = {
  background: '#020617', // slate-950
  surface: '#0f172a', // slate-900
  card: '#1e293b', // slate-800
  strong: '#334155', // slate-700
  muted: '#94a3b8', // slate-400
  text: '#e2e8f0', // slate-200
  statusOk: '#10b981', // emerald-500
  statusWarning: '#f59e0b', // amber-500
  statusCritical: '#ef4444', // red-500
  statusUnknown: '#94a3b8', // slate-400, drawn dashed
  accent: '#6366f1', // indigo-500
  // Decoration only (glow-* tokens): never a status.
  glowIndigo: '#6366f1', // indigo-500
  glowViolet: '#8b5cf6', // violet-500
  glowCyan: '#22d3ee', // cyan-400
  glowFuchsia: '#d946ef', // fuchsia-500
  glowWhite: '#e0e7ff', // indigo-100
}
