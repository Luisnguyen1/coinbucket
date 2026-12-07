import { createFileRoute, useNavigate } from '@tanstack/react-router'
import { z } from 'zod'

import { KycQueuePage, type KycQueueState } from '@/features/admin/components/kyc/kyc-queue-page'

const searchSchema = z.object({
  status: z.enum(['InReview', 'Pending', 'ResubmissionRequested']).optional().catch('InReview'),
  assignedToMe: z.coerce.boolean().optional().catch(false),
  page: z.coerce.number().int().min(1).catch(1),
})

export const Route = createFileRoute('/admin/kyc/')({
  validateSearch: searchSchema,
  component: KycRoute,
})

function KycRoute() {
  const search = Route.useSearch()
  const navigate = useNavigate({ from: '/admin/kyc/' })
  const state: KycQueueState = {
    status: search.status ?? 'InReview',
    assignedToMe: search.assignedToMe ?? false,
    page: search.page,
  }

  return (
    <KycQueuePage
      state={state}
      onStateChange={(next) => {
        void navigate({ search: { status: next.status, assignedToMe: next.assignedToMe, page: next.page } })
      }}
    />
  )
}
