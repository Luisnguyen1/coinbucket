import { createFileRoute } from '@tanstack/react-router'

import { PairsPage } from '@/features/admin-trading/components/pairs-page'

/** ADX-001: quản lý cặp giao dịch (bộ lọc, tạm dừng/cho giao dịch lại). */
export const Route = createFileRoute('/admin/trading/pairs')({
  component: PairsPage,
})
