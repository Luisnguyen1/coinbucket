import { zodResolver } from '@hookform/resolvers/zod'
import { Link } from '@tanstack/react-router'
import { LoaderCircle } from 'lucide-react'
import type { TFunction } from 'i18next'
import { useMemo, useState } from 'react'
import { useForm } from 'react-hook-form'
import { useTranslation } from 'react-i18next'
import { z } from 'zod'

import { Button } from '@/components/ui/button'
import { applyServerErrors, retryAfterSeconds } from '@/lib/forms'

import { useGoogleEnabled, useRegister } from '../hooks/use-auth'
import { makePasswordSchema } from '../lib/password'
import { useRateLimitCooldown } from '../hooks/use-rate-limit-cooldown'
import { CheckEmailNotice } from './check-email-notice'
import { FormField } from './form-field'
import { GoogleButton } from './google-button'

// Basic client-side checks only; the backend Identity password policy is the source of truth
// and its validation errors are mapped back onto the fields.
const makeSchema = (t: TFunction) =>
  z
    .object({
      displayName: z
        .string()
        .trim()
        .min(2, t('auth.errors.displayNameMin'))
        .max(50, t('auth.errors.displayNameMax')),
      email: z.email(t('auth.errors.emailInvalid')),
      password: makePasswordSchema(t),
      confirmPassword: z.string(),
    })
    .refine((v) => v.password === v.confirmPassword, {
      path: ['confirmPassword'],
      message: t('auth.errors.passwordsNoMatch'),
    })

type RegisterValues = {
  displayName: string
  email: string
  password: string
  confirmPassword: string
}

export function RegisterForm() {
  const { t } = useTranslation()
  const registerUser = useRegister()
  const googleEnabled = useGoogleEnabled()
  const cooldown = useRateLimitCooldown()
  const [registeredEmail, setRegisteredEmail] = useState<string | null>(null)
  const [rateLimited, setRateLimited] = useState<string | null>(null)
  const schema = useMemo(() => makeSchema(t), [t])
  const {
    register,
    handleSubmit,
    setError,
    watch,
    formState: { errors, isSubmitting },
  } = useForm<RegisterValues>({ resolver: zodResolver(schema) })

  const onSubmit = handleSubmit(async ({ displayName, email, password }) => {
    setRateLimited(null)
    try {
      await registerUser.mutateAsync({ displayName, email, password })
      // Registration is generic (202): the account is created and a verification email is sent.
      setRegisteredEmail(email)
    } catch (error) {
      const seconds = retryAfterSeconds(error)
      if (seconds !== null) {
        setRateLimited(t('auth.errors.rateLimited', { seconds }))
        cooldown.start(seconds)
        return
      }

      applyServerErrors(
        error,
        setError,
        ['displayName', 'email', 'password'],
        t('auth.errors.network'),
      )
    }
  })

  if (registeredEmail) {
    return <CheckEmailNotice email={registeredEmail} />
  }

  return (
    <div className="grid gap-5">
      {googleEnabled && (
        <div className="grid gap-3">
          <GoogleButton label={t('auth.register.signUpWithGoogle')} />
          <div className="flex items-center gap-3 text-xs text-muted-foreground">
            <span aria-hidden className="h-px flex-1 bg-border" />
            {t('auth.login.or')}
            <span aria-hidden className="h-px flex-1 bg-border" />
          </div>
        </div>
      )}
      <form onSubmit={onSubmit} className="grid gap-5" noValidate>
        <FormField
          id="displayName"
          label={t('auth.fields.displayName')}
          autoComplete="nickname"
          error={errors.displayName?.message}
          {...register('displayName')}
        />
        <FormField
          id="email"
          label={t('auth.fields.email')}
          type="email"
          autoComplete="email"
          error={errors.email?.message}
          {...register('email')}
        />
        <FormField
          id="password"
          label={t('auth.fields.password')}
          type="password"
          autoComplete="new-password"
          error={errors.password?.message}
          {...register('password')}
        />
        <p className="text-xs text-muted-foreground">{t('auth.fields.passwordHint')}</p>
        <div
          aria-hidden
          className="h-1 w-full overflow-hidden rounded bg-muted"
        >
          <div
            className="h-full bg-primary transition-colors"
            style={{ width: `${Math.min(100, ((watch('password')?.length ?? 0) / 128) * 100)}%` }}
          />
        </div>
        <FormField
          id="confirmPassword"
          label={t('auth.fields.confirmPassword')}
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
        <Button
          type="submit"
          size="lg"
          disabled={isSubmitting || cooldown.isCoolingDown}
          className="w-full transition-transform active:scale-[0.98]"
        >
          {cooldown.isCoolingDown ? (
            t('auth.login.retryIn', { seconds: cooldown.seconds })
          ) : isSubmitting ? (
            <>
              <LoaderCircle aria-hidden className="size-4 animate-spin" />
              {t('auth.register.submitting')}
            </>
          ) : (
            t('auth.register.submit')
          )}
        </Button>
        <p className="text-center text-sm text-muted-foreground">
          {t('auth.register.hasAccount')}{' '}
          <Link to="/login" className="text-link font-medium hover:underline">
            {t('nav.login')}
          </Link>
        </p>
      </form>
    </div>
  )
}
