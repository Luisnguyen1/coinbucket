import { createFileRoute, Link } from '@tanstack/react-router'
import { CircleCheck, MailWarning } from 'lucide-react'
import { useEffect, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { z } from 'zod'

import { Button, buttonVariants } from '@/components/ui/button'
import { AuthSplitLayout } from '@/features/auth/components/auth-split-layout'
import { useAuth, useResendVerification, useVerifyEmail } from '@/features/auth/hooks/use-auth'
import { ApiError } from '@/lib/api/client'
import { seoMeta } from '@/lib/seo'

// Optional so a direct visit shows the calm "invalid link" card instead of the router
// error screen; the API still validates both values.
const searchSchema = z.object({
  userId: z.uuid().optional(),
  token: z.string().min(1).optional(),
})

export const Route = createFileRoute('/verify-email')({
  validateSearch: searchSchema,
  head: () =>
    seoMeta({
      title: 'Xác thực email | CoinBucket',
      description: 'Xác nhận địa chỉ email cho tài khoản CoinBucket của bạn.',
      noIndex: true,
    }),
  component: VerifyEmailPage,
})

function VerifyEmailPage() {
  const { t } = useTranslation()
  const { userId, token } = Route.useSearch()
  const { status } = useAuth()
  const verify = useVerifyEmail()
  const resend = useResendVerification()
  const started = useRef(false)
  const [resendMessage, setResendMessage] = useState<string | null>(null)

  useEffect(() => {
    // StrictMode mounts effects twice in development; the token must only be consumed once.
    if (started.current || !userId || !token) return
    started.current = true
    verify.mutate({ userId, token })
    // eslint-disable-next-line react-hooks/exhaustive-deps -- run once for this link
  }, [userId, token])

  const onResend = async () => {
    setResendMessage(null)
    try {
      await resend.mutateAsync()
      setResendMessage(t('auth.verify.resendSent'))
    } catch {
      setResendMessage(t('auth.verify.resendFailed'))
    }
  }

  if (verify.isSuccess) {
    return (
      <AuthSplitLayout
        title={t('auth.verify.verifiedTitle')}
        description={t('auth.verify.verifiedDescription')}
      >
        <CircleCheck className="size-8 text-up" />
        <Link to="/" className={buttonVariants({ className: 'mt-7' })}>
          {t('auth.verify.backToMarkets')}
        </Link>
      </AuthSplitLayout>
    )
  }

  if (verify.isError || !userId || !token) {
    return (
      <AuthSplitLayout
        title={t('auth.verify.errorTitle')}
        description={
          !userId || !token || (verify.error instanceof ApiError && verify.error.status === 400)
            ? t('auth.verify.errorInvalid')
            : t('auth.verify.errorFailed')
        }
      >
        <MailWarning className="size-8 text-destructive" />
        <div className="mt-7 grid gap-3">
          {status === 'authenticated' ? (
            <>
              <Button onClick={onResend} disabled={resend.isPending}>
                {resend.isPending ? t('auth.verify.sending') : t('auth.verify.resend')}
              </Button>
              {resendMessage && (
                <p className="text-sm text-muted-foreground" role="status">
                  {resendMessage}
                </p>
              )}
            </>
          ) : (
            <p className="text-sm text-muted-foreground">{t('auth.verify.loginHint')}</p>
          )}
          <Link to="/login" className={buttonVariants({ variant: 'outline' })}>
            {t('auth.verify.goToLogin')}
          </Link>
        </div>
      </AuthSplitLayout>
    )
  }

  return (
    <AuthSplitLayout
      title={t('auth.verify.verifyingTitle')}
      description={t('auth.verify.verifyingDescription')}
    >
      <div className="mt-7 h-2 w-full animate-pulse rounded bg-muted" />
    </AuthSplitLayout>
  )
}
