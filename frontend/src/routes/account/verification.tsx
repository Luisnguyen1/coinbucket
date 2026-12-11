import { createFileRoute } from '@tanstack/react-router'

import { ComplianceRedirectNotice } from '@/features/market/components/compliance-redirect-notice'

export const Route = createFileRoute('/account/verification')({
  component: VerificationCompliancePage,
})

function VerificationCompliancePage() {
  return <ComplianceRedirectNotice />
}
