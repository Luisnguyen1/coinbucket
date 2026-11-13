import type { Client } from 'openapi-fetch'

import { api, unwrap } from '@/lib/api/client'
import type { paths } from '@/lib/api/schema'

import type { ConvertPinnedPaths, CreateConvertQuoteRequest } from './types'

/**
 * The shared openapi-fetch client re-typed with the pinned convert routes
 * (wallet-feature pattern) until the next schema regeneration reconciles them.
 */
const convertClient = api as unknown as Client<paths & ConvertPinnedPaths>

export const convertApi = {
  /** Prices a conversion now; the quote is single-use and valid for ~15s. */
  quote: (body: CreateConvertQuoteRequest) =>
    unwrap(convertClient.POST('/api/trading/convert/quote', { body })),
  /** Executes a live quote. Idempotency-Key: one key per user gesture, never per render. */
  execute: (quoteId: string, idempotencyKey: string) =>
    unwrap(
      convertClient.POST('/api/trading/convert/execute', {
        body: { quoteId },
        headers: { 'Idempotency-Key': idempotencyKey },
      }),
    ),
}
