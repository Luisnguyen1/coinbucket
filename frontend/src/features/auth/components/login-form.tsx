import { zodResolver } from '@hookform/resolvers/zod'
import { Link, useNavigate } from '@tanstack/react-router'
import { LoaderCircle } from 'lucide-react'
import type { TFunction } from 'i18next'
import { useMemo, useState } from 'react'
import { useForm } from 'react-hook-form'
import { useTranslation } from 'react-i18next'
import { toast } from 'sonner'
import { z } from 'zod'

import { Button } from '@/components/ui/button'
import { isProblemCode } from '@/lib/api/client'
import { isTwoFactorChallenge } from '@/lib/api/types'
import type { TwoFactorChallengeDto, TwoFactorLoginResponse } from '@/lib/api/types'
import { applyServerErrors, retryAfterSeconds } from '@/lib/forms'

import { useGoogleEnabled, useLogin } from '../hooks/use-auth'
import { browserSupportsWebAuthn } from '../lib/webauthn'
import { authApi } from '../api/auth-api'
import { useAuthStore } from '../store'
import { useRateLimitCooldown } from '../hooks/use-rate-limit-cooldown'
import { FormField } from './form-field'
import { GoogleButton } from './google-button'
import { TwoFactorLoginStep } from './two-factor-login-step'

// Validation messages are strings from the active language; the schema is rebuilt on switch.
const makeSchema = (t: TFunction) =>
  z.object({
    email: z.email(t('auth.errors.emailInvalid')),
    password: z.string().min(1, t('auth.errors.passwordRequired')),
  })

type LoginValues = { email: string; password: string }

export function LoginForm({ redirectTo }: { redirectTo?: string }) {
  const { t } = useTranslation()
  const navigate = useNavigate()
  const login = useLogin()
  const googleEnabled = useGoogleEnabled()
  const cooldown = useRateLimitCooldown()
  const [challenge, setChallenge] = useState<TwoFactorChallengeDto | null>(null)
  const [expiredNotice, setExpiredNotice] = useState(false)
  const [lockedOut, setLockedOut] = useState(false)
  const [rateLimited, setRateLimited] = useState<string | null>(null)
  const schema = useMemo(() => makeSchema(t), [t])
  const {
    register,
    handleSubmit,
    setError,
    getValues,
    formState: { errors, isSubmitting },
  } = useForm<LoginValues>({ resolver: zodResolver(schema) })
  const setSession = useAuthStore((s) => s.setSession)

  const onSubmit = handleSubmit(async (values) => {
    setRateLimited(null)
    setLockedOut(false)
    setExpiredNotice(false)
    try {
      const result = await login.mutateAsync(values)
      if (isTwoFactorChallenge(result)) {
        // The challenge lives in component state only — never in storage or the URL.
        setChallenge(result.challenge)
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
        setRateLimited(t('auth.errors.rateLimited', { seconds }))
        cooldown.start(seconds)
        return
      }

      applyServerErrors(error, setError, ['email', 'password'], t('auth.errors.network'))
    }
  })

  const onTwoFactorSuccess = async (result: TwoFactorLoginResponse) => {
    setChallenge(null)
    if (result.recoveryCodesLeft !== null && result.recoveryCodesLeft <= 3) {
      toast(t('auth.twoFactor.lowRecoveryCodes', { count: result.recoveryCodesLeft }), {
        action: {
          label: t('auth.twoFactor.securitySettingsLink'),
          onClick: () => void navigate({ to: '/account/security' }),
        },
      })
    }
    await navigate({ to: redirectTo ?? '/' })
  }

  if (challenge) {
    return (
      <TwoFactorLoginStep
        challenge={challenge}
        onBack={() => {
          setChallenge(null)
          setExpiredNotice(true)
        }}
        onSuccess={(result) => void onTwoFactorSuccess(result)}
      />
    )
  }

  return (
    <div className="grid gap-5">
      {expiredNotice && (
        <p role="alert" className="text-sm text-destructive">
          {t('auth.twoFactor.challengeExpired')}
        </p>
      )}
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
          autoComplete={browserSupportsWebAuthn() ? 'username webauthn' : 'email'}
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
          <Link to="/forgot-password" className="font-medium text-link hover:underline">
            {t('auth.login.forgotPassword')}
          </Link>
        </p>
        <p className="text-center text-sm text-muted-foreground">
          {t('auth.login.noAccount')}{' '}
          <Link to="/register" className="font-medium text-link hover:underline">
            {t('auth.login.createOne')}
          </Link>
        </p>
      </form>
      {browserSupportsWebAuthn() && (
        <Button
          type="button"
          size="lg"
          variant="outline"
          className="w-full"
          onClick={async () => {
            try {
              const { authenticatePasskey } = await import('../lib/webauthn')
              const email = getValues('email')
              const options = await authApi.passkeyPasswordlessOptions(email || null)
              const assertion = await authenticatePasskey(options)
              if (!assertion) return
              const result = (await authApi.passkeyPasswordlessVerify(assertion)) as TwoFactorLoginResponse
              // eslint-disable-next-line @typescript-eslint/no-explicit-any -- passkey verify response matches auth session shape
              setSession(result as any, true)
              await navigate({ to: redirectTo ?? '/' })
            } catch (error) {
              toast.error(error instanceof Error ? error.message : t('auth.errors.network'))
            }
          }}
        >
          {t('auth.login.passkeySignIn')}
        </Button>
      )}
    </div>
  )
}
