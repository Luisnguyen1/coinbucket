import { createFileRoute, Link } from '@tanstack/react-router'
import { CircleCheck, MailWarning } from 'lucide-react'
import { useEffect, useRef, useState } from 'react'
import { z } from 'zod'

import { Button, buttonVariants } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { useAuth, useResendVerification, useVerifyEmail } from '@/features/auth/hooks/use-auth'
import { ApiError } from '@/lib/api/client'

const searchSchema = z.object({
  userId: z.uuid(),
  token: z.string().min(1),
})

export const Route = createFileRoute('/verify-email')({
  validateSearch: searchSchema,
  component: VerifyEmailPage,
})

function VerifyEmailPage() {
  const { userId, token } = Route.useSearch()
  const { status } = useAuth()
  const verify = useVerifyEmail()
  const resend = useResendVerification()
  const started = useRef(false)
  const [resendMessage, setResendMessage] = useState<string | null>(null)

  useEffect(() => {
    // StrictMode mounts effects twice in development; the token must only be consumed once.
    if (started.current) return
    started.current = true
    verify.mutate({ userId, token })
    // eslint-disable-next-line react-hooks/exhaustive-deps -- run once for this link
  }, [userId, token])

  const onResend = async () => {
    setResendMessage(null)
    try {
      await resend.mutateAsync()
      setResendMessage('A new verification link is on its way.')
    } catch {
      setResendMessage('Could not send a new link. Please try again later.')
    }
  }

  return (
    <div className="flex justify-center py-10">
      <Card className="w-full max-w-md">
        {verify.isSuccess ? (
          <>
            <CardHeader>
              <CircleCheck className="size-8 text-up" />
              <CardTitle className="text-xl">Email verified</CardTitle>
              <CardDescription>
                Your email address is confirmed. You can now use every account feature.
              </CardDescription>
            </CardHeader>
            <CardContent>
              <Link to="/" className={buttonVariants()}>
                Back to markets
              </Link>
            </CardContent>
          </>
        ) : verify.isError ? (
          <>
            <CardHeader>
              <MailWarning className="size-8 text-destructive" />
              <CardTitle className="text-xl">We could not verify this link</CardTitle>
              <CardDescription>
                {verify.error instanceof ApiError && verify.error.status === 400
                  ? 'The link is invalid or has expired.'
                  : verify.error.message}
              </CardDescription>
            </CardHeader>
            <CardContent className="grid gap-3">
              {status === 'authenticated' ? (
                <>
                  <Button onClick={onResend} disabled={resend.isPending}>
                    {resend.isPending ? 'Sending…' : 'Send a new link'}
                  </Button>
                  {resendMessage && (
                    <p className="text-sm text-muted-foreground" role="status">
                      {resendMessage}
                    </p>
                  )}
                </>
              ) : (
                <p className="text-sm text-muted-foreground">
                  Log in with the same account to request a new verification email.
                </p>
              )}
              <Link to="/login" className={buttonVariants({ variant: 'outline' })}>
                Go to log in
              </Link>
            </CardContent>
          </>
        ) : (
          <>
            <CardHeader>
              <CardTitle className="text-xl">Verifying your email…</CardTitle>
              <CardDescription>This only takes a moment.</CardDescription>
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
