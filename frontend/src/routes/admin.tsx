import { createFileRoute, redirect } from '@tanstack/react-router'

import { AdminShell } from '@/features/admin/components/admin-shell'

/**
 * Back-office portal layout. Anonymous visitors are bounced to login and sent back
 * after signing in; role enforcement stays server-side and surfaces as a 403 view.
 */
export const Route = createFileRoute('/admin')({
  beforeLoad: ({ context, location }) => {
    if (!context.isAuthenticated()) {
      throw redirect({ to: '/login', search: { redirect: location.href } })
    }
  },
  component: AdminShell,
})
