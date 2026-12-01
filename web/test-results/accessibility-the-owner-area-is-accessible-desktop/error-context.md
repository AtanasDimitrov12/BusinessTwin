# Instructions

- Following Playwright test failed.
- Explain why, be concise, respect Playwright best practices.
- Provide a snippet of code with the fix, if possible.

# Test info

- Name: accessibility.spec.ts >> the owner area is accessible
- Location: e2e/accessibility.spec.ts:26:1

# Error details

```
Error: accessibility of baseline dashboard

expect(received).toEqual(expected) // deep equality

- Expected  - 1
+ Received  + 3

- Array []
+ Array [
+   "color-contrast (serious): Elements must meet minimum color contrast ratio thresholds → .text-faint.justify-center.gap-1\\.5:nth-child(2) > span | .text-faint.justify-center.gap-1\\.5:nth-child(6) > span | .text-faint.justify-center.gap-1\\.5:nth-child(8) > span",
+ ]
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
  1  | import AxeBuilder from '@axe-core/playwright'
  2  | import type { Page } from '@playwright/test'
  3  | import { completeSetup, expect, register, saveHirePlan, test } from './fixtures'
  4  | 
  5  | /** WCAG 2.1 A/AA checks with axe-core. Serious and critical violations fail the test. */
  6  | async function expectAccessible(page: Page, name: string) {
  7  |   const results = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa']).analyze()
  8  |   const blocking = results.violations
  9  |     .filter((v) => v.impact === 'serious' || v.impact === 'critical')
  10 |     .map((v) => `${v.id} (${v.impact}): ${v.help} → ${v.nodes.slice(0, 3).map((n) => n.target.join(' ')).join(' | ')}`)
> 11 |   expect(blocking, `accessibility of ${name}`).toEqual([])
     |                                                ^ Error: accessibility of baseline dashboard
  12 | }
  13 | 
  14 | test('public pages are accessible', async ({ page }) => {
  15 |   for (const [path, heading] of [
  16 |     ['/', 'Test business decisions before you make them.'],
  17 |     ['/login', 'Welcome back'],
  18 |     ['/register', 'Test your first decision'],
  19 |   ] as const) {
  20 |     await page.goto(path)
  21 |     await expect(page.getByRole('heading', { level: 1, name: heading })).toBeVisible()
  22 |     await expectAccessible(page, path)
  23 |   }
  24 | })
  25 | 
  26 | test('the owner area is accessible', async ({ page }) => {
  27 |   await register(page)
  28 |   await expectAccessible(page, 'setup wizard')
  29 |   await completeSetup(page)
  30 |   await expectAccessible(page, 'baseline dashboard')
  31 |   await saveHirePlan(page)
  32 |   await expectAccessible(page, 'plan outcome')
  33 |   for (const path of ['/app/decide', '/app/plans', '/app/assumptions']) {
  34 |     await page.goto(path)
  35 |     await page.waitForLoadState('networkidle')
  36 |     await expectAccessible(page, path)
  37 |   }
  38 | })
  39 | 
```