import react from '@vitejs/plugin-react'
import tailwindcss from '@tailwindcss/vite'
import { defineConfig } from 'vite'

export default defineConfig({
  plugins: [react(), tailwindcss()],
  server: {
    // 5173 is the origin allowed by CORS in /.env.example (CORS_ALLOWED_ORIGIN).
    port: 5173,
    strictPort: true,
    // The back-end's host port is BACKEND_PORT in /.env.example.
    proxy: { '/api': 'http://localhost:8080' },
  },
})
