import { createFileRoute } from '@tanstack/react-router'

import { ReviewDetailPage } from '@/features/admin/components/kyc/review-detail-page'

export const Route = createFileRoute('/admin/kyc/$verificationId')({
  component: RouteComponent,
})

function RouteComponent() {
  const { verificationId } = Route.useParams()
  return <ReviewDetailPage verificationId={verificationId} />
}
