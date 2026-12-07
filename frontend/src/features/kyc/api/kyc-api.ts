import { api, unwrap } from '@/lib/api/client'
import type {
  AccessTokenResponse,
  KycLimitUsage,
  KycMe,
  KycTier,
  SimulateReviewRequest,
  StartVerificationResponse,
} from '@/lib/api/types'

/**
 * KYC API: the user's verification state, starting a verification, refreshing the
 * Sumsub WebSDK access token, the tier limits (KYC-003) and the dev-only review simulation.
 */

/** TanStack Query key factory — logout and the widget callbacks invalidate through `all`. */
export const kycKeys = {
  all: ['kyc'] as const,
  me: () => [...kycKeys.all, 'me'] as const,
  limits: () => [...kycKeys.all, 'limits'] as const,
}

export const kycQueries = {
  me: () => ({ queryKey: kycKeys.me(), queryFn: () => kycApi.me() }),
  myLimits: () => ({ queryKey: kycKeys.limits(), queryFn: () => kycApi.myLimits() }),
}

export const kycApi = {
  me: () => unwrap(api.GET('/api/kyc/me')) as Promise<KycMe>,
  myLimits: () => unwrap(api.GET('/api/kyc/me/limits')) as Promise<KycLimitUsage[]>,
  startVerification: (targetTier: KycTier) =>
    unwrap(api.POST('/api/kyc/verifications', { body: { targetTier } })) as Promise<StartVerificationResponse>,
  refreshAccessToken: () =>
    unwrap(api.POST('/api/kyc/verifications/current/access-token')) as Promise<AccessTokenResponse>,
  /** Dev-only; the backend answers `Kyc.ProviderDisabled` unless the Fake provider is active. */
  simulateReview: (body: SimulateReviewRequest) =>
    unwrap(api.POST('/api/kyc/dev/simulate-review', { body })),
}
