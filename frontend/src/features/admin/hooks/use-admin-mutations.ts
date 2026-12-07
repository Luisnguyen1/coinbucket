import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useTranslation } from 'react-i18next'
import { toast } from 'sonner'

import type { TierLimitItem } from '@/lib/api/types'

import { adminApi, adminKeys } from '../api/admin-api'

/** Manual KYC decision. Errors are surfaced by the caller; success invalidates the queue. */
export function useDecideKycReview() {
  const queryClient = useQueryClient()
  const { t } = useTranslation()

  return useMutation({
    mutationFn: adminApi.decideKycReview,
    onSuccess: () => {
      toast.success(t('admin.kyc.decision.success'))
      void queryClient.invalidateQueries({ queryKey: adminKeys.kyc.reviews() })
    },
  })
}

/** Upserts the tier limit matrix with a mandatory reason. On success the returned rows hydrate the cache. */
export function useUpdateTierLimits() {
  const queryClient = useQueryClient()
  const { t } = useTranslation()

  return useMutation({
    mutationFn: (input: { limits: TierLimitItem[]; reason: string }) =>
      adminApi.updateTierLimits(input.limits, input.reason),
    onSuccess: (limits) => {
      toast.success(t('admin.kyc.limits.saved'))
      queryClient.setQueryData(adminKeys.kyc.limits(), limits)
    },
  })
}

/** CSV export of the audit log with the current filters; failure is a toast. */
export function useAuditCsvExport() {
  const { t } = useTranslation()

  return useMutation({
    mutationFn: adminApi.exportAuditCsv,
    onError: (error) => toast.error(t('admin.audit.exportError', { message: error.message })),
  })
}

/**
 * Admin user actions (ADM-002). Errors are surfaced by the calling dialog; success invalidates the
 * user search so frozen/locked badges refresh immediately.
 */
function useInvalidateUsers() {
  const queryClient = useQueryClient()

  return () => void queryClient.invalidateQueries({ queryKey: adminKeys.users.root() })
}

/** Freezes an account: far-future lockout + all refresh tokens revoked. */
export function useFreezeUser() {
  const { t } = useTranslation()
  const invalidate = useInvalidateUsers()

  return useMutation({
    mutationFn: adminApi.freezeUser,
    onSuccess: () => {
      toast.success(t('admin.users.actions.frozen'))
      invalidate()
    },
  })
}

/** Lifts an admin freeze so the account can sign in again. */
export function useUnfreezeUser() {
  const { t } = useTranslation()
  const invalidate = useInvalidateUsers()

  return useMutation({
    mutationFn: adminApi.unfreezeUser,
    onSuccess: () => {
      toast.success(t('admin.users.actions.unfrozen'))
      invalidate()
    },
  })
}

/** Signs a user out of every device without locking the account. */
export function useForceLogoutUser() {
  const { t } = useTranslation()
  const invalidate = useInvalidateUsers()

  return useMutation({
    mutationFn: adminApi.forceLogoutUser,
    onSuccess: () => {
      toast.success(t('admin.users.actions.loggedOut'))
      invalidate()
    },
  })
}
