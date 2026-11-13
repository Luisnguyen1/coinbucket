import { createFileRoute } from '@tanstack/react-router'
import { useTranslation } from 'react-i18next'
import { z } from 'zod'

import { AuthSplitLayout } from '@/features/auth/components/auth-split-layout'
import { LoginForm } from '@/features/auth/components/login-form'
import { seoMeta } from '@/lib/seo'

const searchSchema = z.object({
  // Only allow in-app paths to avoid open redirects.
  redirect: z
    .string()
    .refine((v) => v.startsWith('/') && !v.startsWith('//'))
    .optional()
    .catch(undefined),
})

export const Route = createFileRoute('/login')({
  validateSearch: searchSchema,
  // Auth pages add nothing to search indexes.
  head: () =>
    seoMeta({
      title: 'Đăng nhập | CoinBucket',
      description: 'Đăng nhập CoinBucket để theo dõi danh sách tiền mã hoá của bạn.',
      noIndex: true,
    }),
  component: LoginPage,
})

function LoginPage() {
  const { redirect } = Route.useSearch()
  const { t } = useTranslation()

  return (
    <AuthSplitLayout title={t('auth.login.title')} description={t('auth.login.description')}>
      <LoginForm redirectTo={redirect} />
    </AuthSplitLayout>
  )
}
