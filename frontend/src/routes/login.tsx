import { createFileRoute } from '@tanstack/react-router'
import { useEffect } from 'react'
import { useTranslation } from 'react-i18next'
import { toast } from 'sonner'
import { z } from 'zod'

import { AuthSplitLayout } from '@/features/auth/components/auth-split-layout'
import { DemoLoginButton } from '@/features/auth/components/demo-login-button'
import { LoginForm } from '@/features/auth/components/login-form'
import { useAuthStore } from '@/features/auth/store'
import { seoMeta } from '@/lib/seo'

export const loginSearchSchema = z.object({
  // Only allow in-app paths to avoid open redirects.
  redirect: z
    .string()
    .refine((v) => v.startsWith('/') && !v.startsWith('//'))
    .optional()
    .catch(undefined),
  // Set after a password reset so the user gets told to sign in again.
  // The router JSON-parses search values, so `?reset=1` arrives as a number.
  reset: z
    .union([z.literal(1), z.literal('1')])
    .transform(() => 1)
    .optional()
    .catch(undefined),
})

export const Route = createFileRoute('/login')({
  validateSearch: loginSearchSchema,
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
  const { redirect, reset } = Route.useSearch()
  const { t } = useTranslation()
  const sessionRevoked = useAuthStore((s) => s.sessionRevoked)
  const acknowledgeSessionRevoked = useAuthStore((s) => s.acknowledgeSessionRevoked)

  useEffect(() => {
    if (!sessionRevoked) return
    toast.warning(t('auth.login.sessionRevoked'))
    acknowledgeSessionRevoked()
  }, [acknowledgeSessionRevoked, sessionRevoked, t])

  return (
    <AuthSplitLayout title={t('auth.login.title')} description={t('auth.login.description')}>
      {reset !== undefined && (
        <p
          role="status"
          className="mb-4 rounded-md bg-up/10 px-4 py-3 text-sm text-up"
        >
          {t('auth.login.passwordReset')}
        </p>
      )}
      <LoginForm redirectTo={redirect} />
      <DemoLoginButton redirectTo={redirect} />
    </AuthSplitLayout>
  )
}
