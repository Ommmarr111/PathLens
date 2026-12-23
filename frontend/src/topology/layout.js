// Fixed node positions for topology v6 (Execution Plan: "FE-4 uses a fixed layout file instead of
// auto-layout"). Units are Cytoscape model coordinates; the map is fitted to the panel.
export const LAYOUT_V6 = {
  client: { x: 0, y: 200 },
  R1: { x: 220, y: 200 },
  dns: { x: 80, y: 40 },
  R2: { x: 440, y: 100 },
  checkout: { x: 660, y: 100 },
  R3: { x: 440, y: 300 },
  database: { x: 660, y: 300 },
}

// The same map from top to bottom, for a narrow panel (phones), where the wide one is too small to read.
export const LAYOUT_V6_NARROW = {
  client: { x: 40, y: 0 },
  dns: { x: 220, y: 0 },
  R1: { x: 130, y: 120 },
  R2: { x: 40, y: 240 },
  R3: { x: 220, y: 240 },
  checkout: { x: 40, y: 360 },
  database: { x: 220, y: 360 },
}
