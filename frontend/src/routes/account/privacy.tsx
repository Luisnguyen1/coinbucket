import { createFileRoute } from '@tanstack/react-router'
import { useTranslation } from 'react-i18next'

import { PrivacyCards } from '@/features/account/components/privacy-cards'

export const Route = createFileRoute('/account/privacy')({
  component: PrivacyPage,
})

function PrivacyPage() {
  const { t } = useTranslation()

  return (
    <div className="flex flex-col gap-6">
      <div className="flex flex-col gap-1">
        <h2 className="text-lg font-semibold tracking-tight">{t('account.privacy.pageTitle')}</h2>
        <p className="text-sm text-muted-foreground">{t('account.privacy.pageDescription')}</p>
      </div>
      <PrivacyCards />
    </div>
  )
}
