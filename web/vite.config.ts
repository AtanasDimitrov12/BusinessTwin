/// <reference types="vitest/config" />
import tailwindcss from '@tailwindcss/vite'
import react from '@vitejs/plugin-react'
import { readFileSync } from 'node:fs'
import { defineConfig } from 'vite'

// The security headers live in vercel.json (production). `vite preview` serves the built app with the same headers,
// so the end-to-end and Lighthouse tests run under the real Content Security Policy and catch anything it would block.
// HSTS is left out locally: preview runs on plain http://localhost.
const vercel = JSON.parse(readFileSync(new URL('./vercel.json', import.meta.url), 'utf8')) as {
  headers: { source: string; headers: { key: string; value: string }[] }[]
}
const productionHeaders = Object.fromEntries(
  vercel.headers
    .find((h) => h.source === '/(.*)')!
    .headers.filter((h) => h.key !== 'Strict-Transport-Security')
    .map((h) => [h.key, h.value]),
)

const apiTarget = process.env.API_URL ?? 'http://localhost:5175'

// https://vite.dev/config/
export default defineConfig({
  plugins: [react(), tailwindcss()],
  server: {
    // Same-origin in development: the session cookie stays first-party and no CORS is needed.
    // API_URL lets you point the dev server at another API instance.
    proxy: { '/api': apiTarget },
  },
  preview: {
    proxy: { '/api': apiTarget },
    headers: productionHeaders,
  },
  test: {
    environment: 'jsdom',
    setupFiles: ['./src/test/setup.ts'],
    include: ['src/**/*.test.{ts,tsx}'],
    coverage: {
      provider: 'v8',
      reporter: ['text', 'html', 'json-summary'],
      include: ['src/lib/**', 'src/api/client.ts', 'src/features/scenarios/changeForm.ts', 'src/features/scenarios/resultHelpers.ts'],
      // The logic modules the money and input rules depend on must stay well tested.
      thresholds: { lines: 90, functions: 90, branches: 85, statements: 90 },
    },
  },
})
