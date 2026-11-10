import { createFileRoute } from '@tanstack/react-router'

import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { ChangePasswordForm } from '@/features/account/components/change-password-form'
import { LinkedAccounts } from '@/features/account/components/linked-accounts'
import { PreferencesForm } from '@/features/account/components/preferences-form'
import { ProfileForm } from '@/features/account/components/profile-form'
import { useProfile } from '@/features/account/hooks/use-account'

export const Route = createFileRoute('/settings/profile')({
  component: ProfileSettingsPage,
})

function ProfileSettingsPage() {
  const { data: profile, isLoading, isError, error } = useProfile()

  return (
    <div className="grid max-w-2xl gap-6">
      <div className="flex flex-col gap-1">
        <h2 className="text-2xl font-semibold tracking-tight">Profile</h2>
        <p className="text-sm text-muted-foreground">
          Your name and the preferences every device uses after sign-in.
        </p>
      </div>

      {isError ? (
        <p role="alert" className="text-sm text-destructive">
          Could not load your profile: {error.message}
        </p>
      ) : isLoading || !profile ? (
        <div className="grid gap-6">
          <Skeleton className="h-40 w-full" />
          <Skeleton className="h-56 w-full" />
        </div>
      ) : (
        <>
          <Card>
            <CardHeader>
              <CardTitle className="text-base">Account</CardTitle>
              <CardDescription>
                Your display name is shown in the header and on shared pages.
              </CardDescription>
            </CardHeader>
            <CardContent>
              <ProfileForm profile={profile} />
            </CardContent>
          </Card>

          <Card>
            <CardHeader>
              <CardTitle className="text-base">Preferences</CardTitle>
              <CardDescription>
                Currency, theme and time zone are stored on your account and applied on every login.
              </CardDescription>
            </CardHeader>
            <CardContent>
              <PreferencesForm profile={profile} />
            </CardContent>
          </Card>

          <Card>
            <CardHeader>
              <CardTitle className="text-base">Linked accounts</CardTitle>
              <CardDescription>
                Sign in with Google in addition to your password. Linking never merges another
                account.
              </CardDescription>
            </CardHeader>
            <CardContent>
              <LinkedAccounts />
            </CardContent>
          </Card>

          <Card>
            <CardHeader>
              <CardTitle className="text-base">Password</CardTitle>
              <CardDescription>
                Changing your password signs you out on every other device.
              </CardDescription>
            </CardHeader>
            <CardContent>
              <ChangePasswordForm />
            </CardContent>
          </Card>
        </>
      )}
    </div>
  )
}
