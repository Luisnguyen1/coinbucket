import { createFileRoute, Link, useNavigate } from '@tanstack/react-router'
import { type ReactNode, useEffect, useState } from 'react'
import { z } from 'zod'

import { buttonVariants } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { describeExternalError } from '@/features/auth/external-errors'
import { tryRefresh } from '@/features/auth/store'

export const callbackSearchSchema = z.object({
  // Only in-app paths, mirroring the server-side check.
  returnUrl: z
    .string()
    .refine((value) => value.startsWith('/') && !value.startsWith('//'))
    .optional()
    .catch(undefined),
  error: z.string().optional().catch(undefined),
})

export const Route = createFileRoute('/auth/callback')({
  validateSearch: callbackSearchSchema,
  component: AuthCallbackPage,
})

function AuthCallbackPage() {
  const { returnUrl, error } = Route.useSearch()
  const navigate = useNavigate()
  const [failed, setFailed] = useState(false)

  useEffect(() => {
    if (error) return

    let active = true
    // The API set the refresh cookie on the redirect; this turns it into an in-memory session.
    void tryRefresh().then((token) => {
      if (!active) return
      if (token) {
        void navigate({ to: returnUrl ?? '/', replace: true })
      } else {
        setFailed(true)
      }
    })

    return () => {
      active = false
    }
  }, [error, navigate, returnUrl])

  if (error) {
    return (
      <CallbackCard title="Google sign-in failed" message={describeExternalError(error)}>
        <Link to="/login" className={buttonVariants({ size: 'sm' })}>
          Back to log in
        </Link>
      </CallbackCard>
    )
  }

  if (failed) {
    return (
      <CallbackCard
        title="Sign-in could not be completed"
        message="Your session expired before we could finish signing you in. Please log in again."
      >
        <Link to="/login" className={buttonVariants({ size: 'sm' })}>
          Back to log in
        </Link>
      </CallbackCard>
    )
  }

  return (
    <CallbackCard title="Signing you in…" message="One moment while we finish the Google sign-in.">
      <span className="text-sm text-muted-foreground" role="status">
        Loading…
      </span>
    </CallbackCard>
  )
}

function CallbackCard({
  title,
  message,
  children,
}: {
  title: string
  message: string
  children: ReactNode
}) {
  return (
    <div className="flex justify-center py-10">
      <Card className="w-full max-w-sm">
        <CardHeader>
          <CardTitle className="text-xl">{title}</CardTitle>
          <CardDescription>{message}</CardDescription>
        </CardHeader>
        <CardContent>{children}</CardContent>
      </Card>
    </div>
  )
}
