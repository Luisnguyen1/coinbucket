import { createFileRoute, useNavigate } from '@tanstack/react-router'
import { z } from 'zod'

import type { UsersSearchState } from '@/features/admin/components/users/users-page'
import { UsersPage } from '@/features/admin/components/users/users-page'

/** The search box drives the URL: queries are shareable and the back button works. */
const searchSchema = z.object({
  search: z.string().max(256).optional().catch(undefined),
  page: z.coerce.number().int().min(1).catch(1),
})

export const Route = createFileRoute('/admin/users')({
  validateSearch: searchSchema,
  component: UsersRoute,
})

function UsersRoute() {
  const search = Route.useSearch()
  const navigate = useNavigate({ from: '/admin/users' })

  const state: UsersSearchState = { search: search.search, page: search.page }

  return (
    <UsersPage
      search={state}
      onSearchChange={(next) => {
        void navigate({ search: { search: next.search, page: next.page } })
      }}
    />
  )
}
