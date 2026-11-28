import { createFileRoute } from '@tanstack/react-router'

import { OpsPage } from '@/features/admin-trading/components/ops-page'

/** ADX-002: dashboard vận hành sàn, chỉ dành cho vai trò trading-admin. */
export const Route = createFileRoute('/admin/trading/ops')({
  component: OpsPage,
})
