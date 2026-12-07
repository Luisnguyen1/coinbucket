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
export type LoginResponse = Schemas['LoginResponse']
export type TwoFactorChallengeDto = Schemas['TwoFactorChallengeDto']
export type TwoFactorLoginResponse = Schemas['TwoFactorLoginResponse']
/** Step 2 request: exactly one of `code` (TOTP) or `recoveryCode` is set; the legacy `ticket` is null. */
export type TwoFactorLoginRequest = Schemas['TwoFactorLoginRequest']
/** Login step 1 returns either a full session or a short-lived 2FA challenge. */
export type LoginResult = LoginResponse
export type TwoFactorChallenge = LoginResponse & {
  requiresTwoFactor: true
  challenge: TwoFactorChallengeDto
}

/** Email verification, password recovery and external sign-in. */
export type VerifyEmailRequest = Schemas['VerifyEmailRequest']
export type ForgotPasswordRequest = Schemas['ForgotPasswordRequest']
export type ResetPasswordRequest = Schemas['ResetPasswordRequest']
export type ChangePasswordRequest = Schemas['ChangePasswordRequest']
export type ExternalLogin = Schemas['ExternalLoginDto']
export type ExternalLinkTicket = Schemas['ExternalLinkTicketDto']

/** Admin portal (back-office) DTOs. */
export type AuditEntry = Schemas['AuditEntryDto']
export type AuditChainVerification = Schemas['AuditChainVerificationDto']
export type KycReview = Schemas['KycReviewDto']
export type TierLimit = Schemas['TierLimitDto']
export type TierLimitItem = Schemas['TierLimitItem']
export type KycLimitUsage = Schemas['KycLimitUsageDto']
export type AdminUserSummary = Schemas['AdminUserSummaryDto']
export type AdminUserDetail = Schemas['AdminUserDetailDto']

/** Account area (security settings, KYC, notifications, privacy). */
export type Session = Schemas['SessionDto']
export type LoginAttempt = Schemas['LoginAttemptDto']
export type SecuritySummary = Schemas['SecuritySummaryDto']
export type TwoFactorSetupResponse = Schemas['TwoFactorSetupResponse']
export type TwoFactorEnabledResponse = Schemas['TwoFactorEnabledResponse']
export type ApiKey = Schemas['ApiKeyDto']
export type Passkey = Schemas['PasskeyDto']
export type ApiKeyCreated = Schemas['ApiKeyCreatedDto']
export type ApiKeyCreateRequest = Schemas['CreateApiKeyRequest']
export type ApiKeyUpdateRequest = Schemas['UpdateApiKeyRequest']
/** Allowed scopes for /api/account/api-keys. */
export type ApiKeyScope = 'read' | 'trade' | 'withdraw'
export type KycProfile = Schemas['KycProfileDto']
/** KYC status wire form (`KycOutcomeProcessor.ToWireForm` in the backend). */
export type KycStatus = 'none' | 'pending' | 'in_review' | 'approved' | 'rejected' | 'expired'
/** KYC-002 verification flow (`/account/verification`). */
export type KycMe = Schemas['KycMeDto']
export type KycVerification = Schemas['KycVerificationDto']
export type KycVerificationState = Schemas['KycVerificationState']
export type KycTier = Schemas['KycTier']
export type StartVerificationResponse = Schemas['StartVerificationResponse']
export type AccessTokenResponse = Schemas['AccessTokenResponse']
export type SimulateReviewRequest = Schemas['SimulateReviewRequest']
export type NotificationCategory = Schemas['NotificationCategory']
export type AppNotification = Schemas['NotificationDto']
export type NotificationPreferences = Schemas['NotificationPreferencesDto']
export type NotificationPreferenceItem = Schemas['NotificationPreferenceItem']
export type UserProfile = Schemas['UserProfileDto']
export type UpdateProfileRequest = Schemas['UpdateProfileRequest']
export type UserDataExport = Schemas['UserDataExportDto']
export type ClosedAccountResponse = Schemas['ClosedAccountResponse']

export function isTwoFactorChallenge(result: LoginResult): result is TwoFactorChallenge {
  return result.requiresTwoFactor === true && result.challenge != null
}
/**
 * Validation problems extend ProblemDetails with field errors; the backend also stamps a
 * stable dotted error code (`code`) into the extensions of every problem it produces.
 */
export type ProblemDetails = Schemas['ProblemDetails'] &
  Partial<Pick<Schemas['HttpValidationProblemDetails'], 'errors'>> & { code?: string }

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
