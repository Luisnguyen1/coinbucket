import { createFileRoute } from '@tanstack/react-router'
import { useTranslation } from 'react-i18next'

import { ChangePasswordForm } from '@/features/account/components/change-password-form'
import { ProfileForm } from '@/features/account/components/profile-form'

export const Route = createFileRoute('/settings/profile')({
  component: ProfileSettingsPage,
})

function ProfileSettingsPage() {
  const { t } = useTranslation()

  return (
    <div className="grid max-w-2xl gap-6">
      <div className="flex flex-col gap-1">
        <h2 className="text-2xl font-semibold tracking-tight">{t('settings.profile.title')}</h2>
        <p className="text-sm text-muted-foreground">{t('settings.profile.description')}</p>
      </div>
      <ProfileForm />
      <ChangePasswordForm />
    </div>
  )
}
