import { zodResolver } from '@hookform/resolvers/zod'
import { Link } from '@tanstack/react-router'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { z } from 'zod'

import { Button, buttonVariants } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { applyServerErrors, rateLimitMessage, retryAfterSeconds } from '@/lib/forms'

import { useForgotPassword } from '../hooks/use-auth'
import { useRateLimitCooldown } from '../hooks/use-rate-limit-cooldown'
import { FormField } from './form-field'

const schema = z.object({
  email: z.email('Enter a valid email'),
})

type ForgotPasswordValues = z.infer<typeof schema>

/**
 * The same message is shown for every email, so the form cannot be used to find out
 * which addresses have an account.
 */
const NEUTRAL_MESSAGE =
  'If the email exists, you will receive a reset link within a few minutes. Check your spam folder if it does not arrive.'

export function ForgotPasswordForm() {
  const forgotPassword = useForgotPassword()
  const cooldown = useRateLimitCooldown()
  const [sent, setSent] = useState(false)
  const [rateLimited, setRateLimited] = useState<string | null>(null)
  const {
    register,
    handleSubmit,
    setError,
    formState: { errors, isSubmitting },
  } = useForm<ForgotPasswordValues>({ resolver: zodResolver(schema) })

  const onSubmit = handleSubmit(async (values) => {
    setRateLimited(null)
    try {
      await forgotPassword.mutateAsync(values)
      setSent(true)
    } catch (error) {
      const seconds = retryAfterSeconds(error)
      if (seconds !== null) {
        setRateLimited(rateLimitMessage(error))
        cooldown.start(seconds)
        return
      }

      applyServerErrors(error, setError, ['email'])
    }
  })

  if (sent) {
    return (
      <Card className="w-full max-w-sm">
        <CardHeader>
          <CardTitle className="text-xl">Check your email</CardTitle>
          <CardDescription>{NEUTRAL_MESSAGE}</CardDescription>
        </CardHeader>
        <CardContent>
          <Link to="/login" className={buttonVariants({ variant: 'outline' })}>
            Back to log in
          </Link>
        </CardContent>
      </Card>
    )
  }

  return (
    <Card className="w-full max-w-sm">
      <CardHeader>
        <CardTitle className="text-xl">Forgot password</CardTitle>
        <CardDescription>We will email you a link to choose a new password.</CardDescription>
      </CardHeader>
      <CardContent>
        <form onSubmit={onSubmit} className="grid gap-4" noValidate>
          <FormField
            id="email"
            label="Email"
            type="email"
            autoComplete="email"
            error={errors.email?.message}
            {...register('email')}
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
                ? 'Sending…'
                : 'Send reset link'}
          </Button>
          <p className="text-center text-sm text-muted-foreground">
            Remembered it?{' '}
            <Link to="/login" className="text-primary hover:underline">
              Log in
            </Link>
          </p>
        </form>
      </CardContent>
    </Card>
  )
}
