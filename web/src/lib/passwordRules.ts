/** The password rules the API enforces (ASP.NET Core Identity defaults, minimum length 10). Keep both in step. */
export const passwordRules: { label: string; test: (v: string) => boolean }[] = [
  { label: 'At least 10 characters', test: (v) => v.length >= 10 },
  { label: 'An uppercase letter', test: (v) => /[A-Z]/.test(v) },
  { label: 'A lowercase letter', test: (v) => /[a-z]/.test(v) },
  { label: 'A number', test: (v) => /\d/.test(v) },
  { label: 'A symbol, like ! or -', test: (v) => /[^A-Za-z0-9]/.test(v) },
]

export const meetsPasswordRules = (v: string) => passwordRules.every((r) => r.test(v))
