/**
 * Price alerts API types — PINNED contract (backend Market module GRW-001, verified
 * against backend source 2026-11; schema.d.ts does not carry these routes yet). When
 * the schema is regenerated, reconcile via the intersection in `alerts-api.ts`.
 *
 * Wire conventions (backend PriceAlertEndpoints.cs / PriceAlerts.cs):
 * - POST body: `{ slug, kind, value?, percent? }` — `value`/`percent` are JSON
 *   NUMBERS (API uses JsonNumberHandling.Strict).
 * - Response `PriceAlertDto`: decimals are JSON NUMBERS (NormalizedDecimalConverter),
 *   timestamps ISO-8601 strings.
 * - `kind` wire words: "above" | "below" | "percentUp" | "percentDown".
 * - `status` wire words: "active" | "triggered" | "canceled" (lowercase, hand-written
 *   by PriceAlertStatusNames — not enum serialization).
 * - Limit: 25 active alerts per user → 409 `Market.AlertLimitReached`.
 */

export type PriceAlertKind = 'above' | 'below' | 'percentUp' | 'percentDown'
export type PriceAlertStatus = 'active' | 'triggered' | 'canceled'

/** GET/POST /api/market/alerts entry. */
export type PriceAlert = {
  id: string
  slug: string
  symbol: string
  kind: PriceAlertKind | string
  /** Threshold price for above/below; reference price at creation for percent kinds. */
  value: number
  percent: number | null
  status: PriceAlertStatus | string
  createdAt: string
  triggeredAt: string | null
  triggerPrice: number | null
}

/** POST /api/market/alerts request (numbers on the wire — see file header). */
export type CreatePriceAlertRequest = {
  slug: string
  kind: PriceAlertKind
  value?: number
  percent?: number
}

/** Status filter of GET /api/market/alerts. */
export type PriceAlertStatusFilter = PriceAlertStatus | undefined

/**
 * Pinned OpenAPI path additions for the alert routes (subset used by this feature;
 * error problem-details shapes are handled generically by unwrap).
 */
export type AlertsPinnedPaths = {
  '/api/market/alerts': {
    get: {
      parameters: { query: { status?: PriceAlertStatus } }
      responses: {
        200: { content: { 'application/json': PriceAlert[] } }
      }
    }
    post: {
      requestBody: { content: { 'application/json': CreatePriceAlertRequest } }
      responses: {
        201: { content: { 'application/json': PriceAlert } }
      }
    }
  }
  '/api/market/alerts/{id}': {
    delete: {
      parameters: { path: { id: string } }
      responses: {
        204: { content: never }
      }
    }
  }
}
