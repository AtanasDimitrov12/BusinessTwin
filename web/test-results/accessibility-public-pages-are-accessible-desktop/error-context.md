# Instructions

- Following Playwright test failed.
- Explain why, be concise, respect Playwright best practices.
- Provide a snippet of code with the fix, if possible.

# Test info

- Name: accessibility.spec.ts >> public pages are accessible
- Location: e2e/accessibility.spec.ts:14:1

# Error details

```
Error: accessibility of /

expect(received).toEqual(expected) // deep equality

- Expected  - 1
+ Received  + 3

- Array []
+ Array [
+   "color-contrast (serious): Elements must meet minimum color contrast ratio thresholds → li[data-step=\"1\"] > .text-\\[1\\.65rem\\].leading-tight.md\\:text-\\[1\\.9rem\\] | li[data-step=\"1\"] > .text-ink\\/75.max-w-md.mt-4 | li[data-step=\"2\"] > .text-\\[1\\.65rem\\].leading-tight.md\\:text-\\[1\\.9rem\\]",
+ ]
```

# Page snapshot

```yaml
- generic [ref=e3]:
  - banner [ref=e4]:
    - generic [ref=e5]:
      - link "Business Twin home" [ref=e6] [cursor=pointer]:
        - /url: /
        - img "Business Twin" [ref=e7]
      - navigation "Page sections" [ref=e8]:
        - link "The story" [ref=e9] [cursor=pointer]:
          - /url: "#story"
        - link "How it works" [ref=e10] [cursor=pointer]:
          - /url: "#your-business"
        - link "Questions" [ref=e11] [cursor=pointer]:
          - /url: "#faq"
      - generic [ref=e12]:
        - link "Sign in" [ref=e13] [cursor=pointer]:
          - /url: /login
        - link "Start free" [ref=e14] [cursor=pointer]:
          - /url: /register
  - main [ref=e15]:
    - generic [ref=e17]:
      - generic [ref=e18]:
        - heading "Test business decisions before you make them." [level=1] [ref=e19]
        - paragraph [ref=e20]: Hiring an employee, raising your prices or starting a campaign? Business Twin plays it out over the next twelve months, in a bad, a normal and a good case.
        - link "Start with your business" [ref=e21] [cursor=pointer]:
          - /url: /register
        - paragraph [ref=e22]: Free to try. Set-up takes about ten minutes.
      - 'figure "Example: a salon of four hires a fifth employee Gained or lost vs not hiring" [ref=e23]':
        - generic [ref=e24]:
          - generic [ref=e25]: "Example: a salon of four hires a fifth employee"
          - generic [ref=e26]: Gained or lost vs not hiring
        - img "Chart of the three cases over twelve months" [ref=e29]:
          - generic [ref=e30]: Now
          - generic [ref=e32]: "1"
          - generic [ref=e34]: "2"
          - generic [ref=e36]: "3"
          - generic [ref=e38]: "4"
          - generic [ref=e40]: "5"
          - generic [ref=e42]: "6"
          - generic [ref=e44]: "7"
          - generic [ref=e46]: "8"
          - generic [ref=e48]: "9"
          - generic [ref=e50]: "10"
          - generic [ref=e52]: "11"
          - generic [ref=e54]: "12"
          - generic [ref=e56]: Not hiring
          - generic [ref=e61]: +€16,080
          - generic [ref=e64]: +€900
          - generic [ref=e67]: −€12,960
        - generic [ref=e70]:
          - group "New customers" [ref=e71]:
            - generic [ref=e72]:
              - generic [ref=e73]: New customers
              - generic [ref=e74]: 60%
            - generic [ref=e75]:
              - button "Fewer new customers" [ref=e76]
              - slider "New customers" [ref=e82]: "3"
              - button "More new customers" [ref=e83]
            - paragraph [ref=e85]: Of the new employee's customers, how many are new to the salon. The rest move from colleagues.
          - generic [ref=e86]:
            - generic [ref=e87]:
              - term [ref=e88]: Normal case
              - definition [ref=e89]:
                - generic [ref=e90]: Paid back in month 11
            - generic [ref=e91]:
              - term [ref=e92]: Bad case
              - definition [ref=e93]:
                - generic [ref=e94]: Cash drops to −€32 in month 4
    - region "Four employees. One new hire. Twelve months." [ref=e95]:
      - generic [ref=e96]:
        - heading "Four employees. One new hire. Twelve months." [level=2] [ref=e97]
        - paragraph [ref=e98]: Here is what Business Twin showed the owner, one month at a time. Scroll, and watch the year unfold.
      - generic [ref=e99]:
        - generic [ref=e101]:
          - generic [ref=e102]:
            - generic [ref=e103]: Month 1
            - generic [ref=e104]: Gained or lost vs not hiring
          - img "Chart of the three cases over twelve months" [ref=e107]:
            - generic [ref=e108]: Now
            - generic [ref=e110]: "1"
            - generic [ref=e112]: "2"
            - generic [ref=e114]: "3"
            - generic [ref=e116]: "4"
            - generic [ref=e118]: "5"
            - generic [ref=e120]: "6"
            - generic [ref=e122]: "7"
            - generic [ref=e124]: "8"
            - generic [ref=e126]: "9"
            - generic [ref=e128]: "10"
            - generic [ref=e130]: "11"
            - generic [ref=e132]: "12"
            - generic [ref=e134]: Not hiring
            - generic [ref=e139]: −€1,502 to −€2,083
          - list [ref=e142]:
            - listitem [ref=e143]: Good case
            - listitem [ref=e145]: Normal case
            - listitem [ref=e147]: Bad case
        - list [ref=e149]:
          - listitem [ref=e150]:
            - heading "Month 1. The wages start before the customers do." [level=3] [ref=e151]
            - paragraph [ref=e152]: "The new employee costs €2,400 a month from day one, while their schedule is still mostly empty. Every case starts in the red: between −€1,502 and −€2,083 in the first month."
          - listitem [ref=e153]:
            - heading "A client base takes five months." [level=3] [ref=e154]
            - paragraph [ref=e155]: The new employee sees more customers every month until fully booked. In the normal case the hire is −€3,660 behind in month 4. That is the lowest point, before it starts to earn.
          - listitem [ref=e156]:
            - heading "Only new customers add money." [level=3] [ref=e157]
            - paragraph [ref=e158]: "Some of the new employee's customers simply move from colleagues: more work, but no extra sales. Are 40%, 60% or 80% of them new? Nobody knows, so the owner gives all three. That one guess is why the lines split. To pay for the hire, the salon needs about 73 new visits a month."
          - listitem [ref=e159]:
            - heading "Profit is not cash." [level=3] [ref=e160]
            - paragraph [ref=e161]: "The bank account tells its own story. In the bad case it drops to −€32 in month 4: wages due, money not in yet. Business Twin marks every month like that, so the tight month is never a surprise."
          - listitem [ref=e162]:
            - heading "Month 12. One hire, three different years." [level=3] [ref=e163]
            - paragraph [ref=e164]: "Good case: ahead from month 5, +€16,080 after a year. Normal case: paid back in month 11. Bad case: never paid back, −€12,960. Same decision. Now the owner chooses knowing all three."
    - region "Now run your own business." [ref=e165]:
      - generic [ref=e166]:
        - generic [ref=e167]:
          - generic [ref=e168]:
            - heading "Now run your own business." [level=2] [ref=e169]
            - paragraph [ref=e170]: Describe one normal month. It takes about ten minutes, and you can start from sample figures and replace what you know.
          - generic [ref=e171]:
            - paragraph [ref=e172]:
              - text: We see
              - generic [ref=e173]: "420"
              - text: visits a month at
              - generic [ref=e176]: €42
              - text: each. The team has
              - generic [ref=e179]: "560"
              - text: hours with customers, wages are
              - generic [ref=e182]: €9,000
              - text: and there is
              - generic [ref=e185]: €6,000
              - text: in the bank.
            - paragraph [ref=e188]: Example values. You type your own.
        - heading "Then test a decision, or combine them." [level=3] [ref=e189]
        - list [ref=e190]:
          - listitem [ref=e191]:
            - generic [ref=e192]: Hire
            - generic [ref=e193]: “Will a new employee pay off, and when?”
            - generic [ref=e194]:
              - generic [ref=e195]: You enter
              - text: Hours, full monthly cost, customers a month, how many are new, and the time to get fully booked.
          - listitem [ref=e196]:
            - generic [ref=e197]: Price
            - generic [ref=e198]: “What happens if I charge €5 more?”
            - generic [ref=e199]:
              - generic [ref=e200]: You enter
              - text: The new average price, and how many visits you might lose or gain.
          - listitem [ref=e201]:
            - generic [ref=e202]: Marketing
            - generic [ref=e203]: “Is a campaign worth it, even if it disappoints?”
            - generic [ref=e204]:
              - generic [ref=e205]: You enter
              - text: The monthly cost, the new customers it might bring, and whether the team has time for them.
    - region "Honest about what it is." [ref=e206]:
      - generic [ref=e207]:
        - heading "Honest about what it is." [level=2] [ref=e208]
        - generic [ref=e209]:
          - generic [ref=e210]:
            - heading "It is" [level=3] [ref=e211]
            - list [ref=e212]:
              - listitem [ref=e213]: Your own figures, run through one model of your business.
              - listitem [ref=e214]: Three cases for everything you are unsure about.
              - listitem [ref=e215]: Profit and cash, month by month, kept apart.
          - generic [ref=e216]:
            - heading "It is not" [level=3] [ref=e217]
            - list [ref=e218]:
              - listitem [ref=e219]: A forecast. It shows what could happen, not what will.
              - listitem [ref=e220]: Financial advice. The decision stays yours.
              - listitem [ref=e221]: Accounting software. No bookkeeping, no bank connection.
        - generic [ref=e222]:
          - paragraph [ref=e223]: Your data is stored in the EU. Business Twin only asks for monthly totals, never customer names, and one action deletes your business and every plan.
          - paragraph [ref=e224]:
            - text: "Why salons first:"
            - strong [ref=e225]: 2,890
            - text: Dutch hair salons work with 3 to 10 FTE (Schippers & Beulen, 2025, Panteia). An employee costs
            - strong [ref=e226]: 26–40%
            - text: on top of the gross salary (Multiplier, 2026). Personal-services firms hold a median cash buffer of just
            - strong [ref=e227]: 21 days
            - text: (Farrell & Wheat, 2016, JPMorgan Chase Institute, US data).
    - region "Questions owners ask." [ref=e228]:
      - generic [ref=e229]:
        - heading "Questions owners ask." [level=2] [ref=e230]
        - generic [ref=e231]:
          - group [ref=e232]:
            - generic "Is this financial advice?" [ref=e233] [cursor=pointer]
          - group [ref=e236]:
            - generic "Do I need to know accounting?" [ref=e237] [cursor=pointer]
          - group [ref=e240]:
            - generic "What information do I need?" [ref=e241] [cursor=pointer]
          - group [ref=e244]:
            - generic "How accurate are the results?" [ref=e245] [cursor=pointer]
          - group [ref=e248]:
            - generic "Can I test more than one decision?" [ref=e249] [cursor=pointer]
          - group [ref=e252]:
            - generic "Who is behind Business Twin?" [ref=e253] [cursor=pointer]
    - generic [ref=e257]:
      - heading "See all three before you decide." [level=2] [ref=e258]
      - generic [ref=e259]:
        - paragraph [ref=e260]: Free to try. Set-up takes about ten minutes, starting from sample figures.
        - generic [ref=e261]:
          - link "Start with your business" [ref=e262] [cursor=pointer]:
            - /url: /register
          - link "Sign in" [ref=e263] [cursor=pointer]:
            - /url: /login
  - contentinfo [ref=e264]:
    - generic [ref=e265]:
      - generic [ref=e266]:
        - link "Business Twin home" [ref=e267] [cursor=pointer]:
          - /url: /
          - img "Business Twin" [ref=e268]
        - paragraph [ref=e269]: A decision simulator for small service businesses. Results are estimates based on your own figures, not a forecast and not financial advice.
      - navigation "Footer" [ref=e270]:
        - list [ref=e271]:
          - listitem [ref=e272]:
            - link "The story" [ref=e273] [cursor=pointer]:
              - /url: "#story"
          - listitem [ref=e274]:
            - link "How it works" [ref=e275] [cursor=pointer]:
              - /url: "#your-business"
          - listitem [ref=e276]:
            - link "Questions" [ref=e277] [cursor=pointer]:
              - /url: "#faq"
        - list [ref=e278]:
          - listitem [ref=e279]:
            - link "Create account" [ref=e280] [cursor=pointer]:
              - /url: /register
          - listitem [ref=e281]:
            - link "Sign in" [ref=e282] [cursor=pointer]:
              - /url: /login
    - generic [ref=e283]: © 2026 Business Twin, a Fontys ICT research project
  - generic:
    - button [aria-hidden]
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
     |                                                ^ Error: accessibility of /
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