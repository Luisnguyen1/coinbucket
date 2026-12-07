import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'

import type { KycTier, KycVerificationState, SimulateReviewRequest } from '@/lib/api/types'

import { kycApi, kycKeys, kycQueries } from '../api/kyc-api'

/** States where the provider is still working, so the page keeps polling for the decision. */
const ACTIVE_STATES: readonly KycVerificationState[] = ['Initiated', 'Pending', 'InReview']

export function isActiveState(status: KycVerificationState | undefined): boolean {
  return status !== undefined && ACTIVE_STATES.includes(status)
}

/**
 * The user's KYC state. Polls every 10 seconds while the latest verification is still in
 * flight so a provider decision lands on the page without a reload (KYC-002-FE).
 */
export function useKycStatus(options: { enabled?: boolean } = {}) {
  return useQuery({
    ...kycQueries.me(),
    enabled: options.enabled ?? true,
    refetchInterval: (query) =>
      isActiveState(query.state.data?.verifications[0]?.status) ? 10_000 : false,
  })
}

export function useStartVerification() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (targetTier: KycTier) => kycApi.startVerification(targetTier),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: kycKeys.all }),
  })
}

/** Tier caps and current usage (KYC-003); polls while a verification is in flight so an approval raises them. */
export function useMyLimits(active = false) {
  return useQuery({
    ...kycQueries.myLimits(),
    refetchInterval: active ? 10_000 : false,
  })
}

export function useRefreshAccessToken() {
  return useMutation({ mutationFn: () => kycApi.refreshAccessToken() })
}

/** Dev-only review simulation; refreshes the KYC state so the page shows the outcome at once. */
export function useSimulateReview() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (body: SimulateReviewRequest) => kycApi.simulateReview(body),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: kycKeys.all }),
  })
}
