import type { TFunction } from 'i18next'

import { ApiError } from './api/client'

type Translate = TFunction

/**
 * Human sentence for a failed query or mutation.
 *
 * The API's own detail is useful for validation (422), rate limits and the few
 * domain errors that explain themselves. Status-level failures get a plain
 * sentence instead, so words like "Forbidden" or a raw status code never reach
 * the interface.
 */
export function errorText(error: unknown, t: Translate): string {
  if (error instanceof ApiError) {
    switch (error.status) {
      case 401:
        return t('errors.sessionExpired')
      case 403:
        return t('errors.forbidden')
      case 404:
        return t('errors.notFound')
      case 429:
        return t('errors.rateLimited')
      default:
        if (error.status >= 500) return t('errors.server')
        return error.message
    }
  }
  return t('errors.network')
}
