import { createFileRoute, redirect } from '@tanstack/react-router'

import { WalletPage } from '@/features/wallet/components/wallet-page'

export const Route = createFileRoute('/wallet')({
  // Protected route: bounce anonymous users to login and come back afterwards.
  beforeLoad: ({ context, location }) => {
    if (!context.isAuthenticated()) {
      throw redirect({ to: '/login', search: { redirect: location.href } })
    }
  },
  component: WalletPage,
})
