import { test as base, expect, type Page } from '@playwright/test'

export const PASSWORD = 'Correct-horse-1'

/**
 * Every test fails if the page logs a JavaScript error or the browser blocks something under the Content Security
 * Policy. Failed API calls the app expects (e.g. 401 while signed out) are not errors here.
 */
export const test = base.extend<{ failOnPageErrors: void }>({
  failOnPageErrors: [
    async ({ page }, use, testInfo) => {
      const problems: string[] = []
      page.on('pageerror', (e) => problems.push(`page error: ${e.message}`))
      page.on('console', (m) => {
        const text = m.text()
        if (m.type() === 'error' && !text.startsWith('Failed to load resource')) problems.push(`console: ${text}`)
        if (/Content Security Policy|Refused to (load|execute|apply|connect)/.test(text)) problems.push(`CSP: ${text}`)
      })
      await use()
      // A test that provokes a CSP block on purpose marks itself with test.info().annotations type "expects-csp-block".
      const allowCsp = testInfo.annotations.some((a) => a.type === 'expects-csp-block')
      expect(problems.filter((p) => !(allowCsp && /Content Security Policy|Refused to/.test(p))), 'browser errors during the test').toEqual([])
    },
    { auto: true },
  ],
})
export { expect }

export const newEmail = (label = 'owner') => `${label}-${Date.now()}-${Math.random().toString(36).slice(2, 8)}@example.test`

/** Creates an account through the UI. Lands on the setup wizard. */
export async function register(page: Page, email = newEmail()) {
  await page.goto('/register')
  await page.getByLabel('Email').fill(email)
  await page.getByLabel('Password', { exact: true }).fill(PASSWORD)
  await page.getByRole('button', { name: 'Create account' }).click()
  await expect(page).toHaveURL(/\/app\/setup$/)
  return email
}

export async function signIn(page: Page, email: string, password = PASSWORD) {
  await page.goto('/login')
  await page.getByLabel('Email').fill(email)
  await page.getByLabel('Password', { exact: true }).fill(password)
  await page.getByRole('button', { name: 'Sign in' }).click()
}

/** Runs the setup wizard with the sample salon's figures. Lands on the baseline dashboard. */
export async function completeSetup(page: Page, salon = 'Salon Fictief') {
  await page.getByLabel('Salon name').fill(salon)
  for (let step = 0; step < 4; step++) await page.getByRole('button', { name: 'Continue' }).click()
  await expect(page.getByRole('heading', { name: 'Check your figures' })).toBeVisible()
  await page.getByRole('button', { name: 'Save and see my salon' }).click()
  await expect(page).toHaveURL(/\/app$/)
  await expect(page.getByRole('heading', { name: salon })).toBeVisible()
}

/** Opens the sidebar on small screens, where it is behind a menu button. */
export async function openMenu(page: Page) {
  const menu = page.getByRole('button', { name: 'Open menu' })
  if (await menu.isVisible()) await menu.click()
}

/** Builds and saves a hire plan from the default values. Lands on the plan's outcome page. */
export async function saveHirePlan(page: Page) {
  await openMenu(page)
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Test a decision' }).click()
  await page.getByRole('button', { name: /Hire a worker/ }).click()
  await expect(page.getByRole('heading', { name: 'Three cases, month by month' })).toBeVisible()
  await page.getByRole('button', { name: 'Save plan' }).click()
  await expect(page).toHaveURL(/\/app\/plans\/[0-9a-f-]{36}$/)
  await expect(page.getByRole('heading', { level: 1, name: 'Hire a stylist' })).toBeVisible()
  return page.url().split('/').pop()!
}
