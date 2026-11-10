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
export type User = Schemas['UserDto']
export type UserPreferences = Schemas['UserPreferencesDto']
export type Profile = Schemas['ProfileDto']
export type UpdateProfileRequest = Schemas['UpdateProfileRequest']
export type UpdatePreferencesRequest = Schemas['UpdatePreferencesRequest']
export type ChangePasswordRequest = Schemas['ChangePasswordRequest']
export type ExternalLogin = Schemas['ExternalLoginDto']
export type ExternalLinkTicket = Schemas['ExternalLinkTicketDto']
export type RegisterRequest = Schemas['RegisterRequest']
export type LoginRequest = Schemas['LoginRequest']
export type VerifyEmailRequest = Schemas['VerifyEmailRequest']
export type ForgotPasswordRequest = Schemas['ForgotPasswordRequest']
export type ResetPasswordRequest = Schemas['ResetPasswordRequest']
export type AuthResponse = Schemas['AuthResponse']
/** Validation problems extend ProblemDetails with field errors; other problems simply omit `errors`. */
export type ProblemDetails = Schemas['ProblemDetails'] &
  Partial<Pick<Schemas['HttpValidationProblemDetails'], 'errors'>> & {
    /** Stable business error code, e.g. `Identity.InvalidVerificationToken`. */
    code?: string
  }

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
