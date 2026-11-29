import { createFileRoute, Link } from '@tanstack/react-router'
import { useTranslation } from 'react-i18next'

import { SessionList } from '@/features/account/components/session-list'

export const Route = createFileRoute('/settings/sessions')({
  component: SettingsSessionsPage,
})

function SettingsSessionsPage() {
  const { t } = useTranslation()

  return (
    <div className="grid max-w-3xl gap-6">
      <div className="flex flex-col gap-1">
        <h2 className="text-2xl font-semibold tracking-tight">{t('settings.sessions.title')}</h2>
        <p className="text-sm text-muted-foreground">{t('settings.sessions.description')}</p>
        <Link to="/settings/login-history" className="text-sm text-primary hover:underline">
          {t('settings.sessions.loginHistoryLink')}
        </Link>
      </div>
      <SessionList />
    </div>
  )
}
