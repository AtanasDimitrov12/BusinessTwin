import { completeSetup, expect, openMenu, register, saveHirePlan, signIn, test } from './fixtures'

test('an owner sets up the salon, tests a hire, saves it and finds it again after signing in', async ({ page }) => {
  const email = await register(page)
  await completeSetup(page)

  // Baseline dashboard: today's figures, calculated by the API.
  await expect(page.getByRole('heading', { name: 'Business map' })).toBeVisible()
  await expect(page.getByText('Monthly result').first()).toBeVisible()

  // Test a decision with a live three-case preview, then save it.
  const planId = await saveHirePlan(page)
  await expect(page.getByRole('heading', { name: 'Cash in the bank' })).toBeVisible()
  await expect(page.getByRole('heading', { name: 'What changes and why' })).toBeVisible()
  await expect(page.getByText(/Cash stays above zero|Cash could run out/)).toBeVisible()

  // Switching the case changes what is shown.
  await page.getByRole('radio', { name: 'Pessimistic' }).first().click()
  await expect(page.getByText(/Pessimistic case · over 12 months/)).toBeVisible()

  // Plans & compare lists it.
  await openMenu(page)
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: /Plans & compare/ }).click()
  await expect(page.getByRole('heading', { name: 'Your plans' })).toBeVisible()
  await expect(page.getByText('Hire a stylist').first()).toBeVisible()

  // Sign out and back in: the plan is still there (stored on the server, not in the browser).
  await openMenu(page)
  await page.getByRole('button', { name: 'Sign out' }).click()
  await expect(page).toHaveURL('/')
  await signIn(page, email)
  await expect(page).toHaveURL(/\/app$/)
  await page.goto(`/app/plans/${planId}`)
  await expect(page.getByRole('heading', { level: 1, name: 'Hire a stylist' })).toBeVisible()
})

test('a deep link survives a page reload (SPA fallback) and the assumptions page explains the model', async ({ page }) => {
  await register(page)
  await completeSetup(page)
  await page.goto('/app/assumptions')
  await page.reload()
  await expect(page.getByRole('heading', { name: 'Assumptions' })).toBeVisible()
  await expect(page.getByRole('heading', { name: 'How the numbers are worked out' })).toBeVisible()
})
