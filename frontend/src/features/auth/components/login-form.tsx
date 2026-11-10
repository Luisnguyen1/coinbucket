import { zodResolver } from '@hookform/resolvers/zod'
import { Link, useNavigate } from '@tanstack/react-router'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { z } from 'zod'

import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Separator } from '@/components/ui/separator'
import { isProblemCode } from '@/lib/api/client'
import { applyServerErrors, rateLimitMessage, retryAfterSeconds } from '@/lib/forms'

import { useGoogleEnabled, useLogin } from '../hooks/use-auth'
import { useRateLimitCooldown } from '../hooks/use-rate-limit-cooldown'
import { FormField } from './form-field'
import { GoogleButton } from './google-button'

const schema = z.object({
  email: z.email('Enter a valid email'),
  password: z.string().min(1, 'Password is required'),
})

type LoginValues = z.infer<typeof schema>

const LOCKOUT_MINUTES = 15

export function LoginForm({ redirectTo }: { redirectTo?: string }) {
  const navigate = useNavigate()
  const login = useLogin()
  const googleEnabled = useGoogleEnabled()
  const cooldown = useRateLimitCooldown()
  const [lockedOut, setLockedOut] = useState(false)
  const [rateLimited, setRateLimited] = useState<string | null>(null)
  const {
    register,
    handleSubmit,
    setError,
    formState: { errors, isSubmitting },
  } = useForm<LoginValues>({ resolver: zodResolver(schema) })

  const onSubmit = handleSubmit(async (values) => {
    setRateLimited(null)
    setLockedOut(false)
    try {
      await login.mutateAsync(values)
      await navigate({ to: redirectTo ?? '/' })
    } catch (error) {
      if (isProblemCode(error, 'Identity.LockedOut')) {
        setLockedOut(true)
        return
      }

      const seconds = retryAfterSeconds(error)
      if (seconds !== null) {
        setRateLimited(rateLimitMessage(error))
        cooldown.start(seconds)
        return
      }

      applyServerErrors(error, setError, ['email', 'password'])
    }
  })

  return (
    <Card className="w-full max-w-sm">
      <CardHeader>
        <CardTitle className="text-xl">Log in</CardTitle>
        <CardDescription>Welcome back to CoinBucket.</CardDescription>
      </CardHeader>
      <CardContent>
        {googleEnabled && (
          <div className="mb-4 grid gap-3">
            <GoogleButton returnUrl={redirectTo ?? '/'} />
            <div className="flex items-center gap-3 text-xs text-muted-foreground">
              <Separator className="flex-1" />
              or
              <Separator className="flex-1" />
            </div>
          </div>
        )}
        <form onSubmit={onSubmit} className="grid gap-4" noValidate>
          {lockedOut && (
            <div
              role="alert"
              className="grid gap-1 rounded-md bg-destructive/10 px-3 py-2 text-sm text-destructive"
            >
              <p>
                This account is temporarily locked after too many failed attempts. It unlocks in{' '}
                {LOCKOUT_MINUTES} minutes.
              </p>
              <Link to="/forgot-password" className="underline">
                Forgot password?
              </Link>
            </div>
          )}
          <FormField
            id="email"
            label="Email"
            type="email"
            autoComplete="email"
            error={errors.email?.message}
            {...register('email')}
          />
          <FormField
            id="password"
            label="Password"
            type="password"
            autoComplete="current-password"
            error={errors.password?.message}
            {...register('password')}
          />
          {errors.root?.server && (
            <p role="alert" className="text-sm text-destructive">
              {errors.root.server.message}
            </p>
          )}
          {rateLimited && (
            <p role="alert" className="text-sm text-destructive">
              {rateLimited}
            </p>
          )}
          <Button type="submit" disabled={isSubmitting || cooldown.isCoolingDown}>
            {cooldown.isCoolingDown
              ? `Try again in ${cooldown.seconds}s`
              : isSubmitting
                ? 'Logging in…'
                : 'Log in'}
          </Button>
          <p className="text-center text-sm text-muted-foreground">
            <Link to="/forgot-password" className="text-primary hover:underline">
              Forgot password?
            </Link>
          </p>
          <p className="text-center text-sm text-muted-foreground">
            No account?{' '}
            <Link to="/register" className="text-primary hover:underline">
              Create one
            </Link>
          </p>
        </form>
      </CardContent>
    </Card>
  )
}
