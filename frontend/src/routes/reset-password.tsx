import { createFileRoute } from '@tanstack/react-router'
import { z } from 'zod'

import { ResetPasswordForm } from '@/features/auth/components/reset-password-form'

const searchSchema = z.object({
  uid: z.uuid(),
  token: z.string().min(1),
})

export const Route = createFileRoute('/reset-password')({
  validateSearch: searchSchema,
  component: ResetPasswordPage,
})

function ResetPasswordPage() {
  const { uid, token } = Route.useSearch()
  return (
    <div className="flex justify-center py-10">
      <ResetPasswordForm uid={uid} token={token} />
    </div>
  )
}
