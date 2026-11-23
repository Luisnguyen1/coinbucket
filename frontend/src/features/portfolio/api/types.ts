/**
 * Portfolio API types — PINNED contract (backend Trading module GRW-003, verified
 * against backend source 2026-11; schema.d.ts does not carry these routes yet).
 * Reconcile via the intersection in `portfolio-api.ts` after the next `gen:api`.
 *
 * Wire conventions (backend Portfolio.cs):
 * - EVERY amount is a decimal STRING (AmountText.Format, ADR-0005) — unlike the
 *   alerts module, whose decimals are numbers.
 * - `change24hPct` is null until a snapshot ≥24h old exists.
 * - `snapshotsAvailable` false ⇒ the user has no snapshots yet (hourly worker).
 * - History is downsampled to one point per UTC day, ascending.
 */

/** GET /api/trading/portfolio response. */
export type PortfolioSummary = {
  currentValueUsd: string
  change24hPct: string | null
  snapshotsAvailable: boolean
}

/** GET /api/trading/portfolio/history?days= entry. */
export type PortfolioHistoryPoint = {
  takenAt: string
  totalUsd: string
}

/** Pinned OpenAPI path additions for the portfolio routes. */
export type PortfolioPinnedPaths = {
  '/api/trading/portfolio': {
    get: {
      responses: {
        200: { content: { 'application/json': PortfolioSummary } }
      }
    }
  }
  '/api/trading/portfolio/history': {
    get: {
      parameters: { query: { days?: number } }
      responses: {
        200: { content: { 'application/json': PortfolioHistoryPoint[] } }
      }
    }
  }
}
