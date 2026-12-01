import { describe, expect, it } from 'vitest'
import {
  compareDecimal,
  formatCount,
  formatCountDelta,
  formatCountPrecise,
  formatEuro,
  formatEuroDelta,
  formatEuroWhole,
  formatHours,
  formatPercent,
  formatPercentPoints,
  isNegative,
  isPositive,
  isZero,
  toPlot,
} from './format'

// Rule 2/3: the browser never calculates money. These helpers only read and format the API's decimal strings.

describe('sign checks on decimal strings', () => {
  it.each([
    ['0', true],
    ['0.00', true],
    ['-0', true],
    ['-0.000', true],
    ['000', true],
    [' 0 ', true],
    ['0.01', false],
    ['-0.01', false],
    ['10', false],
  ])('isZero(%j) is %s', (value, expected) => expect(isZero(value)).toBe(expected))

  it('treats minus zero as zero, not negative', () => {
    expect(isNegative('-0.00')).toBe(false)
    expect(isPositive('-0.00')).toBe(false)
  })

  it('reads the sign of tiny and huge values exactly', () => {
    expect(isNegative('-0.0000000000000000000000001')).toBe(true)
    expect(isPositive('0.0000000000000000000000001')).toBe(true)
    expect(isPositive('79228162514264337593543950335')).toBe(true) // decimal.MaxValue, beyond float precision
    expect(isNegative(' -5 ')).toBe(true)
  })
})

describe('compareDecimal orders exactly, without floating point', () => {
  it.each([
    ['1', '2', -1],
    ['2', '1', 1],
    ['0.1', '0.10', 0],
    ['-5', '-4.99', -1],
    ['-4.99', '-5', 1],
    ['-1', '1', -1],
    ['100', '99.999', 1],
    ['007', '7', 0],
    ['0.3', '0.30000000000000004', -1], // 0.1 + 0.2 in floating point; as decimals 0.3 is smaller
    ['12345678901234567890.01', '12345678901234567890.02', -1], // beyond Number precision
    ['-0', '0', 0],
  ])('compare(%j, %j) = %i', (a, b, expected) => expect(compareDecimal(a, b)).toBe(expected))

  it('sorts a list the way decimals sort', () => {
    const values = ['10', '-2.5', '0', '2.25', '-10', '2.3']
    expect([...values].sort(compareDecimal)).toEqual(['-10', '-2.5', '0', '2.25', '2.3', '10'])
  })
})

describe('formatting', () => {
  // en-IE: English with euro conventions.
  it('formats euros with cents and as whole euros', () => {
    expect(formatEuro('1234.5')).toBe('€1,234.50')
    expect(formatEuroWhole('1234.5')).toBe('€1,235')
    expect(formatEuro('-80')).toBe('-€80.00')
  })

  it('keeps every digit of a long decimal string (no float rounding)', () => {
    // 12345678901234567.89 is not representable as a double; Intl formats the string exactly.
    expect(formatEuro('12345678901234567.89')).toBe('€12,345,678,901,234,567.89')
  })

  it('shows differences with a sign and a typographic minus', () => {
    expect(formatEuroDelta('1500')).toBe('+€1,500')
    expect(formatEuroDelta('-1500.4')).toBe('−€1,500')
    expect(formatEuroDelta('0')).toBe('€0')
    expect(formatCountDelta('12')).toBe('+12')
    expect(formatCountDelta('-12')).toBe('−12')
    expect(formatCountDelta('0.0')).toBe('0')
    expect(formatPercentPoints('-5')).toBe('−5%')
    expect(formatPercentPoints('2.5')).toBe('+2.5%')
    expect(formatPercentPoints('0')).toBe('0%')
  })

  it('formats counts, hours and fractions', () => {
    expect(formatCount('1234.6')).toBe('1,235')
    expect(formatCountPrecise('12.46')).toBe('12.5')
    expect(formatHours('1.255')).toBe('1.26')
    expect(formatPercent('0.8333')).toBe('83%')
  })

  it('converts to a number only for chart geometry', () => {
    expect(toPlot('-12.5')).toBe(-12.5)
  })
})
