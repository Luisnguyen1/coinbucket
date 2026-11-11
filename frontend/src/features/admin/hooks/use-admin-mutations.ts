import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useTranslation } from 'react-i18next'
import { toast } from 'sonner'

import type { KycLimitItem } from '@/lib/api/types'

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

/** Upserts the tier limit matrix. On success the returned rows hydrate the cache. */
export function useUpdateKycLimits() {
  const queryClient = useQueryClient()
  const { t } = useTranslation()

  return useMutation({
    mutationFn: (items: KycLimitItem[]) => adminApi.updateKycLimits(items),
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
