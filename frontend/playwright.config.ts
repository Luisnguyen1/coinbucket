import { defineConfig } from '@playwright/test'

/**
 * Smoke harness for the pre-Hallmark UI audit. Runs against the Vite dev server
 * (`npm run dev`, http://localhost:5173) and uses the system Chrome channel so no
 * browser download is needed.
 */
export default defineConfig({
  testDir: './e2e',
  timeout: 180_000,
  fullyParallel: false,
  workers: 1,
  reporter: [['list']],
  use: {
    baseURL: process.env.E2E_BASE_URL ?? 'http://localhost:5173',
    channel: 'chrome',
    headless: true,
    viewport: { width: 1440, height: 900 },
    trace: 'off',
  },
})
