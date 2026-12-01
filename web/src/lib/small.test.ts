import { act, renderHook } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { caseLabels } from './cases'
import { meetsPasswordRules, passwordRules } from './passwordRules'
import { useDebounced } from './useDebounced'

describe('password rules (must match the API: Identity defaults, length 10)', () => {
  it('accepts a password that meets every rule', () => {
    expect(meetsPasswordRules('Correct-horse-1')).toBe(true)
  })

  it.each([
    ['too short', 'Short-1a'],
    ['no uppercase', 'correct-horse-1'],
    ['no lowercase', 'CORRECT-HORSE-1'],
    ['no number', 'Correct-horse-x'],
    ['no symbol', 'Correcthorse12'],
  ])('refuses a password with %s', (_, password) => expect(meetsPasswordRules(password)).toBe(false))

  it('names exactly one broken rule for each of those passwords', () => {
    const broken = (p: string) => passwordRules.filter((r) => !r.test(p)).map((r) => r.label)
    expect(broken('correct-horse-1')).toEqual(['An uppercase letter'])
    expect(broken('Correcthorse12')).toEqual(['A symbol, like ! or -'])
  })
})

describe('useDebounced', () => {
  beforeEach(() => vi.useFakeTimers())
  afterEach(() => vi.useRealTimers())

  it('only passes the value on once it stopped changing', () => {
    const { result, rerender } = renderHook(({ v }) => useDebounced(v, 400), { initialProps: { v: 'a' } })
    expect(result.current).toBe('a')

    rerender({ v: 'ab' })
    act(() => vi.advanceTimersByTime(300))
    rerender({ v: 'abc' })
    act(() => vi.advanceTimersByTime(300))
    expect(result.current).toBe('a') // still typing: no request yet

    act(() => vi.advanceTimersByTime(100))
    expect(result.current).toBe('abc') // one request for the final value, none for "ab"
  })
})

describe('case labels', () => {
  it('has a label for each of the three cases', () => {
    expect(Object.keys(caseLabels)).toEqual(['pessimistic', 'expected', 'optimistic'])
  })
})
