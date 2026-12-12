import { createFileRoute } from '@tanstack/react-router'
import { useTranslation } from 'react-i18next'
import { z } from 'zod'

import { AuthSplitLayout } from '@/features/auth/components/auth-split-layout'
import { ResetPasswordForm } from '@/features/auth/components/reset-password-form'
import { seoMeta } from '@/lib/seo'

// Optional so a direct visit without a token shows the calm "link expired" state
// instead of the router error screen; the API still validates both values.
const searchSchema = z.object({
  uid: z.uuid().optional(),
  token: z.string().min(1).optional(),
})

export const Route = createFileRoute('/reset-password')({
  validateSearch: searchSchema,
  head: () =>
    seoMeta({
      title: 'Đặt lại mật khẩu | CoinBucket',
      description: 'Chọn mật khẩu mới cho tài khoản CoinBucket của bạn.',
      noIndex: true,
    }),
  component: ResetPasswordPage,
})

function ResetPasswordPage() {
  const { t } = useTranslation()
  const { uid, token } = Route.useSearch()

  return (
    <AuthSplitLayout title={t('auth.reset.title')} description={t('auth.reset.description')}>
      <ResetPasswordForm uid={uid} token={token} />
    </AuthSplitLayout>
  )
}
