import { createFileRoute } from '@tanstack/react-router'
import { useTranslation } from 'react-i18next'

import { AuthSplitLayout } from '@/features/auth/components/auth-split-layout'
import { RegisterForm } from '@/features/auth/components/register-form'
import { seoMeta } from '@/lib/seo'

export const Route = createFileRoute('/register')({
  // Auth pages add nothing to search indexes.
  head: () =>
    seoMeta({
      title: 'Tạo tài khoản | CoinBucket',
      description: 'Tạo tài khoản CoinBucket để lưu danh sách theo dõi và nhận cập nhật giá.',
      noIndex: true,
    }),
  component: RegisterPage,
})

function RegisterPage() {
  const { t } = useTranslation()

  return (
    <AuthSplitLayout
      title={t('auth.register.title')}
      description={t('auth.register.description')}
    >
      <RegisterForm />
    </AuthSplitLayout>
  )
}
