# Instructions

- Following Playwright test failed.
- Explain why, be concise, respect Playwright best practices.
- Provide a snippet of code with the fix, if possible.

# Test info

- Name: journey.spec.ts >> an owner sets up the salon, tests a hire, saves it and finds it again after signing in
- Location: e2e/journey.spec.ts:3:1

# Error details

```
Error: locator.click: Error: strict mode violation: getByRole('link', { name: 'Test a decision' }) resolved to 2 elements:
    1) <a href="/app/decide" data-discover="true" class="inline-flex items-center justify-center gap-1.5 whitespace-nowrap rounded-full border border-transparent font-semibold select-none transition-[color,background-color,border-color,box-shadow,translate,scale] duration-150 ease-out active:scale-[0.97] disabled:cursor-not-allowed disabled:opacity-40 disabled:active:scale-100 px-5 py-2.5 text-[15px] bg-ink text-white hover:shadow-[0_0_0_3px_var(--color-surface),0_0_0_5px_var(--color-teal)] ">Test a decision</a> aka getByRole('link', { name: 'Test a decision' }).first()
    2) <a href="/app/decide" data-discover="true" class="inline-flex items-center justify-center gap-1.5 whitespace-nowrap rounded-full border border-transparent font-semibold select-none transition-[color,background-color,border-color,box-shadow,translate,scale] duration-150 ease-out active:scale-[0.97] disabled:cursor-not-allowed disabled:opacity-40 disabled:active:scale-100 px-5 py-2.5 text-[15px] bg-white text-ink hover:bg-teal hover:text-ink w-full">Test a decision</a> aka getByRole('link', { name: 'Test a decision' }).nth(1)

Call log:
  - waiting for getByRole('link', { name: 'Test a decision' })

```

# Page snapshot

```yaml
- generic [ref=e3]:
  - generic [ref=e4]:
    - link "Business Twin home" [ref=e5] [cursor=pointer]:
      - /url: /app
      - img "Business Twin" [ref=e6]
    - button "Open menu" [expanded] [active] [ref=e8]
  - complementary [ref=e11]:
    - generic [ref=e12]:
      - generic [ref=e13]:
        - link "Business Twin home" [ref=e14] [cursor=pointer]:
          - /url: /app
          - img "Business Twin" [ref=e15]
        - generic [ref=e16]: Salon Fictief
      - button "Close menu" [ref=e18]
    - navigation "Main" [ref=e22]:
      - link "My salon" [ref=e23] [cursor=pointer]:
        - /url: /app
      - link "Test a decision" [ref=e27] [cursor=pointer]:
        - /url: /app/decide
      - link "Plans & compare" [ref=e30] [cursor=pointer]:
        - /url: /app/plans
      - link "Assumptions" [ref=e35] [cursor=pointer]:
        - /url: /app/assumptions
    - generic [ref=e38]:
      - link "Salon figures" [ref=e39] [cursor=pointer]:
        - /url: /app/setup
      - button "Signed-in devices 1 signed in" [ref=e43]:
        - text: Signed-in devices
        - generic "1 signed in" [ref=e47]: "1"
      - button "Change password" [ref=e48]
      - button "Sign out" [ref=e52]
      - button "Delete account" [ref=e56]
  - generic [ref=e60]:
    - main [ref=e61]:
      - generic [ref=e62]:
        - generic [ref=e63]:
          - generic [ref=e64]:
            - heading "Salon Fictief" [level=1] [ref=e65]
            - paragraph [ref=e66]: "Your salon in a normal month: the starting point every decision is compared with."
          - generic [ref=e67]:
            - link "Correct figures" [ref=e68] [cursor=pointer]:
              - /url: /app/setup
            - link "Test a decision" [ref=e72] [cursor=pointer]:
              - /url: /app/decide
        - generic [ref=e75]:
          - text: 8 values come from the sample salon.
          - link "Replace them with your own figures" [ref=e76] [cursor=pointer]:
            - /url: /app/setup
          - text: for results that fit your salon.
        - generic [ref=e77]:
          - generic [ref=e78]:
            - generic [ref=e79]: Customers served
            - generic [ref=e81]: "420"
            - generic [ref=e82]: 94% of team time used
          - generic [ref=e83]:
            - generic [ref=e84]: Sales
            - generic [ref=e86]: €17,640
            - generic [ref=e87]: 420 × €42.00
          - generic [ref=e88]:
            - generic [ref=e89]: Contribution
            - generic [ref=e91]: €15,120
            - generic [ref=e92]: sales − cost of services
          - generic [ref=e93]:
            - generic [ref=e94]: Monthly result
            - generic [ref=e96]: €2,620
            - generic [ref=e97]: profit per month
            - generic [ref=e98]: contribution − fixed costs
        - generic [ref=e99]:
          - generic [ref=e100]:
            - heading "Business map" [level=2] [ref=e101]
            - paragraph [ref=e102]: How your numbers connect, from customers to the monthly result.
            - generic "Business map" [ref=e103]:
              - generic [ref=e104]:
                - generic [ref=e105]:
                  - generic [ref=e106]: Customer demand
                  - generic [ref=e107]: "420"
                  - generic [ref=e108]: visits wanted / month
                - generic [ref=e109]:
                  - generic [ref=e110]: Team capacity
                  - generic [ref=e111]: "448"
                  - generic [ref=e112]: visits possible / month
              - generic [ref=e113]: the smaller of the two
              - generic [ref=e118]:
                - generic [ref=e119]: Customers served
                - generic [ref=e120]: "420"
                - generic [ref=e121]: 94% of capacity
              - generic [ref=e125]:
                - generic [ref=e126]:
                  - generic [ref=e127]: Sales
                  - generic [ref=e128]: €17,640
                  - generic [ref=e129]: × €42.00 per visit
                - generic [ref=e130]:
                  - generic [ref=e131]: Cost of services
                  - generic [ref=e132]: €2,520
                  - generic [ref=e133]: × €6.00 per visit
              - generic [ref=e134]: sales − cost of services
              - generic [ref=e139]:
                - generic [ref=e140]: Contribution
                - generic [ref=e141]: €15,120
                - generic [ref=e142]: left to pay fixed costs
              - generic [ref=e143]: contribution − fixed costs
              - generic [ref=e147]:
                - generic [ref=e148]:
                  - generic [ref=e149]: Fixed costs
                  - generic [ref=e150]: €12,500
                  - generic [ref=e151]: wages, rent, other
                - generic [ref=e152]:
                  - generic [ref=e153]: Monthly result
                  - generic [ref=e154]: €2,620
                  - generic [ref=e155]: per month
          - generic [ref=e156]:
            - generic [ref=e157]:
              - heading "Monthly breakdown" [level=3] [ref=e158]
              - generic [ref=e159]:
                - generic [ref=e160]:
                  - term [ref=e161]: Sales
                  - definition [ref=e162]: €17,640
                - generic [ref=e163]:
                  - term [ref=e164]: Cost of services
                  - definition [ref=e165]: − €2,520
                - generic [ref=e166]:
                  - term [ref=e167]: Contribution
                  - definition [ref=e168]: €15,120
                - generic [ref=e169]:
                  - term [ref=e170]: Fixed costs
                  - definition [ref=e171]: − €12,500
                - generic [ref=e172]:
                  - term [ref=e173]: Monthly result
                  - definition [ref=e174]: €2,620
                - generic [ref=e175]:
                  - term [ref=e176]: Cash after one month
                  - definition [ref=e177]: €8,620
              - paragraph [ref=e178]:
                - text: All figures
                - generic "Calculated by Business Twin from your inputs." [ref=e180]: Calculated
                - text: from your inputs.
            - generic [ref=e181]:
              - generic [ref=e182]: Free capacity
              - generic [ref=e183]: "28"
              - generic [ref=e184]: visits a month unused (94% booked)
              - link "Test a decision" [ref=e185] [cursor=pointer]:
                - /url: /app/decide
        - generic [ref=e186]:
          - heading "What you entered" [level=2] [ref=e187]
          - generic [ref=e188]:
            - generic [ref=e189]:
              - term [ref=e190]: Customers per month
              - definition [ref=e191]:
                - text: "420"
                - generic "Value from a sample salon. Replace it with your own." [ref=e193]: Sample
            - generic [ref=e194]:
              - term [ref=e195]: Average price per visit
              - definition [ref=e196]:
                - text: €42.00
                - generic "Value from a sample salon. Replace it with your own." [ref=e198]: Sample
            - generic [ref=e199]:
              - term [ref=e200]: Cost per visit
              - definition [ref=e201]:
                - text: €6.00
                - generic "Value from a sample salon. Replace it with your own." [ref=e203]: Sample
            - generic [ref=e204]:
              - term [ref=e205]: Staff hours with customers
              - definition [ref=e206]:
                - text: 560 h / month
                - generic "Value from a sample salon. Replace it with your own." [ref=e208]: Sample
            - generic [ref=e209]:
              - term [ref=e210]: Time per visit
              - definition [ref=e211]:
                - text: 1.25 h
                - generic "Value from a sample salon. Replace it with your own." [ref=e213]: Sample
            - generic [ref=e214]:
              - term [ref=e215]: Wages
              - definition [ref=e216]:
                - text: €9,000.00
                - generic "Value from a sample salon. Replace it with your own." [ref=e218]: Sample
            - generic [ref=e219]:
              - term [ref=e220]: Other fixed costs
              - definition [ref=e221]:
                - text: €3,500.00
                - generic "Value from a sample salon. Replace it with your own." [ref=e223]: Sample
            - generic [ref=e224]:
              - term [ref=e225]: Cash in the bank today
              - definition [ref=e226]:
                - text: €6,000.00
                - generic "Value from a sample salon. Replace it with your own." [ref=e228]: Sample
    - contentinfo [ref=e229]: Business Twin shows estimates based on your own figures and assumptions. It is not a forecast and not financial advice.
```

# Test source

```ts
  1  | import { test as base, expect, type Page } from '@playwright/test'
  2  | 
  3  | export const PASSWORD = 'Correct-horse-1'
  4  | 
  5  | /**
  6  |  * Every test fails if the page logs a JavaScript error or the browser blocks something under the Content Security
  7  |  * Policy. Failed API calls the app expects (e.g. 401 while signed out) are not errors here.
  8  |  */
  9  | export const test = base.extend<{ failOnPageErrors: void }>({
  10 |   failOnPageErrors: [
  11 |     async ({ page }, use, testInfo) => {
  12 |       const problems: string[] = []
  13 |       page.on('pageerror', (e) => problems.push(`page error: ${e.message}`))
  14 |       page.on('console', (m) => {
  15 |         const text = m.text()
  16 |         if (m.type() === 'error' && !text.startsWith('Failed to load resource')) problems.push(`console: ${text}`)
  17 |         if (/Content Security Policy|Refused to (load|execute|apply|connect)/.test(text)) problems.push(`CSP: ${text}`)
  18 |       })
  19 |       await use()
  20 |       // A test that provokes a CSP block on purpose marks itself with test.info().annotations type "expects-csp-block".
  21 |       const allowCsp = testInfo.annotations.some((a) => a.type === 'expects-csp-block')
  22 |       expect(problems.filter((p) => !(allowCsp && /Content Security Policy|Refused to/.test(p))), 'browser errors during the test').toEqual([])
  23 |     },
  24 |     { auto: true },
  25 |   ],
  26 | })
  27 | export { expect }
  28 | 
  29 | export const newEmail = (label = 'owner') => `${label}-${Date.now()}-${Math.random().toString(36).slice(2, 8)}@example.test`
  30 | 
  31 | /** Creates an account through the UI. Lands on the setup wizard. */
  32 | export async function register(page: Page, email = newEmail()) {
  33 |   await page.goto('/register')
  34 |   await page.getByLabel('Email').fill(email)
  35 |   await page.getByLabel('Password', { exact: true }).fill(PASSWORD)
  36 |   await page.getByRole('button', { name: 'Create account' }).click()
  37 |   await expect(page).toHaveURL(/\/app\/setup$/)
  38 |   return email
  39 | }
  40 | 
  41 | export async function signIn(page: Page, email: string, password = PASSWORD) {
  42 |   await page.goto('/login')
  43 |   await page.getByLabel('Email').fill(email)
  44 |   await page.getByLabel('Password', { exact: true }).fill(password)
  45 |   await page.getByRole('button', { name: 'Sign in' }).click()
  46 | }
  47 | 
  48 | /** Runs the setup wizard with the sample salon's figures. Lands on the baseline dashboard. */
  49 | export async function completeSetup(page: Page, salon = 'Salon Fictief') {
  50 |   await page.getByLabel('Salon name').fill(salon)
  51 |   for (let step = 0; step < 4; step++) await page.getByRole('button', { name: 'Continue' }).click()
  52 |   await expect(page.getByRole('heading', { name: 'Check your figures' })).toBeVisible()
  53 |   await page.getByRole('button', { name: 'Save and see my salon' }).click()
  54 |   await expect(page).toHaveURL(/\/app$/)
  55 |   await expect(page.getByRole('heading', { name: salon })).toBeVisible()
  56 | }
  57 | 
  58 | /** Opens the sidebar on small screens, where it is behind a menu button. */
  59 | export async function openMenu(page: Page) {
  60 |   const menu = page.getByRole('button', { name: 'Open menu' })
  61 |   if (await menu.isVisible()) await menu.click()
  62 | }
  63 | 
  64 | /** Builds and saves a hire plan from the default values. Lands on the plan's outcome page. */
  65 | export async function saveHirePlan(page: Page) {
  66 |   await openMenu(page)
> 67 |   await page.getByRole('link', { name: 'Test a decision' }).click()
     |                                                             ^ Error: locator.click: Error: strict mode violation: getByRole('link', { name: 'Test a decision' }) resolved to 2 elements:
  68 |   await page.getByRole('button', { name: /Hire a worker/ }).click()
  69 |   await expect(page.getByRole('heading', { name: 'Three cases, month by month' })).toBeVisible()
  70 |   await page.getByRole('button', { name: 'Save plan' }).click()
  71 |   await expect(page).toHaveURL(/\/app\/plans\/[0-9a-f-]{36}$/)
  72 |   await expect(page.getByRole('heading', { level: 1, name: 'Hire a stylist' })).toBeVisible()
  73 |   return page.url().split('/').pop()!
  74 | }
  75 | 
```