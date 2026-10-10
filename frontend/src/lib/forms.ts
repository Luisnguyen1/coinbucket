import type { FieldValues, Path, UseFormSetError } from 'react-hook-form'

import { ApiError } from './api/client'

/**
 * Maps RFC 7807 `errors` from the API onto react-hook-form fields.
 * Errors for unknown fields (or with no field) go to `root.server`.
 */
export function applyServerErrors<T extends FieldValues>(
  error: unknown,
  setError: UseFormSetError<T>,
  fields: readonly Path<T>[],
) {
  if (!(error instanceof ApiError)) {
    setError('root.server', { message: 'Network error. Please try again.' })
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
