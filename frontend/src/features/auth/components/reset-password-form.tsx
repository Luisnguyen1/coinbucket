import { zodResolver } from '@hookform/resolvers/zod'
import { useQueryClient } from '@tanstack/react-query'
import { Link, useNavigate } from '@tanstack/react-router'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { z } from 'zod'

import { Button, buttonVariants } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { ApiError, isProblemCode } from '@/lib/api/client'
import { applyServerErrors } from '@/lib/forms'

import { useResetPassword } from '../hooks/use-auth'
import { useAuthStore } from '../store'
import { FormField } from './form-field'
import { passwordHint, passwordSchema } from '../lib/password'

const password = passwordSchema

const schema = z
  .object({
    password,
    confirmPassword: z.string(),
  })
  .refine((v) => v.password === v.confirmPassword, {
    path: ['confirmPassword'],
    message: 'Passwords do not match',
  })

type ResetPasswordValues = z.infer<typeof schema>

export function ResetPasswordForm({ uid, token }: { uid: string; token: string }) {
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const clearSession = useAuthStore((s) => s.clearSession)
  const resetPassword = useResetPassword()
  const [linkExpired, setLinkExpired] = useState(false)
  const {
    register,
    handleSubmit,
    setError,
    watch,
    formState: { errors, isSubmitting },
  } = useForm<ResetPasswordValues>({ resolver: zodResolver(schema) })

  const onSubmit = handleSubmit(async ({ password: newPassword }) => {
    setLinkExpired(false)
    try {
      await resetPassword.mutateAsync({ userId: uid, token, newPassword })
      // The reset revoked every session, including this browser's.
      clearSession()
      queryClient.removeQueries({ queryKey: ['market', 'watchlist'] })
      await navigate({ to: '/login', search: { reset: 1 } })
    } catch (error) {
      if (isProblemCode(error, 'Identity.InvalidResetToken')) {
        setLinkExpired(true)
        return
      }

      if (error instanceof ApiError && error.fieldErrors.newPassword) {
        setError('password', { message: error.fieldErrors.newPassword.join(' ') })
        return
      }

      applyServerErrors(error, setError, ['password', 'confirmPassword'])
    }
  })

  if (linkExpired) {
    return (
      <Card className="w-full max-w-sm">
        <CardHeader>
          <CardTitle className="text-xl">This link is no longer valid</CardTitle>
          <CardDescription>
            The link has expired or has already been used. Request a new one to reset your password.
          </CardDescription>
        </CardHeader>
        <CardContent>
          <Link to="/forgot-password" className={buttonVariants()}>
            Request a new link
          </Link>
        </CardContent>
      </Card>
    )
  }

  return (
    <Card className="w-full max-w-sm">
      <CardHeader>
        <CardTitle className="text-xl">Choose a new password</CardTitle>
        <CardDescription>
          Use at least 8 characters with a digit, a lowercase and an uppercase letter.
        </CardDescription>
      </CardHeader>
      <CardContent>
        <form onSubmit={onSubmit} className="grid gap-4" noValidate>
          <FormField
            id="password"
            label="New password"
            type="password"
            autoComplete="new-password"
            error={errors.password?.message}
            {...register('password')}
          />
          <p className="text-xs text-muted-foreground">{passwordHint}</p>
          <div aria-hidden className="h-1 w-full overflow-hidden rounded bg-muted">
            <div
              className="h-full bg-primary transition-all"
              style={{ width: `${Math.min(100, ((watch('password')?.length ?? 0) / 128) * 100)}%` }}
            />
          </div>
          <FormField
            id="confirmPassword"
            label="Confirm new password"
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
          <Button type="submit" disabled={isSubmitting}>
            {isSubmitting ? 'Saving…' : 'Set new password'}
          </Button>
        </form>
      </CardContent>
    </Card>
  )
}
