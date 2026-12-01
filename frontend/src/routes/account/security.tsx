import { createFileRoute } from '@tanstack/react-router'
import { useTranslation } from 'react-i18next'

import { AntiPhishingCard } from '@/features/account/components/anti-phishing-card'
import { LoginHistoryCard } from '@/features/account/components/login-history-card'
import { PasskeysCard } from '@/features/account/components/passkeys-card'
import { SessionsCard } from '@/features/account/components/sessions-card'
import { TwoFactorCard } from '@/features/account/components/two-factor-card'

export const Route = createFileRoute('/account/security')({
  component: SecurityPage,
})

function SecurityPage() {
  const { t } = useTranslation()

  return (
    <div className="flex flex-col gap-6">
      <div className="flex flex-col gap-1">
        <h2 className="text-lg font-semibold tracking-tight">{t('account.security.title')}</h2>
        <p className="text-sm text-muted-foreground">{t('account.security.description')}</p>
      </div>
      <TwoFactorCard />
      <SessionsCard />
      <LoginHistoryCard />
      <AntiPhishingCard />
      <PasskeysCard />
    </div>
  )
}
