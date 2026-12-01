// Lighthouse CI: page speed, accessibility, best practices and SEO of the public pages, on the production build served
// with the production headers (vite preview). Mobile emulation with throttling (Lighthouse's default), the strict case.
// Run by CI (job "performance"). Locally: npm run build, start the API and `npx vite preview --port 4317`, then `npx lhci autorun`.
module.exports = {
  ci: {
    collect: {
      url: ['http://127.0.0.1:4317/', 'http://127.0.0.1:4317/login'],
      numberOfRuns: 3,
      settings: { chromeFlags: '--no-sandbox --headless=new' },
    },
    assert: {
      assertions: {
        'categories:performance': ['error', { minScore: 0.85 }],
        'categories:accessibility': ['error', { minScore: 0.95 }],
        'categories:best-practices': ['error', { minScore: 0.9 }],
        'categories:seo': ['error', { minScore: 0.9 }],
        // Loading budgets (mobile, throttled): what an owner on a phone between appointments waits for.
        'first-contentful-paint': ['error', { maxNumericValue: 2500 }],
        'largest-contentful-paint': ['error', { maxNumericValue: 3500 }],
        'cumulative-layout-shift': ['error', { maxNumericValue: 0.1 }],
        'total-blocking-time': ['error', { maxNumericValue: 300 }],
      },
    },
    upload: { target: 'filesystem', outputDir: './lighthouse-report' },
  },
}
