import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useTranslation } from 'react-i18next'
import { toast } from 'sonner'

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
