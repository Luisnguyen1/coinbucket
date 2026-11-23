import { createFileRoute, redirect } from '@tanstack/react-router'

import { AssetsPage } from '@/features/trading/components/assets-page'
import { seoMeta } from '@/lib/seo'

/** Wallet overview. Protected: balances are per-account. */
export const Route = createFileRoute('/assets')({
  beforeLoad: ({ context, location }) => {
    if (!context.isAuthenticated()) {
      throw redirect({ to: '/login', search: { redirect: location.href } })
    }
  },
  // Per-account balances; never indexable.
  head: () =>
    seoMeta({
      title: 'Tài sản | CoinBucket',
      description: 'Tổng quan số dư tài sản của bạn trên CoinBucket.',
      noIndex: true,
    }),
  component: AssetsPage,
})
