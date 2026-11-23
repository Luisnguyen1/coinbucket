import { createFileRoute } from '@tanstack/react-router'
import { useTranslation } from 'react-i18next'

import { KycCard } from '@/features/account/components/kyc-card'

export const Route = createFileRoute('/account/kyc')({
  component: KycPage,
})

function KycPage() {
  const { t } = useTranslation()

  return (
    <div className="flex flex-col gap-6">
      <div className="flex flex-col gap-1">
        <h2 className="text-lg font-semibold tracking-tight">{t('account.kyc.pageTitle')}</h2>
        <p className="text-sm text-muted-foreground">{t('account.kyc.pageDescription')}</p>
      </div>
      <KycCard />
    </div>
  )
}
