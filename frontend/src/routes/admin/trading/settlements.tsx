import { createFileRoute, useNavigate } from '@tanstack/react-router'
import { z } from 'zod'

import type { SettlementsSearchState } from '@/features/admin-trading/components/settlements-page'
import { SettlementsPage } from '@/features/admin-trading/components/settlements-page'

/** Bộ lọc nằm trên URL để chia sẻ được và nút back hoạt động đúng. */
const searchSchema = z.object({
  status: z.enum(['failed', 'pending', 'settled', 'all']).catch('failed'),
  page: z.coerce.number().int().min(1).catch(1),
})

export const Route = createFileRoute('/admin/trading/settlements')({
  validateSearch: searchSchema,
  component: SettlementsRoute,
})

function SettlementsRoute() {
  const search = Route.useSearch()
  const navigate = useNavigate({ from: '/admin/trading/settlements' })

  const state: SettlementsSearchState = { status: search.status, page: search.page }

  return (
    <SettlementsPage
      search={state}
      onSearchChange={(next) => {
        void navigate({ search: { status: next.status, page: next.page } })
      }}
    />
  )
}
