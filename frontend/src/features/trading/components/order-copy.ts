import { ApiError } from '@/lib/api/client'

/**
 * Order result → user copy. `reason` codes come from the engine's 202 body
 * (PlaceOrderResponse.reason); transport failures from the ApiError pipeline.
 */

/** i18n t() narrowed to runtime-composed keys (reason codes, validation issues). */
export type TFn = (key: string, values?: Record<string, unknown>) => string

const REASON_KEYS: Record<string, string> = {
  'Trading.InsufficientFunds': 'trading.errors.InsufficientFunds',
  'Trading.InvalidPrice': 'trading.errors.InvalidPrice',
  'Trading.InvalidQuantity': 'trading.errors.InvalidQuantity',
  'Trading.BelowMinNotional': 'trading.errors.BelowMinNotional',
  'Trading.PairHalted': 'trading.errors.PairHalted',
  'Trading.OrderNotFound': 'trading.errors.OrderNotFound',
  'Trading.RateLimited': 'trading.errors.RateLimited',
}

/** Maps an engine `reason` code (202 body) to user copy. */
export function reasonCopy(
  reason: string,
  t: TFn,
  values: { required: string; available: string; quote: string },
): string {
  const key = REASON_KEYS[reason]
  if (!key) return t('trading.errors.Unknown', { reason })
  if (reason === 'Trading.InsufficientFunds') {
    return t(key, {
      required: trimNumber(values.required),
      available: trimNumber(values.available),
      quote: values.quote,
    })
  }
  return t(key)
}

/** Transport/API failure copy (401/403/…). */
export function orderErrorCopy(error: unknown, t: TFn): string {
  if (error instanceof ApiError) {
    if (error.status === 401) return t('trading.errors.Unauthorized')
    if (error.status === 403) return t('trading.errors.Forbidden')
  }
  return t('trading.errors.Network')
}

function trimNumber(value: string): string {
  const n = Number(value)
  if (!Number.isFinite(n)) return value
  // Compact enough to read in a toast without losing the magnitude.
  return new Intl.NumberFormat('en-US', { maximumFractionDigits: 8 }).format(n)
}
