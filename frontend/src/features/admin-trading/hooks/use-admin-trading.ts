import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useTranslation } from 'react-i18next'
import { toast } from 'sonner'

import type { CreatePairInput, UpdateFeeTierInput, UpdatePairInput } from '@/lib/api/types'

import { adminTradingApi, adminTradingKeys } from '../api/admin-trading-api'

/** Thử lại quyết toán: thành công thì làm mới cả dashboard lẫn danh sách job. */
export function useRetrySettlement() {
  const queryClient = useQueryClient()
  const { t } = useTranslation()

  return useMutation({
    mutationFn: adminTradingApi.retrySettlement,
    onSuccess: () => {
      toast.success(t('admin.settlements.retryDialog.success'))
      void queryClient.invalidateQueries({ queryKey: adminTradingKeys.all })
    },
  })
}

/** ADX-001: tạo cặp; dashboard vận hành cũng phải thấy cặp mới ngay. */
export function useCreatePair() {
  const queryClient = useQueryClient()
  const { t } = useTranslation()

  return useMutation({
    mutationFn: (input: CreatePairInput) => adminTradingApi.createPair(input),
    onSuccess: () => {
      toast.success(t('admin.pairs.created'))
      void queryClient.invalidateQueries({ queryKey: adminTradingKeys.pairs() })
      void queryClient.invalidateQueries({ queryKey: adminTradingKeys.overview() })
    },
  })
}

/** ADX-001: sửa bộ lọc hoặc trạng thái cặp; API ghi audit cho từng thay đổi. */
export function useUpdatePair() {
  const queryClient = useQueryClient()
  const { t } = useTranslation()

  return useMutation({
    mutationFn: (input: { symbol: string; values: UpdatePairInput }) =>
      adminTradingApi.updatePair(input.symbol, input.values),
    onSuccess: () => {
      toast.success(t('admin.pairs.saved'))
      void queryClient.invalidateQueries({ queryKey: adminTradingKeys.pairs() })
      void queryClient.invalidateQueries({ queryKey: adminTradingKeys.overview() })
    },
  })
}

/** ADX-001: lưu bảng phí; response hydrate lại cache để editor sạch ngay. */
export function useUpdateFees() {
  const queryClient = useQueryClient()
  const { t } = useTranslation()

  return useMutation({
    mutationFn: (tiers: UpdateFeeTierInput[]) => adminTradingApi.updateFeeSchedule(tiers),
    onSuccess: (fees) => {
      toast.success(t('admin.fees.saved'))
      queryClient.setQueryData(adminTradingKeys.fees(), fees)
    },
  })
}
