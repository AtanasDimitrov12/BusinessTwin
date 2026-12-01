import { expect, test } from './fixtures'

test('pages are served with the production security headers', async ({ request }) => {
  const response = await request.get('/')
  const headers = response.headers()
  expect(headers['content-security-policy']).toContain("script-src 'self'")
  expect(headers['content-security-policy']).toContain("frame-ancestors 'none'")
  expect(headers['x-content-type-options']).toBe('nosniff')
  expect(headers['x-frame-options']).toBe('DENY')
  expect(headers['referrer-policy']).toBe('strict-origin-when-cross-origin')
})

test('the CSP blocks a script injected from another site', async ({ page }) => {
  test.info().annotations.push({ type: 'expects-csp-block', description: 'injects a foreign script on purpose' })
  const blocked: string[] = []
  page.on('console', (m) => {
    if (/Content Security Policy/.test(m.text())) blocked.push(m.text())
  })
  await page.goto('/')
  const ran = await page.evaluate(
    () =>
      new Promise<boolean>((resolve) => {
        const s = document.createElement('script')
        s.src = 'https://example.com/evil.js'
        s.onload = () => resolve(true)
        s.onerror = () => resolve(false)
        document.head.appendChild(s)
      }),
  )
  expect(ran).toBe(false)
  expect(blocked.length).toBeGreaterThan(0)
})

test('API responses are not cacheable and carry their own security headers', async ({ request }) => {
  const response = await request.get('/api/health/live')
  expect(response.ok()).toBe(true)
  expect(response.headers()['cache-control']).toBe('no-store')
  expect(response.headers()['x-content-type-options']).toBe('nosniff')
  expect(response.headers()['server-timing']).toMatch(/^app;dur=/)
})
