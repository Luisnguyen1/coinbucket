import { MailWarning } from 'lucide-react'
import { useEffect, useState } from 'react'

import { Button } from '@/components/ui/button'
import { isProblemCode } from '@/lib/api/client'

import { useAuth, useResendVerification } from '../hooks/use-auth'

const COOLDOWN_SECONDS = 60

export function EmailVerificationBanner() {
  const { user } = useAuth()
  const resend = useResendVerification()
  const [remaining, setRemaining] = useState(0)
  const [message, setMessage] = useState<string | null>(null)

  useEffect(() => {
    if (remaining <= 0) return
    const timer = window.setInterval(() => setRemaining((value) => Math.max(0, value - 1)), 1000)
    return () => window.clearInterval(timer)
  }, [remaining])

  if (!user || user.emailVerified) return null

  const onResend = async () => {
    setMessage(null)
    try {
      await resend.mutateAsync()
      setRemaining(COOLDOWN_SECONDS)
      setMessage('Verification email sent. Check your inbox.')
    } catch (error) {
      if (isProblemCode(error, 'Identity.EmailAlreadyVerified')) {
        setMessage('This email address is already verified.')
        return
      }
      if (isProblemCode(error, 'Identity.TooManyRequests')) {
        setRemaining(COOLDOWN_SECONDS)
        setMessage('Too many requests. Please wait a minute before trying again.')
        return
      }
      setMessage('Could not send the email. Please try again.')
    }
  }

  return (
    <div className="border-b bg-amber-500/10">
      <div className="mx-auto flex max-w-7xl flex-col gap-2 px-4 py-2 text-sm sm:flex-row sm:items-center">
        <div className="flex items-center gap-2">
          <MailWarning className="size-4 text-amber-600" />
          <span>Confirm your email address to unlock account security features.</span>
        </div>
        <div className="flex items-center gap-3 sm:ml-auto">
          {message && <span className="text-xs text-muted-foreground">{message}</span>}
          <Button
            size="sm"
            variant="outline"
            onClick={onResend}
            disabled={remaining > 0 || resend.isPending}
          >
            {remaining > 0 ? `Resend in ${remaining}s` : 'Resend email'}
          </Button>
        </div>
      </div>
    </div>
  )
}
