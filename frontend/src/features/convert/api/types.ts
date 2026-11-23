/**
 * Convert API types — PINNED contract (backend Trading module PRD-001, verified
 * against backend source 2026-11; schema.d.ts does not carry these routes yet).
 * Reconcile via the intersection in `convert-api.ts` after the next `gen:api`.
 *
 * Wire conventions (backend TradingConvertEndpoints.cs):
 * - EVERY amount/price is a decimal STRING (AmountText.Format, ADR-0005).
 * - Asset codes are UPPERCASE on responses ("BTC"); requests accept any case.
 * - `expiresAt` is an ISO-8601 string (validity window default 15s).
 * - `route` is the ordered list of PAIR SYMBOLS walked ("ETHUSDT", "BTCUSDT") —
 *   derive the asset path from the pairs registry for display chips.
 * - Execute is single-use and idempotent (Idempotency-Key supported).
 * - Error codes: Trading.ConvertRouteNotFound, Trading.ConvertQuoteExpired,
 *   Trading.ConvertSlippageExceeded, Trading.ConvertBelowMinimum,
 *   Ledger.InsufficientFunds.
 */

/** POST /api/trading/convert/quote request. */
export type CreateConvertQuoteRequest = {
  fromAsset: string
  toAsset: string
  fromAmount: string
}

/** POST /api/trading/convert/quote response. */
export type ConvertQuote = {
  quoteId: string
  fromAsset: string
  toAsset: string
  fromAmount: string
  toAmount: string
  price: string
  expiresAt: string
  route: string[]
}

/** POST /api/trading/convert/execute response. */
export type ConvertResult = {
  quoteId: string
  fromAsset: string
  toAsset: string
  fromAmount: string
  toAmount: string
  avgPrice: string
}

/** Pinned OpenAPI path additions for the convert routes. */
export type ConvertPinnedPaths = {
  '/api/trading/convert/quote': {
    post: {
      requestBody: { content: { 'application/json': CreateConvertQuoteRequest } }
      responses: {
        200: { content: { 'application/json': ConvertQuote } }
      }
    }
  }
  '/api/trading/convert/execute': {
    post: {
      requestBody: { content: { 'application/json': { quoteId: string } } }
      responses: {
        200: { content: { 'application/json': ConvertResult } }
      }
    }
  }
}
