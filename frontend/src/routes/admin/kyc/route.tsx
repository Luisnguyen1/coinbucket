import { createFileRoute, redirect } from '@tanstack/react-router'

/**
 * KYC is switched off while CoinBucket runs as a non-custodial research product (the public
 * KYC routes show the compliance notice). Old bookmarks to the review console and the limits
 * editor land on the dashboard; delete this guard to bring the pages back.
 */
export const Route = createFileRoute('/admin/kyc')({
  beforeLoad: () => {
    throw redirect({ to: '/admin', replace: true })
  },
})
