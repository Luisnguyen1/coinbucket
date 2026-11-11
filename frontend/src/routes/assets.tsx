import { createFileRoute, redirect } from '@tanstack/react-router'

import { AssetsPage } from '@/features/trading/components/assets-page'

/** Wallet overview. Protected: balances are per-account. */
export const Route = createFileRoute('/assets')({
  beforeLoad: ({ context, location }) => {
    if (!context.isAuthenticated()) {
      throw redirect({ to: '/login', search: { redirect: location.href } })
    }
  },
  component: AssetsPage,
})
