import { createFileRoute } from '@tanstack/react-router'

import { ProfileForm } from '@/features/account/components/profile-form'

export const Route = createFileRoute('/account/profile')({
  component: ProfilePage,
})

function ProfilePage() {
  return <ProfileForm />
}
