import { describe, expect, it } from 'vitest'
import { parseTypedNumber, typedNumberError } from './numberInput'

const ok = (value: string) => ({ ok: true, value })

describe('parseTypedNumber', () => {
  it.each([
    ['40', '40'],
    ['40.5', '40.5'],
    ['40,50', '40.50'], // Dutch decimal comma
    [' 9000 ', '9000'],
    ['0', '0'],
    ['+12', '12'],
  ])('reads %j as %j', (raw, value) => expect(parseTypedNumber(raw)).toEqual(ok(value)))

  it('accepts a minus only where negative values are allowed', () => {
    expect(parseTypedNumber('-500', { allowNegative: true })).toEqual(ok('-500'))
    expect(parseTypedNumber('−5', { allowNegative: true })).toEqual(ok('-5')) // typographic minus from the hints
    expect(parseTypedNumber('–5', { allowNegative: true })).toEqual(ok('-5')) // en dash
    expect(parseTypedNumber('-500')).toEqual({ ok: false, error: 'Use a number of zero or more.' })
  })

  it('refuses "9.000" and "9,000" instead of silently saving nine', () => {
    for (const raw of ['9.000', '9,000', '12.500', '1.234.567']) {
      const r = parseTypedNumber(raw)
      expect(r.ok, raw).toBe(false)
    }
    const r = parseTypedNumber('9.000')
    expect(r.ok === false && r.error).toContain('9000')
  })

  it('allows three decimals for small quantities such as hours per visit', () => {
    expect(parseTypedNumber('1.125', { small: true, maxDecimals: 4 })).toEqual(ok('1.125'))
    expect(parseTypedNumber('1.12345', { small: true, maxDecimals: 4 })).toEqual({ ok: false, error: 'Use at most 4 decimals.' })
  })

  it('limits euros to two decimals', () => {
    expect(parseTypedNumber('40.5055')).toEqual({ ok: false, error: 'Use at most 2 decimals.' })
  })

  it.each(['', '   ', 'abc', '12abc', '1e5', '1 000', '1.2.3', '--5', '.5', '5.', 'NaN', 'Infinity'])(
    'refuses %j',
    (raw) => expect(parseTypedNumber(raw, { allowNegative: true }).ok).toBe(false),
  )

  it('rejects mixed thousands separators with a hint', () => {
    expect(parseTypedNumber('9.000,50')).toEqual({ ok: false, error: 'Write the number without spaces or thousands separators, e.g. 9000.50.' })
  })

  it('never turns a value into a number (keeps the exact text for the API)', () => {
    const r = parseTypedNumber('0.10')
    expect(r).toEqual(ok('0.10'))
    expect(typeof (r.ok && r.value)).toBe('string')
  })
})

describe('typedNumberError', () => {
  it('does not complain about an empty field while the owner is typing', () => {
    expect(typedNumberError('')).toBeUndefined()
    expect(typedNumberError('  ')).toBeUndefined()
  })

  it('returns the message for a bad value and nothing for a good one', () => {
    expect(typedNumberError('abc')).toBe('Enter a number, e.g. 40.50.')
    expect(typedNumberError('abc', { allowNegative: true })).toBe('Enter a number, e.g. 2000 or -500.')
    expect(typedNumberError('40')).toBeUndefined()
  })
})
