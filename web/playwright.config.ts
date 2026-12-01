import { defineConfig, devices } from '@playwright/test'

/**
 * End-to-end tests: the real stack in a real browser. PostgreSQL ← API (dotnet run) ← built web app (vite preview,
 * served with the production security headers from vercel.json, /api proxied to the API).
 *
 * Database: E2E_DATABASE (Npgsql connection string). Locally the default is a throwaway Docker container:
 *   docker run --rm -d -p 55432:5432 -e POSTGRES_PASSWORD=test postgres:18-alpine
 * The API creates the database and applies the migrations on start.
 */
const apiPort = 5288
const webPort = 4317
const database = process.env.E2E_DATABASE ?? 'Host=localhost;Port=55432;Database=bt_e2e;Username=postgres;Password=test'

export default defineConfig({
  testDir: './e2e',
  fullyParallel: true,
  forbidOnly: !!process.env.CI,
  retries: process.env.CI ? 1 : 0,
  workers: process.env.CI ? 2 : undefined,
  reporter: process.env.CI ? [['github'], ['html', { open: 'never' }]] : [['list'], ['html', { open: 'never' }]],
  timeout: 60_000,
  expect: { timeout: 10_000 },
  use: {
    baseURL: `http://127.0.0.1:${webPort}`,
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
  },
  projects: [
    { name: 'desktop', use: { ...devices['Desktop Chrome'] } },
    // The owner journey on a phone: salon owners often check numbers between appointments.
    { name: 'mobile', use: { ...devices['Pixel 7'] }, testMatch: /journey\.spec\.ts/ },
  ],
  webServer: [
    {
      command: `dotnet run --project ../api/BusinessTwin.Api --no-launch-profile --urls http://127.0.0.1:${apiPort}`,
      url: `http://127.0.0.1:${apiPort}/api/health`,
      timeout: 180_000,
      reuseExistingServer: !process.env.CI,
      env: {
        ASPNETCORE_ENVIRONMENT: 'Development',
        ConnectionStrings__Default: database,
        Database__MigrateOnStartup: 'true',
        // Real limits would throttle a test run that signs up dozens of owners from one address in a minute.
        RateLimiting__AuthPerMinute: '500',
      },
    },
    {
      command: `npm run build && npx vite preview --host 127.0.0.1 --port ${webPort} --strictPort`,
      url: `http://127.0.0.1:${webPort}`,
      timeout: 180_000,
      reuseExistingServer: !process.env.CI,
      env: { API_URL: `http://127.0.0.1:${apiPort}` },
    },
  ],
})
