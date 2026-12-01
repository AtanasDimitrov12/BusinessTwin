// k6 load test: owners using the app at the same time, against the real stack (API + PostgreSQL).
// Run in CI by .github/workflows/ci.yml (job "performance"). Locally, with the API running:
//   k6 run -e API_URL=http://127.0.0.1:5288 perf/load-test.js
// The API must run with a high RateLimiting__AuthPerMinute: every virtual owner signs up from the same address.
import http from 'k6/http'
import { check, fail, group, sleep } from 'k6'

const API = __ENV.API_URL || 'http://127.0.0.1:5288'
const json = { headers: { 'Content-Type': 'application/json' } }

export const options = {
  // k6 empties each virtual user's cookie jar at the start of every iteration by default. Each virtual owner signs
  // up once and stays signed in, like a real owner, so the session cookie must survive between iterations.
  noCookiesReset: true,
  scenarios: {
    owners: {
      executor: 'ramping-vus',
      stages: [
        { duration: '20s', target: 20 }, // owners arrive
        { duration: '60s', target: 20 }, // steady use: 20 owners editing and comparing plans
        { duration: '10s', target: 0 },
      ],
    },
  },
  // The build fails if any of these is broken.
  thresholds: {
    http_req_failed: ['rate<0.01'],
    checks: ['rate>0.99'],
    'http_req_duration{endpoint:simulate}': ['p(95)<400'],
    'http_req_duration{endpoint:results}': ['p(95)<400'],
    'http_req_duration{endpoint:summary}': ['p(95)<250'],
    'http_req_duration{endpoint:plans}': ['p(95)<250'],
  },
}

const baseline = {
  visitsPerMonth: '400', averagePrice: '38', costPerService: '5', staffHoursPerMonth: '480', serviceTimeHours: '1',
  wagesPerMonth: '9600', otherFixedCostsPerMonth: '2500', cashOnHand: '2000', sources: {},
}
const hire = (startMonth) => ({
  type: 'hire', startMonth, hoursPerMonth: '120', employerCostPerMonth: '3500', rampUpMonths: 3,
  customersPerMonth: { pessimistic: '60', expected: '80', optimistic: '95' },
  newCustomerSharePercent: { pessimistic: '20', expected: '35', optimistic: '50' },
})
const marketing = (startMonth) => ({
  type: 'marketing', startMonth, costPerMonth: '300', newCustomersPerMonth: { pessimistic: '5', expected: '10', optimistic: '15' },
})

let planId // per virtual owner (each VU has its own cookie jar and module state)

function signUpOnce() {
  if (planId) return
  const email = `load-${__VU}-${Date.now()}@example.test`
  const password = 'Correct-horse-1'
  const ok = (r, what) => check(r, { [`${what} ok`]: (x) => x.status >= 200 && x.status < 300 }) || fail(`${what}: ${r.status} ${r.body}`)
  ok(http.post(`${API}/api/auth/register`, JSON.stringify({ email, password }), json), 'register')
  ok(http.post(`${API}/api/auth/login?useCookies=true`, JSON.stringify({ email, password }), json), 'login')
  ok(http.put(`${API}/api/business`, JSON.stringify({ name: `Load test salon ${__VU}`, staffCount: 4 }), json), 'business')
  ok(http.put(`${API}/api/baseline`, JSON.stringify(baseline), json), 'baseline')
  const plan = http.post(`${API}/api/scenarios`, JSON.stringify({ name: 'Hire + marketing', horizonMonths: 24, changes: [hire(1), marketing(4)] }), json)
  ok(plan, 'save plan')
  planId = plan.json('id')
}

// Logs the first unexpected status per virtual owner, so a failing run says why (e.g. 401 = lost session).
let reported = false
function expectOk(r, what) {
  const ok = r.status === 200
  if (!ok && !reported) {
    reported = true
    console.error(`VU ${__VU}: ${what} answered ${r.status}: ${String(r.body).slice(0, 200)}`)
  }
  return ok
}

export default function () {
  signUpOnce()

  group('dashboard', () => {
    const r = http.get(`${API}/api/baseline/summary`, { tags: { endpoint: 'summary' } })
    check(r, { 'summary 200': (x) => expectOk(x, 'summary'), 'money is a string': (x) => typeof x.json('revenue') === 'string' })
  })

  group('typing in the decision builder', () => {
    // The builder sends a preview about every half second while the owner types.
    for (let i = 0; i < 3; i++) {
      const body = JSON.stringify({ horizonMonths: 36, changes: [hire(1 + i), marketing(2)] })
      const r = http.post(`${API}/api/scenarios/simulate`, body, { ...json, tags: { endpoint: 'simulate' } })
      check(r, { 'simulate 200': (x) => expectOk(x, 'simulate'), 'three cases': (x) => x.json('cases.#') === 3 })
      sleep(0.5)
    }
  })

  group('outcome and comparison', () => {
    check(http.get(`${API}/api/scenarios`, { tags: { endpoint: 'plans' } }), { 'plans 200': (x) => expectOk(x, 'plans') })
    const r = http.get(`${API}/api/scenarios/${planId}/results`, { tags: { endpoint: 'results' } })
    check(r, { 'results 200': (x) => expectOk(x, 'results'), '24 months': (x) => x.json('horizonMonths') === 24 })
  })

  sleep(1)
}
