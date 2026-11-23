import type { FieldValues, Path, UseFormSetError } from 'react-hook-form'

import { ApiError } from './api/client'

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
