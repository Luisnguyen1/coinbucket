import { createFileRoute } from '@tanstack/react-router'
import { useTranslation } from 'react-i18next'

import { NotificationPreferences } from '@/features/account/components/notification-preferences'
import { NotificationsList } from '@/features/account/components/notifications-list'

export const Route = createFileRoute('/account/notifications')({
  component: NotificationsPage,
})

function NotificationsPage() {
  const { t } = useTranslation()

  return (
    <div className="flex flex-col gap-6">
      <div className="flex flex-col gap-1">
        <h2 className="text-lg font-semibold tracking-tight">
          {t('account.notifications.pageTitle')}
        </h2>
        <p className="text-sm text-muted-foreground">
          {t('account.notifications.pageDescription')}
        </p>
      </div>
      <NotificationsList />
      <NotificationPreferences />
    </div>
  )
}
