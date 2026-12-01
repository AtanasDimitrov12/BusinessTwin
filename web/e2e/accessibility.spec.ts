import AxeBuilder from '@axe-core/playwright'
import type { Page } from '@playwright/test'
import { completeSetup, expect, register, saveHirePlan, test } from './fixtures'

/** WCAG 2.1 A/AA checks with axe-core. Serious and critical violations fail the test. */
async function expectAccessible(page: Page, name: string) {
  const results = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa']).analyze()
  const blocking = results.violations
    .filter((v) => v.impact === 'serious' || v.impact === 'critical')
    .map((v) => `${v.id} (${v.impact}): ${v.help} → ${v.nodes.slice(0, 3).map((n) => `${n.target.join(' ')} ${n.html.slice(0, 160)} [${n.failureSummary?.split('\n').pop()?.trim()}]`).join(' | ')}`)
  expect(blocking, `accessibility of ${name}`).toEqual([])
}

test('public pages are accessible', async ({ page }) => {
  for (const [path, heading] of [
    ['/', 'Test business decisions before you make them.'],
    ['/login', 'Welcome back'],
    ['/register', 'Test your first decision'],
  ] as const) {
    await page.goto(path)
    await expect(page.getByRole('heading', { level: 1, name: heading })).toBeVisible()
    await expectAccessible(page, path)
  }
})

test('the owner area is accessible', async ({ page }) => {
  await register(page)
  await expectAccessible(page, 'setup wizard')
  await completeSetup(page)
  await expectAccessible(page, 'baseline dashboard')
  await saveHirePlan(page)
  await expectAccessible(page, 'plan outcome')
  for (const path of ['/app/decide', '/app/plans', '/app/assumptions']) {
    await page.goto(path)
    await page.waitForLoadState('networkidle')
    await expectAccessible(page, path)
  }
})
