import { createFileRoute } from '@tanstack/react-router'
import { useTranslation } from 'react-i18next'

import { AuthSplitLayout } from '@/features/auth/components/auth-split-layout'
import { ForgotPasswordForm } from '@/features/auth/components/forgot-password-form'
import { seoMeta } from '@/lib/seo'

export const Route = createFileRoute('/forgot-password')({
  head: () =>
    seoMeta({
      title: 'Quên mật khẩu | CoinBucket',
      description: 'Yêu cầu liên kết đặt lại mật khẩu cho tài khoản CoinBucket của bạn.',
      noIndex: true,
    }),
  component: ForgotPasswordPage,
})

function ForgotPasswordPage() {
  const { t } = useTranslation()

  return (
    <AuthSplitLayout title={t('auth.forgot.title')} description={t('auth.forgot.description')}>
      <ForgotPasswordForm />
    </AuthSplitLayout>
  )
}
