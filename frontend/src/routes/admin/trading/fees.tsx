import { createFileRoute } from '@tanstack/react-router'

import { FeesPage } from '@/features/admin-trading/components/fees-page'

/** ADX-001: sửa bảng phí maker/taker theo bậc VIP. */
export const Route = createFileRoute('/admin/trading/fees')({
  component: FeesPage,
})
