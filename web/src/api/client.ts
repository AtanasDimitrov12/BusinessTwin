import createClient from 'openapi-fetch'
import type { components, paths } from './schema'

/**
 * Typed API client. Types come from the API's OpenAPI document: run `npm run gen:api` after the API changes.
 * Requests are same-origin (Vite proxies /api in development) and carry the HTTP-only session cookie.
 */
export const api = createClient<paths>({ credentials: 'include' })

export type Schemas = components['schemas']
export type BusinessDto = Schemas['BusinessDto']
export type BaselineDto = Schemas['BaselineDto']
export type BaselineInput = Schemas['BaselineInput']
export type BaselineSummaryDto = Schemas['BaselineSummaryDto']
export type SourceLabel = Schemas['SourceLabel']
export type ChangeDto = Schemas['ChangeDto']
export type ChangeType = Schemas['ChangeType']
export type EstimateDto = Schemas['EstimateDto']
export type ScenarioDto = Schemas['ScenarioDto']
export type SaveScenarioRequest = Schemas['SaveScenarioRequest']
export type SimulationResultDto = Schemas['SimulationResultDto']
export type CaseResultDto = Schemas['CaseResultDto']
export type CaseKey = Schemas['Case']
export type MonthResultDto = Schemas['MonthResultDto']
export type WaterfallStepDto = Schemas['WaterfallStepDto']

export class ApiError extends Error {
  readonly status: number
  /** Problem code from the API, e.g. "edit-conflict". */
  readonly code?: string

  constructor(status: number, message: string, code?: string) {
    super(message)
    this.status = status
    this.code = code
  }
}

/** The save was refused because someone saved a newer version on another device or tab (409 "edit-conflict"). */
export function isEditConflict(error: unknown): error is ApiError {
  return error instanceof ApiError && error.code === 'edit-conflict'
}

/**
 * Whether a failed read is worth retrying. A network error, a 5xx or a 429 can be transient: the free API host wakes
 * up from sleep, or the serverless database scales up. A 4xx is the request's own problem and will not change.
 * Saves are never retried automatically (see main.tsx): repeating one could apply it twice.
 */
export function shouldRetry(failureCount: number, error: unknown): boolean {
  if (failureCount >= 3) return false
  if (error instanceof ApiError) return error.status >= 500 || error.status === 429
  return error instanceof TypeError // fetch() rejects with TypeError when the network or server is unreachable
}

/** Waits longer before each retry: 1 s, 2 s, 4 s (capped at 8 s), long enough for a sleeping API host to start. */
export const retryDelay = (attempt: number) => Math.min(1000 * 2 ** attempt, 8000)

/** Unwraps an openapi-fetch result: returns data, null on 404, and throws ApiError otherwise. */
export function unwrap<T>(result: { data?: T; error?: unknown; response: Response }): T | null {
  if (result.response.status === 404) return null
  if (result.error !== undefined || !result.response.ok) {
    throw new ApiError(result.response.status, problemMessage(result.error) ?? result.response.statusText, problemCode(result.error))
  }
  return result.data as T
}

/** Like unwrap, but a 404 is an error too. */
export function must<T>(result: { data?: T; error?: unknown; response: Response }): T {
  const data = unwrap(result)
  if (data === null) throw new ApiError(404, 'Not found.')
  return data
}

function problemCode(error: unknown): string | undefined {
  return error && typeof error === 'object' && 'code' in error && typeof error.code === 'string' ? error.code : undefined
}

function problemMessage(error: unknown): string | undefined {
  if (error && typeof error === 'object') {
    const p = error as { detail?: string; title?: string; errors?: Record<string, string[]> }
    if (p.errors) return Object.values(p.errors).flat().join(' ')
    return p.detail ?? p.title
  }
  return undefined
}
