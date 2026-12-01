import { completeSetup, expect, newEmail, openMenu, PASSWORD, register, signIn, test } from './fixtures'

test('signed-out visitors are sent to sign in, and back to where they wanted to go afterwards', async ({ page }) => {
  const email = await register(page)
  await completeSetup(page)
  await openMenu(page)
  await page.getByRole('button', { name: 'Sign out' }).click()

  await page.goto('/app/assumptions')
  await expect(page).toHaveURL(/\/login$/)
  await signIn(page, email)
  await expect(page).toHaveURL(/\/app\/assumptions$/)
})

test('a wrong password is refused without saying whether the email exists', async ({ page }) => {
  const email = await register(page)
  await page.goto('/')
  await page.context().clearCookies()

  await signIn(page, email, 'Wrong-password-1')
  await expect(page.getByText('Email or password is incorrect.')).toBeVisible()
  await signIn(page, newEmail('nobody'), 'Wrong-password-1')
  await expect(page.getByText('Email or password is incorrect.')).toBeVisible()
  await expect(page).toHaveURL(/\/login$/)
})

test('a weak password is caught before sending, with the rules it still breaks', async ({ page }) => {
  await page.goto('/register')
  await page.getByLabel('Email').fill(newEmail())
  await page.getByLabel('Password', { exact: true }).fill('short')
  await page.getByRole('button', { name: 'Create account' }).click()

  await expect(page.getByText('Your password does not meet every rule yet.')).toBeVisible()
  await expect(page).toHaveURL(/\/register$/)
})

test('an email can only be registered once', async ({ page }) => {
  const email = await register(page)
  await page.context().clearCookies()
  await page.goto('/register')
  await page.getByLabel('Email').fill(email)
  await page.getByLabel('Password', { exact: true }).fill(PASSWORD)
  await page.getByRole('button', { name: 'Create account' }).click()
  await expect(page.getByText(/already taken/i)).toBeVisible()
})

test('the session cookie is HttpOnly and SameSite=Strict, so page scripts cannot read it', async ({ page }) => {
  await register(page)
  const cookies = await page.context().cookies()
  const session = cookies.find((c) => c.name.endsWith('bt_session'))
  expect(session, 'session cookie').toBeDefined()
  expect(session!.httpOnly).toBe(true)
  expect(session!.sameSite).toBe('Strict')
  expect(await page.evaluate(() => document.cookie)).not.toContain('bt_session')
})
