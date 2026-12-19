import { createFileRoute } from '@tanstack/react-router'

import { AntiPhishingCard } from '@/features/account/components/anti-phishing-card'
import { LoginHistoryCard } from '@/features/account/components/login-history-card'
import { PasskeysCard } from '@/features/account/components/passkeys-card'
import { SessionsCard } from '@/features/account/components/sessions-card'
import { TwoFactorCard } from '@/features/account/components/two-factor-card'

export const Route = createFileRoute('/account/security')({
  component: SecurityPage,
})

function SecurityPage() {
  return (
    <div className="flex flex-col gap-6">
      <TwoFactorCard />
      <SessionsCard />
      <LoginHistoryCard />
      <AntiPhishingCard />
      <PasskeysCard />
    </div>
  )
}
