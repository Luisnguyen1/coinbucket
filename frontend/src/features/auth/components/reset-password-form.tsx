import { zodResolver } from '@hookform/resolvers/zod'
import { useQueryClient } from '@tanstack/react-query'
import { Link, useNavigate } from '@tanstack/react-router'
import { LoaderCircle, MailWarning } from 'lucide-react'
import type { TFunction } from 'i18next'
import { useMemo, useState } from 'react'
import { useForm } from 'react-hook-form'
import { useTranslation } from 'react-i18next'
import { z } from 'zod'

import { Button, buttonVariants } from '@/components/ui/button'
import { ApiError, isProblemCode } from '@/lib/api/client'
import { applyServerErrors } from '@/lib/forms'

import { useResetPassword } from '../hooks/use-auth'
import { useAuthStore } from '../store'
import { makePasswordSchema, PASSWORD_MAX_LENGTH } from '../lib/password'
import { FormField } from './form-field'

const makeSchema = (t: TFunction) =>
  z
    .object({
      password: makePasswordSchema(t),
      confirmPassword: z.string(),
    })
    .refine((v) => v.password === v.confirmPassword, {
      path: ['confirmPassword'],
      message: t('auth.errors.passwordsNoMatch'),
    })

type ResetPasswordValues = z.infer<ReturnType<typeof makeSchema>>

export function ResetPasswordForm({ uid, token }: { uid?: string; token?: string }) {
  const { t } = useTranslation()
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const clearSession = useAuthStore((s) => s.clearSession)
  const resetPassword = useResetPassword()
  // No token in the URL (direct visit, copied link without query) = the link is unusable.
  const [linkExpired, setLinkExpired] = useState(!uid || !token)
  const schema = useMemo(() => makeSchema(t), [t])
  const {
    register,
    handleSubmit,
    setError,
    watch,
    formState: { errors, isSubmitting },
  } = useForm<ResetPasswordValues>({ resolver: zodResolver(schema) })

  const onSubmit = handleSubmit(async ({ password: newPassword }) => {
    if (!uid || !token) {
      setLinkExpired(true)
      return
    }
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
      <div className="grid gap-4">
        <div className="flex items-start gap-3 rounded-lg border bg-card px-4 py-3.5">
          <MailWarning aria-hidden className="mt-0.5 size-4 shrink-0 text-destructive" />
          <div className="grid gap-1">
            <p className="text-sm font-medium">{t('auth.reset.expiredTitle')}</p>
            <p className="text-sm leading-relaxed text-muted-foreground">
              {t('auth.reset.expiredDescription')}
            </p>
          </div>
        </div>
        <Link to="/forgot-password" className={buttonVariants({ size: 'lg' })}>
          {t('auth.reset.requestNew')}
        </Link>
      </div>
    )
  }

  const passwordLength = watch('password')?.length ?? 0

  return (
    <form onSubmit={onSubmit} className="grid gap-5" noValidate>
      <div className="grid gap-2">
        <FormField
          id="password"
          label={t('auth.reset.newPassword')}
          type="password"
          autoComplete="new-password"
          error={errors.password?.message}
          {...register('password')}
        />
        <p className="text-xs text-muted-foreground">{t('auth.fields.passwordHint')}</p>
        <div aria-hidden className="h-1 w-full overflow-hidden rounded bg-muted">
          <div
            className="h-full bg-primary transition-colors"
            style={{ width: `${Math.min(100, (passwordLength / PASSWORD_MAX_LENGTH) * 100)}%` }}
          />
        </div>
      </div>
      <FormField
        id="confirmPassword"
        label={t('auth.reset.confirmPassword')}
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
      <Button type="submit" size="lg" className="w-full" disabled={isSubmitting}>
        {isSubmitting ? (
          <>
            <LoaderCircle aria-hidden className="size-4 animate-spin" />
            {t('auth.reset.saving')}
          </>
        ) : (
          t('auth.reset.submit')
        )}
      </Button>
    </form>
  )
}
