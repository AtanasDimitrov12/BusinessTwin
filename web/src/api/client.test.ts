import { describe, expect, it } from 'vitest'
import { ApiError, isEditConflict, must, retryDelay, shouldRetry, unwrap } from './client'

const response = (status: number, statusText = '') => new Response(null, { status, statusText })

describe('unwrap / must', () => {
  it('returns the data of a successful call', () => {
    expect(unwrap({ data: { a: 1 }, response: response(200) })).toEqual({ a: 1 })
  })

  it('turns 404 into null, or into an error with must()', () => {
    expect(unwrap({ response: response(404) })).toBeNull()
    expect(() => must({ response: response(404) })).toThrowError(new ApiError(404, 'Not found.'))
  })

  it('shows the field messages of a validation problem', () => {
    const error = { title: 'One or more validation errors occurred.', errors: { name: ['Name is required.'], horizon: ['Too long.'] } }
    expect(() => unwrap({ error, response: response(400) })).toThrowError('Name is required. Too long.')
  })

  it('keeps the problem code, so an edit conflict can be recognised', () => {
    let caught: unknown
    try {
      unwrap({ error: { title: 'Changed somewhere else', code: 'edit-conflict' }, response: response(409) })
    } catch (e) {
      caught = e
    }
    expect(isEditConflict(caught)).toBe(true)
    expect((caught as ApiError).status).toBe(409)
  })

  it('does not mistake other errors for edit conflicts', () => {
    expect(isEditConflict(new ApiError(409, 'x', 'other'))).toBe(false)
    expect(isEditConflict(new Error('edit-conflict'))).toBe(false)
  })

  it('falls back to the status text when the body is not a problem', () => {
    expect(() => unwrap({ error: 'oops', response: response(502, 'Bad Gateway') })).toThrowError('Bad Gateway')
  })
})

describe('retry policy for reads', () => {
  it.each([
    ['a network error', new TypeError('Failed to fetch'), true],
    ['a 502 while the API host wakes up', new ApiError(502, 'Bad Gateway'), true],
    ['a 503', new ApiError(503, 'Unavailable'), true],
    ['a 429 rate limit', new ApiError(429, 'Too many requests'), true],
    ['a 400', new ApiError(400, 'Bad request'), false],
    ['a 401', new ApiError(401, 'Unauthorized'), false],
    ['a 404', new ApiError(404, 'Not found'), false],
    ['a 409 edit conflict', new ApiError(409, 'Conflict', 'edit-conflict'), false],
    ['a programming error', new Error('undefined is not a function'), false],
  ])('%s: retry = %s', (_, error, expected) => expect(shouldRetry(0, error)).toBe(expected))

  it('gives up after three attempts', () => {
    const transient = new ApiError(503, 'Unavailable')
    expect([0, 1, 2, 3].map((n) => shouldRetry(n, transient))).toEqual([true, true, true, false])
  })

  it('backs off exponentially and caps the wait', () => {
    expect([0, 1, 2, 3, 10].map(retryDelay)).toEqual([1000, 2000, 4000, 8000, 8000])
  })
})
