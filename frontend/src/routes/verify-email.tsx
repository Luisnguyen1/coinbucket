import { createFileRoute, Link } from '@tanstack/react-router'
import { CircleCheck, MailWarning } from 'lucide-react'
import { useEffect, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { z } from 'zod'

import { Button, buttonVariants } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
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

  return (
    <div className="flex justify-center py-10">
      <Card className="w-full max-w-md">
        {verify.isSuccess ? (
          <>
            <CardHeader>
              <CircleCheck className="size-8 text-up" />
              <CardTitle className="text-xl">{t('auth.verify.verifiedTitle')}</CardTitle>
              <CardDescription>{t('auth.verify.verifiedDescription')}</CardDescription>
            </CardHeader>
            <CardContent>
              <Link to="/" className={buttonVariants()}>
                {t('auth.verify.backToMarkets')}
              </Link>
            </CardContent>
          </>
        ) : verify.isError || !userId || !token ? (
          <>
            <CardHeader>
              <MailWarning className="size-8 text-destructive" />
              <CardTitle className="text-xl">{t('auth.verify.errorTitle')}</CardTitle>
              <CardDescription>
                {!userId || !token || (verify.error instanceof ApiError && verify.error.status === 400)
                  ? t('auth.verify.errorInvalid')
                  : t('auth.verify.errorFailed')}
              </CardDescription>
            </CardHeader>
            <CardContent className="grid gap-3">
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
            </CardContent>
          </>
        ) : (
          <>
            <CardHeader>
              <CardTitle className="text-xl">{t('auth.verify.verifyingTitle')}</CardTitle>
              <CardDescription>{t('auth.verify.verifyingDescription')}</CardDescription>
            </CardHeader>
            <CardContent>
              <div className="h-2 w-full animate-pulse rounded bg-muted" />
            </CardContent>
          </>
        )}
      </Card>
    </div>
  )
}
