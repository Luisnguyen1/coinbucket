import { createFileRoute } from '@tanstack/react-router'
import { useTranslation } from 'react-i18next'

import { ApiKeysCard } from '@/features/account/components/api-keys-card'

export const Route = createFileRoute('/settings/api-keys')({
  component: SettingsApiKeysPage,
})

function SettingsApiKeysPage() {
  const { t } = useTranslation()

  return (
    <div className="flex flex-col gap-6">
      <div className="flex flex-col gap-1">
        <h2 className="text-lg font-semibold tracking-tight">{t('account.apiKeys.pageTitle')}</h2>
        <p className="text-sm text-muted-foreground">{t('account.apiKeys.pageDescription')}</p>
      </div>
      <ApiKeysCard />
    </div>
  )
}
