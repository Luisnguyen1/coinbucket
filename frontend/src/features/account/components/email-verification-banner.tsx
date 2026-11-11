import { MailWarning } from 'lucide-react'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { toast } from 'sonner'

import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { useAuth } from '@/features/auth/hooks/use-auth'
import { ApiError } from '@/lib/api/client'

import { emailVerificationApi } from '../api/account-api'

const RESEND_COOLDOWN_SECONDS = 60

/**
 * Shown on every account page while signed in with an unconfirmed email. The resend button
 * respects the server rate limit: after a successful send it counts down a local cooldown,
 * and a rate-limited request surfaces the server's own message instead of a generic error.
 */
export function EmailVerificationBanner() {
  const { t } = useTranslation()
  const { user } = useAuth()
  const [cooldown, setCooldown] = useState(0)
  const [sending, setSending] = useState(false)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    if (cooldown <= 0) return
    const timer = window.setInterval(() => setCooldown((left) => Math.max(0, left - 1)), 1_000)
    return () => window.clearInterval(timer)
  }, [cooldown])

  if (!user || user.emailConfirmed) return null

  const resend = async () => {
    if (!user.email || sending || cooldown > 0) return
    setSending(true)
    setError(null)
    try {
      await emailVerificationApi.resend(user.email)
      setCooldown(RESEND_COOLDOWN_SECONDS)
      toast.success(t('account.verifyEmail.resent'))
    } catch (cause) {
      // 400 with a problem detail is the rate limit; anything else falls back to a retry hint.
      setError(
        cause instanceof ApiError && cause.status === 400
          ? cause.message
          : t('account.verifyEmail.resendFailed'),
      )
    } finally {
      setSending(false)
    }
  }

  return (
    <Alert variant="warning">
      <MailWarning aria-hidden />
      <AlertTitle>{t('account.verifyEmail.title')}</AlertTitle>
      <AlertDescription>
        <p>{t('account.verifyEmail.description', { email: user.email })}</p>
        <div className="mt-1 flex flex-wrap items-center gap-2">
          <Button
            size="sm"
            variant="outline"
            disabled={sending || cooldown > 0}
            onClick={() => void resend()}
          >
            {sending
              ? t('account.verifyEmail.sending')
              : cooldown > 0
                ? t('account.verifyEmail.resendIn', { seconds: cooldown })
                : t('account.verifyEmail.resend')}
          </Button>
          {error && (
            <p role="alert" className="text-sm text-destructive">
              {error}
            </p>
          )}
        </div>
      </AlertDescription>
    </Alert>
  )
}
