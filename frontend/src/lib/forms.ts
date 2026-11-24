import type { FieldValues, Path, UseFormSetError } from 'react-hook-form'

import { ApiError } from './api/client'

/** Fallback wait time when the API rate-limited a request without a `Retry-After` header. */
export const DEFAULT_RETRY_AFTER_SECONDS = 60

/**
 * Maps RFC 7807 `errors` from the API onto react-hook-form fields.
 * Errors for unknown fields (or with no field) go to `root.server`.
 * `networkErrorMessage` should come from the active language (e.g. t('auth.errors.network')).
 */
export function applyServerErrors<T extends FieldValues>(
  error: unknown,
  setError: UseFormSetError<T>,
  fields: readonly Path<T>[],
  networkErrorMessage = 'Network error. Please try again.',
) {
  if (!(error instanceof ApiError)) {
    setError('root.server', { message: networkErrorMessage })
    return
  }

  const unmatched: string[] = []
  for (const [key, messages] of Object.entries(error.fieldErrors)) {
    const field = fields.find((f) => f.toLowerCase() === key.toLowerCase())
    const message = messages.join(' ')
    if (field) setError(field, { message })
    else unmatched.push(message)
  }

  if (unmatched.length > 0 || Object.keys(error.fieldErrors).length === 0) {
    setError('root.server', { message: unmatched.join(' ') || error.message })
  }
}

/** True when the API rejected the request with a rate limit. */
export function isRateLimited(error: unknown): boolean {
  return error instanceof ApiError && error.status === 429
}

/** Seconds the user has to wait before retrying, taken from the `Retry-After` header. */
export function retryAfterSeconds(error: unknown): number | null {
  if (!isRateLimited(error)) return null
  return (error as ApiError).retryAfterSeconds ?? DEFAULT_RETRY_AFTER_SECONDS
}

/** Message shown when the request was rate limited, with the wait time the server asked for. */
export function rateLimitMessage(error: unknown): string | null {
  const seconds = retryAfterSeconds(error)
  if (seconds === null) return null
  return `You have tried too many times. Please try again in ${seconds} seconds.`
}
