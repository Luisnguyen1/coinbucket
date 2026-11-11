/**
 * Stable app-facing aliases over the generated OpenAPI schema (`npm run gen:api` → schema.d.ts).
 * If the backend renames a schema, fix the mapping here instead of across the app.
 */
import type { components } from './schema'

type Schemas = components['schemas']

/** Allowed `sort` values of GET /api/market/coins (validated server-side, see CoinSort in the backend). */
export type CoinSort =
  | 'rank'
  | 'price_desc'
  | 'price_asc'
  | 'change_desc'
  | 'change_asc'
  | 'volume_desc'
  | 'market_cap_desc'

/** Allowed `interval` values of GET /api/market/coins/{slug}/candles. */
export type CandleInterval = '15m' | '1h' | '4h' | '1d'

export type CoinSummary = Schemas['CoinSummaryDto']
export type CoinDetail = Schemas['CoinDetailDto']
export type PagedResult<T> = { items: T[]; page: number; pageSize: number; totalCount: number }
export type Candle = Schemas['Candle']
export type GlobalStats = Schemas['GlobalStatsDto']
/**
 * FX snapshot of GET /api/market/fx. `rates` is a decimal dictionary the generator cannot
 * express (OpenAPI maps it to `Record<string, never>`); narrowed to units-of-currency per 1 USD.
 */
export type FxSnapshot = Omit<Schemas['FxSnapshot'], 'rates'> & { rates: Record<string, number> }
export type User = Schemas['UserDto']
export type RegisterRequest = Schemas['RegisterRequest']
export type LoginRequest = Schemas['LoginRequest']
export type AuthResponse = Schemas['AuthResponse']
export type TwoFactorChallenge = Schemas['TwoFactorChallengeResponse']
export type TwoFactorLoginRequest = Schemas['TwoFactorLoginRequest']
/** Login step 1 returns either a full session or a 2FA challenge ticket. */
export type LoginResult = AuthResponse | TwoFactorChallenge

export function isTwoFactorChallenge(result: LoginResult): result is TwoFactorChallenge {
  return (result as TwoFactorChallenge).twoFactorRequired === true
}
/** Validation problems extend ProblemDetails with field errors; other problems simply omit `errors`. */
export type ProblemDetails = Schemas['ProblemDetails'] &
  Partial<Pick<Schemas['HttpValidationProblemDetails'], 'errors'>>

/**
 * SignalR `TickerUpdated` payload item (hub messages are not part of the OpenAPI document).
 * Mirrors TickerDto in backend Market.Application/Abstractions.
 */
export type Ticker = {
  slug: string
  symbol: string
  priceUsd: number
  change24hPct: number | null
  volume24hUsd: number | null
  marketCapUsd: number | null
  timestamp: string
}
