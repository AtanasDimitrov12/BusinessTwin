import { completeSetup, expect, openMenu, register, saveHirePlan, signIn, test, PASSWORD } from './fixtures'

test('deleting the account asks for the password and then removes everything', async ({ page }) => {
  const email = await register(page)
  await completeSetup(page)
  await saveHirePlan(page)

  await openMenu(page)
  await page.getByRole('button', { name: 'Delete account' }).click()
  const dialog = page.getByRole('dialog', { name: 'Delete account' })
  await dialog.getByLabel('Your password').fill('Not-my-password-1')
  await dialog.getByRole('button', { name: 'Delete everything' }).click()
  await expect(dialog.getByText('This is not your current password.')).toBeVisible()

  await dialog.getByLabel('Your password').fill(PASSWORD)
  await dialog.getByRole('button', { name: 'Delete everything' }).click()
  await expect(page).toHaveURL('/')

  await signIn(page, email)
  await expect(page.getByText('Email or password is incorrect.')).toBeVisible()
})

test('changing the password signs out the other device but keeps this one', async ({ page, browser }) => {
  const email = await register(page)
  await completeSetup(page)
  const phone = await browser.newPage()
  await signIn(phone, email)
  await expect(phone).toHaveURL(/\/app$/)

  await openMenu(page)
  await page.getByRole('button', { name: 'Change password' }).click()
  const dialog = page.getByRole('dialog', { name: 'Change password' })
  await expect(dialog.getByText(/1 other device will be signed out/)).toBeVisible()
  await dialog.getByLabel('Current password').fill(PASSWORD)
  await dialog.getByLabel('New password', { exact: true }).fill('Battery-staple-2')
  await dialog.getByLabel('Repeat new password').fill('Battery-staple-2')
  await dialog.getByRole('button', { name: 'Change and sign out others' }).click()
  await expect(page.getByRole('heading', { name: 'Password changed' })).toBeVisible()

  await phone.reload()
  await expect(phone).toHaveURL(/\/login$/)
  await page.getByRole('button', { name: 'Done' }).click()
  await page.reload()
  await expect(page).toHaveURL(/\/app$/)
  await phone.close()
})

test('two devices editing the same plan: the second save is stopped, not lost', async ({ page, browser }) => {
  const email = await register(page)
  await completeSetup(page)
  const planId = await saveHirePlan(page)

  const laptop = page
  const phone = await browser.newPage()
  await signIn(phone, email)
  await expect(phone).toHaveURL(/\/app$/)

  await laptop.goto(`/app/decide/${planId}`)
  await phone.goto(`/app/decide/${planId}`)
  await phone.getByLabel('Plan name').fill('Saved on the phone')
  await phone.getByRole('button', { name: 'Save changes' }).click()
  await expect(phone.getByRole('heading', { level: 1, name: 'Saved on the phone' })).toBeVisible()

  await laptop.getByLabel('Plan name').fill('Saved on the laptop')
  await laptop.getByRole('button', { name: 'Save changes' }).click()
  await expect(laptop.getByText('Changed on another device')).toBeVisible()
  await laptop.getByRole('button', { name: 'Keep my version' }).click()
  await expect(laptop.getByRole('heading', { level: 1, name: 'Saved on the laptop' })).toBeVisible()
  await phone.close()
})
