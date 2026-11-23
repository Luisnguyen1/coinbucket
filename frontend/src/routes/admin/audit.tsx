import { createFileRoute, useNavigate } from '@tanstack/react-router'
import { z } from 'zod'

import type { AuditSearchState } from '@/features/admin/components/audit/audit-page'
import { AuditPage } from '@/features/admin/components/audit/audit-page'

const uuid = z.string().uuid().optional().catch(undefined)
const date = z
  .string()
  .regex(/^\d{4}-\d{2}-\d{2}$/)
  .optional()
  .catch(undefined)

const searchSchema = z.object({
  actor: uuid,
  subjectType: z.string().max(64).optional().catch(undefined),
  subjectId: uuid,
  action: z.string().max(128).optional().catch(undefined),
  from: date,
  to: date,
  page: z.coerce.number().int().min(1).catch(1),
})

/** Audit log is URL-driven: every filter is shareable and the back button works. */
export const Route = createFileRoute('/admin/audit')({
  validateSearch: searchSchema,
  component: AuditRoute,
})

function AuditRoute() {
  const search = Route.useSearch()
  const navigate = useNavigate({ from: '/admin/audit' })

  const state: AuditSearchState = {
    actorUserId: search.actor,
    subjectType: search.subjectType,
    subjectId: search.subjectId,
    action: search.action,
    from: search.from,
    to: search.to,
    page: search.page,
  }

  return (
    <AuditPage
      search={state}
      onSearchChange={(next) => {
        void navigate({
          search: {
            actor: next.actorUserId,
            subjectType: next.subjectType,
            subjectId: next.subjectId,
            action: next.action,
            from: next.from,
            to: next.to,
            page: next.page,
          },
        })
      }}
    />
  )
}
