import { zodResolver } from '@hookform/resolvers/zod'
import { Link, useNavigate } from '@tanstack/react-router'
import { ArrowLeft, LoaderCircle, ShieldCheck } from 'lucide-react'
import type { TFunction } from 'i18next'
import { useMemo, useState } from 'react'
import { useForm } from 'react-hook-form'
import { useTranslation } from 'react-i18next'
import { z } from 'zod'

import { Button } from '@/components/ui/button'
import { isProblemCode } from '@/lib/api/client'
import { isTwoFactorChallenge } from '@/lib/api/types'
import { applyServerErrors, rateLimitMessage, retryAfterSeconds } from '@/lib/forms'

import { useGoogleEnabled, useLogin, useLoginTwoFactor } from '../hooks/use-auth'
import { useRateLimitCooldown } from '../hooks/use-rate-limit-cooldown'
import { FormField } from './form-field'
import { GoogleButton } from './google-button'

// Validation messages are strings from the active language; the schema is rebuilt on switch.
const makeSchema = (t: TFunction) =>
  z.object({
    email: z.email(t('auth.errors.emailInvalid')),
    password: z.string().min(1, t('auth.errors.passwordRequired')),
  })

const makeCodeSchema = (t: TFunction) =>
  z.object({
    code: z
      .string()
      .min(6, t('auth.twoFactor.codeInvalid'))
      .max(20, t('auth.twoFactor.codeInvalid')),
  })

type LoginValues = { email: string; password: string }
type CodeValues = { code: string }

export function LoginForm({ redirectTo }: { redirectTo?: string }) {
  const { t } = useTranslation()
  const navigate = useNavigate()
  const login = useLogin()
  const loginTwoFactor = useLoginTwoFactor()
  const googleEnabled = useGoogleEnabled()
  const cooldown = useRateLimitCooldown()
  const [ticket, setTicket] = useState<string | null>(null)
  const [lockedOut, setLockedOut] = useState(false)
  const [rateLimited, setRateLimited] = useState<string | null>(null)
  const schema = useMemo(() => makeSchema(t), [t])
  const codeSchema = useMemo(() => makeCodeSchema(t), [t])
  const {
    register,
    handleSubmit,
    setError,
    formState: { errors, isSubmitting },
  } = useForm<LoginValues>({ resolver: zodResolver(schema) })
  const codeForm = useForm<CodeValues>({ resolver: zodResolver(codeSchema) })

  const onSubmit = handleSubmit(async (values) => {
    setRateLimited(null)
    setLockedOut(false)
    try {
      const result = await login.mutateAsync(values)
      if (isTwoFactorChallenge(result)) {
        setTicket(result.ticket)
      } else {
        await navigate({ to: redirectTo ?? '/' })
      }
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

      applyServerErrors(error, setError, ['email', 'password'], t('auth.errors.network'))
    }
  })

  const onSubmitCode = codeForm.handleSubmit(async (values) => {
    if (!ticket) return
    try {
      await loginTwoFactor.mutateAsync({ ticket, code: values.code })
      setTicket(null)
      await navigate({ to: redirectTo ?? '/' })
    } catch (error) {
      applyServerErrors(error, codeForm.setError, ['code'], t('auth.twoFactor.invalidCode'))
    }
  })

  if (ticket) {
    return (
      <div className="grid gap-6">
        <div className="flex items-center gap-3">
          <span
            aria-hidden
            className="flex size-9 shrink-0 items-center justify-center rounded-lg bg-primary/15 text-primary"
          >
            <ShieldCheck className="size-4.5" />
          </span>
          <div>
            <h2 className="text-base font-semibold tracking-tight">{t('auth.twoFactor.title')}</h2>
            <p className="text-[13px] leading-snug text-muted-foreground">
              {t('auth.twoFactor.description')}
            </p>
          </div>
        </div>
        <form onSubmit={onSubmitCode} className="grid gap-5" noValidate>
          <FormField
            id="two-factor-code"
            label={t('auth.twoFactor.codeLabel')}
            type="text"
            inputMode="text"
            autoComplete="one-time-code"
            autoFocus
            onFocus={(event) => event.currentTarget.select()}
            className="h-11 text-center text-lg tracking-[0.35em] uppercase"
            error={codeForm.formState.errors.code?.message}
            {...codeForm.register('code')}
          />
          {codeForm.formState.errors.root?.server && (
            <p role="alert" className="text-sm text-destructive">
              {codeForm.formState.errors.root.server.message}
            </p>
          )}
          <Button
            type="submit"
            size="lg"
            disabled={codeForm.formState.isSubmitting}
            className="w-full transition-transform active:scale-[0.98]"
          >
            {codeForm.formState.isSubmitting ? (
              <>
                <LoaderCircle aria-hidden className="size-4 animate-spin" />
                {t('auth.login.submitting')}
              </>
            ) : (
              t('auth.twoFactor.submit')
            )}
          </Button>
          <button
            type="button"
            className="mx-auto flex cursor-pointer items-center gap-1.5 text-sm text-muted-foreground transition-colors hover:text-foreground focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none"
            onClick={() => setTicket(null)}
          >
            <ArrowLeft aria-hidden className="size-3.5" />
            {t('auth.twoFactor.back')}
          </button>
        </form>
      </div>
    )
  }

  return (
    <div className="grid gap-5">
      {googleEnabled && (
        <div className="grid gap-3">
          <GoogleButton returnUrl={redirectTo ?? '/'} label={t('auth.login.continueWithGoogle')} />
          <div className="flex items-center gap-3 text-xs text-muted-foreground">
            <span aria-hidden className="h-px flex-1 bg-border" />
            {t('auth.login.or')}
            <span aria-hidden className="h-px flex-1 bg-border" />
          </div>
        </div>
      )}
      <form onSubmit={onSubmit} className="grid gap-5" noValidate>
        {lockedOut && (
          <div
            role="alert"
            className="grid gap-1 rounded-md bg-destructive/10 px-3 py-2 text-sm text-destructive"
          >
            <p>{t('auth.login.lockedOut')}</p>
            <Link to="/forgot-password" className="underline">
              {t('auth.login.forgotPassword')}
            </Link>
          </div>
        )}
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
              {t('auth.login.submitting')}
            </>
          ) : (
            t('auth.login.submit')
          )}
        </Button>
        <p className="text-center text-sm text-muted-foreground">
          <Link to="/forgot-password" className="text-link font-medium hover:underline">
            {t('auth.login.forgotPassword')}
          </Link>
        </p>
        <p className="text-center text-sm text-muted-foreground">
          {t('auth.login.noAccount')}{' '}
          <Link to="/register" className="text-link font-medium hover:underline">
            {t('auth.login.createOne')}
          </Link>
        </p>
      </form>
    </div>
  )
}
