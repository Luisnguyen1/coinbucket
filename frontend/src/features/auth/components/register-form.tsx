import { zodResolver } from '@hookform/resolvers/zod'
import { Link } from '@tanstack/react-router'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { z } from 'zod'

import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Separator } from '@/components/ui/separator'
import { applyServerErrors, rateLimitMessage, retryAfterSeconds } from '@/lib/forms'

import { useGoogleEnabled, useRegister } from '../hooks/use-auth'
import { useRateLimitCooldown } from '../hooks/use-rate-limit-cooldown'
import { CheckEmailNotice } from './check-email-notice'
import { FormField } from './form-field'
import { GoogleButton } from './google-button'

// Basic client-side checks only; the backend Identity password policy is the source of truth
// and its validation errors are mapped back onto the fields.
const schema = z
  .object({
    displayName: z.string().trim().min(2, 'At least 2 characters').max(50, 'At most 50 characters'),
    email: z.email('Enter a valid email'),
    password: z.string().min(8, 'At least 8 characters'),
    confirmPassword: z.string(),
  })
  .refine((v) => v.password === v.confirmPassword, {
    path: ['confirmPassword'],
    message: 'Passwords do not match',
  })

type RegisterValues = z.infer<typeof schema>

export function RegisterForm() {
  const registerUser = useRegister()
  const googleEnabled = useGoogleEnabled()
  const cooldown = useRateLimitCooldown()
  const [registeredEmail, setRegisteredEmail] = useState<string | null>(null)
  const [rateLimited, setRateLimited] = useState<string | null>(null)
  const {
    register,
    handleSubmit,
    setError,
    formState: { errors, isSubmitting },
  } = useForm<RegisterValues>({ resolver: zodResolver(schema) })

  const onSubmit = handleSubmit(async ({ displayName, email, password }) => {
    setRateLimited(null)
    try {
      await registerUser.mutateAsync({ displayName, email, password })
      setRegisteredEmail(email)
    } catch (error) {
      const seconds = retryAfterSeconds(error)
      if (seconds !== null) {
        setRateLimited(rateLimitMessage(error))
        cooldown.start(seconds)
        return
      }

      applyServerErrors(error, setError, ['displayName', 'email', 'password'])
    }
  })

  if (registeredEmail) {
    return <CheckEmailNotice email={registeredEmail} />
  }

  return (
    <Card className="w-full max-w-sm">
      <CardHeader>
        <CardTitle className="text-xl">Create account</CardTitle>
        <CardDescription>Track markets and build your watchlist.</CardDescription>
      </CardHeader>
      <CardContent>
        {googleEnabled && (
          <div className="mb-4 grid gap-3">
            <GoogleButton label="Sign up with Google" />
            <div className="flex items-center gap-3 text-xs text-muted-foreground">
              <Separator className="flex-1" />
              or
              <Separator className="flex-1" />
            </div>
          </div>
        )}
        <form onSubmit={onSubmit} className="grid gap-4" noValidate>
          <FormField
            id="displayName"
            label="Display name"
            autoComplete="nickname"
            error={errors.displayName?.message}
            {...register('displayName')}
          />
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
            autoComplete="new-password"
            error={errors.password?.message}
            {...register('password')}
          />
          <FormField
            id="confirmPassword"
            label="Confirm password"
            type="password"
            autoComplete="new-password"
            error={errors.confirmPassword?.message}
            {...register('confirmPassword')}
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
                ? 'Creating account…'
                : 'Create account'}
          </Button>
          <p className="text-center text-sm text-muted-foreground">
            Already registered?{' '}
            <Link to="/login" className="text-primary hover:underline">
              Log in
            </Link>
          </p>
        </form>
      </CardContent>
    </Card>
  )
}
