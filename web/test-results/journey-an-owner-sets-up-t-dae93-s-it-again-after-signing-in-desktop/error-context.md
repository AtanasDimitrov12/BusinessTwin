# Instructions

- Following Playwright test failed.
- Explain why, be concise, respect Playwright best practices.
- Provide a snippet of code with the fix, if possible.

# Test info

- Name: journey.spec.ts >> an owner sets up the salon, tests a hire, saves it and finds it again after signing in
- Location: e2e/journey.spec.ts:3:1

# Error details

```
Error: locator.click: Error: strict mode violation: getByRole('link', { name: 'Test a decision' }) resolved to 3 elements:
    1) <a href="/app/decide" data-discover="true" class="group flex items-center gap-3 rounded-[10px] px-3 py-2 text-[15px] transition-colors text-ink/80 hover:bg-black/[0.035] hover:text-ink">…</a> aka getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Test a decision' })
    2) <a href="/app/decide" data-discover="true" class="inline-flex items-center justify-center gap-1.5 whitespace-nowrap rounded-full border border-transparent font-semibold select-none transition-[color,background-color,border-color,box-shadow,translate,scale] duration-150 ease-out active:scale-[0.97] disabled:cursor-not-allowed disabled:opacity-40 disabled:active:scale-100 px-5 py-2.5 text-[15px] bg-ink text-white hover:shadow-[0_0_0_3px_var(--color-surface),0_0_0_5px_var(--color-teal)] ">Test a decision</a> aka getByRole('link', { name: 'Test a decision' }).nth(1)
    3) <a href="/app/decide" data-discover="true" class="inline-flex items-center justify-center gap-1.5 whitespace-nowrap rounded-full border border-transparent font-semibold select-none transition-[color,background-color,border-color,box-shadow,translate,scale] duration-150 ease-out active:scale-[0.97] disabled:cursor-not-allowed disabled:opacity-40 disabled:active:scale-100 px-5 py-2.5 text-[15px] bg-white text-ink hover:bg-teal hover:text-ink w-full">Test a decision</a> aka getByRole('link', { name: 'Test a decision' }).nth(2)

Call log:
  - waiting for getByRole('link', { name: 'Test a decision' })

```

# Page snapshot

```yaml
- generic [ref=e3]:
  - complementary [ref=e4]:
    - generic [ref=e6]:
      - link "Business Twin home" [ref=e7] [cursor=pointer]:
        - /url: /app
        - img "Business Twin" [ref=e8]
      - generic [ref=e9]: Salon Fictief
    - navigation "Main" [ref=e10]:
      - link "My salon" [ref=e11] [cursor=pointer]:
        - /url: /app
      - link "Test a decision" [ref=e15] [cursor=pointer]:
        - /url: /app/decide
      - link "Plans & compare" [ref=e18] [cursor=pointer]:
        - /url: /app/plans
      - link "Assumptions" [ref=e23] [cursor=pointer]:
        - /url: /app/assumptions
    - generic [ref=e26]:
      - link "Salon figures" [ref=e27] [cursor=pointer]:
        - /url: /app/setup
      - button "Signed-in devices 1 signed in" [ref=e31]:
        - text: Signed-in devices
        - generic "1 signed in" [ref=e35]: "1"
      - button "Change password" [ref=e36]
      - button "Sign out" [ref=e40]
      - button "Delete account" [ref=e44]
  - generic [ref=e48]:
    - main [ref=e49]:
      - generic [ref=e50]:
        - generic [ref=e51]:
          - generic [ref=e52]:
            - heading "Salon Fictief" [level=1] [ref=e53]
            - paragraph [ref=e54]: "Your salon in a normal month: the starting point every decision is compared with."
          - generic [ref=e55]:
            - link "Correct figures" [ref=e56] [cursor=pointer]:
              - /url: /app/setup
            - link "Test a decision" [ref=e60] [cursor=pointer]:
              - /url: /app/decide
        - generic [ref=e63]:
          - text: 8 values come from the sample salon.
          - link "Replace them with your own figures" [ref=e64] [cursor=pointer]:
            - /url: /app/setup
          - text: for results that fit your salon.
        - generic [ref=e65]:
          - generic [ref=e66]:
            - generic [ref=e67]: Customers served
            - generic [ref=e69]: "420"
            - generic [ref=e70]: 94% of team time used
          - generic [ref=e71]:
            - generic [ref=e72]: Sales
            - generic [ref=e74]: €17,640
            - generic [ref=e75]: 420 × €42.00
          - generic [ref=e76]:
            - generic [ref=e77]: Contribution
            - generic [ref=e79]: €15,120
            - generic [ref=e80]: sales − cost of services
          - generic [ref=e81]:
            - generic [ref=e82]: Monthly result
            - generic [ref=e84]: €2,620
            - generic [ref=e85]: profit per month
            - generic [ref=e86]: contribution − fixed costs
        - generic [ref=e87]:
          - generic [ref=e88]:
            - heading "Business map" [level=2] [ref=e89]
            - paragraph [ref=e90]: How your numbers connect, from customers to the monthly result.
            - generic "Business map" [ref=e91]:
              - generic [ref=e92]:
                - generic [ref=e93]:
                  - generic [ref=e94]: Customer demand
                  - generic [ref=e95]: "420"
                  - generic [ref=e96]: visits wanted / month
                - generic [ref=e97]:
                  - generic [ref=e98]: Team capacity
                  - generic [ref=e99]: "448"
                  - generic [ref=e100]: visits possible / month
              - generic [ref=e101]: the smaller of the two
              - generic [ref=e106]:
                - generic [ref=e107]: Customers served
                - generic [ref=e108]: "420"
                - generic [ref=e109]: 94% of capacity
              - generic [ref=e113]:
                - generic [ref=e114]:
                  - generic [ref=e115]: Sales
                  - generic [ref=e116]: €17,640
                  - generic [ref=e117]: × €42.00 per visit
                - generic [ref=e118]:
                  - generic [ref=e119]: Cost of services
                  - generic [ref=e120]: €2,520
                  - generic [ref=e121]: × €6.00 per visit
              - generic [ref=e122]: sales − cost of services
              - generic [ref=e127]:
                - generic [ref=e128]: Contribution
                - generic [ref=e129]: €15,120
                - generic [ref=e130]: left to pay fixed costs
              - generic [ref=e131]: contribution − fixed costs
              - generic [ref=e135]:
                - generic [ref=e136]:
                  - generic [ref=e137]: Fixed costs
                  - generic [ref=e138]: €12,500
                  - generic [ref=e139]: wages, rent, other
                - generic [ref=e140]:
                  - generic [ref=e141]: Monthly result
                  - generic [ref=e142]: €2,620
                  - generic [ref=e143]: per month
          - generic [ref=e144]:
            - generic [ref=e145]:
              - heading "Monthly breakdown" [level=3] [ref=e146]
              - generic [ref=e147]:
                - generic [ref=e148]:
                  - term [ref=e149]: Sales
                  - definition [ref=e150]: €17,640
                - generic [ref=e151]:
                  - term [ref=e152]: Cost of services
                  - definition [ref=e153]: − €2,520
                - generic [ref=e154]:
                  - term [ref=e155]: Contribution
                  - definition [ref=e156]: €15,120
                - generic [ref=e157]:
                  - term [ref=e158]: Fixed costs
                  - definition [ref=e159]: − €12,500
                - generic [ref=e160]:
                  - term [ref=e161]: Monthly result
                  - definition [ref=e162]: €2,620
                - generic [ref=e163]:
                  - term [ref=e164]: Cash after one month
                  - definition [ref=e165]: €8,620
              - paragraph [ref=e166]:
                - text: All figures
                - generic "Calculated by Business Twin from your inputs." [ref=e168]: Calculated
                - text: from your inputs.
            - generic [ref=e169]:
              - generic [ref=e170]: Free capacity
              - generic [ref=e171]: "28"
              - generic [ref=e172]: visits a month unused (94% booked)
              - link "Test a decision" [ref=e173] [cursor=pointer]:
                - /url: /app/decide
        - generic [ref=e174]:
          - heading "What you entered" [level=2] [ref=e175]
          - generic [ref=e176]:
            - generic [ref=e177]:
              - term [ref=e178]: Customers per month
              - definition [ref=e179]:
                - text: "420"
                - generic "Value from a sample salon. Replace it with your own." [ref=e181]: Sample
            - generic [ref=e182]:
              - term [ref=e183]: Average price per visit
              - definition [ref=e184]:
                - text: €42.00
                - generic "Value from a sample salon. Replace it with your own." [ref=e186]: Sample
            - generic [ref=e187]:
              - term [ref=e188]: Cost per visit
              - definition [ref=e189]:
                - text: €6.00
                - generic "Value from a sample salon. Replace it with your own." [ref=e191]: Sample
            - generic [ref=e192]:
              - term [ref=e193]: Staff hours with customers
              - definition [ref=e194]:
                - text: 560 h / month
                - generic "Value from a sample salon. Replace it with your own." [ref=e196]: Sample
            - generic [ref=e197]:
              - term [ref=e198]: Time per visit
              - definition [ref=e199]:
                - text: 1.25 h
                - generic "Value from a sample salon. Replace it with your own." [ref=e201]: Sample
            - generic [ref=e202]:
              - term [ref=e203]: Wages
              - definition [ref=e204]:
                - text: €9,000.00
                - generic "Value from a sample salon. Replace it with your own." [ref=e206]: Sample
            - generic [ref=e207]:
              - term [ref=e208]: Other fixed costs
              - definition [ref=e209]:
                - text: €3,500.00
                - generic "Value from a sample salon. Replace it with your own." [ref=e211]: Sample
            - generic [ref=e212]:
              - term [ref=e213]: Cash in the bank today
              - definition [ref=e214]:
                - text: €6,000.00
                - generic "Value from a sample salon. Replace it with your own." [ref=e216]: Sample
    - contentinfo [ref=e217]: Business Twin shows estimates based on your own figures and assumptions. It is not a forecast and not financial advice.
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
     |                                                             ^ Error: locator.click: Error: strict mode violation: getByRole('link', { name: 'Test a decision' }) resolved to 3 elements:
  68 |   await page.getByRole('button', { name: /Hire a worker/ }).click()
  69 |   await expect(page.getByRole('heading', { name: 'Three cases, month by month' })).toBeVisible()
  70 |   await page.getByRole('button', { name: 'Save plan' }).click()
  71 |   await expect(page).toHaveURL(/\/app\/plans\/[0-9a-f-]{36}$/)
  72 |   await expect(page.getByRole('heading', { level: 1, name: 'Hire a stylist' })).toBeVisible()
  73 |   return page.url().split('/').pop()!
  74 | }
  75 | 
```