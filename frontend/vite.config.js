import react from '@vitejs/plugin-react'
import tailwindcss from '@tailwindcss/vite'
import { defineConfig } from 'vite'

// Where /api goes in development:
//   npm run dev       -> the real back-end (BACKEND_PORT in /.env.example, 8080 by default)
//   npm run dev:mock  -> the Prism mock of /contracts/openapi.yaml (npm run mock, port 4600)
const API_TARGET = {
  development: 'http://localhost:8080',
  mock: 'http://localhost:4600',
}

export default defineConfig(({ mode }) => ({
  plugins: [react(), tailwindcss()],
  server: {
    // 5173 is the origin allowed by CORS in /.env.example (CORS_ALLOWED_ORIGIN).
    port: 5173,
    strictPort: true,
    proxy: { '/api': API_TARGET[mode] ?? API_TARGET.development },
  },
}))
