import { ArrowLeft, LoaderCircle, ShieldCheck } from 'lucide-react'
import { useEffect, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { REGEXP_ONLY_DIGITS } from 'input-otp'

import { Button } from '@/components/ui/button'
import { InputOTP, InputOTPGroup, InputOTPSlot } from '@/components/ui/input-otp'
import { isProblemCode } from '@/lib/api/client'
import type { TwoFactorChallengeDto, TwoFactorLoginResponse } from '@/lib/api/types'
import { authApi } from '../api/auth-api'
import { useAuthStore } from '../store'
import { browserSupportsWebAuthn, authenticatePasskey } from '../lib/webauthn'

import { useCompleteTwoFactorLogin } from '../hooks/use-auth'

import { FormField } from './form-field'

type Props = {
  challenge: TwoFactorChallengeDto
  onBack: () => void
  onSuccess: (result: TwoFactorLoginResponse) => void
}

/** Step 2 of sign-in: six-digit TOTP (auto-submits) or a one-use recovery code, with a live TTL. */
export function TwoFactorLoginStep({ challenge, onBack, onSuccess }: Props) {
  const { t } = useTranslation()
  const complete = useCompleteTwoFactorLogin()
  const setSession = useAuthStore((s) => s.setSession)
  const passkeySupported = browserSupportsWebAuthn() && challenge.methods.includes('passkey')
  const [recoveryMode, setRecoveryMode] = useState(false)
  const [code, setCode] = useState('')
  const [recoveryCode, setRecoveryCode] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [secondsLeft, setSecondsLeft] = useState(() => remainingSeconds(challenge.expiresAt))
  const expired = useRef(false)

  useEffect(() => {
    const tick = () => {
      const remaining = remainingSeconds(challenge.expiresAt)
      setSecondsLeft(remaining)
      if (remaining === 0 && !expired.current) {
        expired.current = true
        onBack()
      }
    }

    tick()
    const timer = window.setInterval(tick, 1_000)
    return () => window.clearInterval(timer)
  }, [challenge.expiresAt, onBack])

  const submit = async (payload: { code?: string; recoveryCode?: string }) => {
    setError(null)
    if (expired.current) return

    try {
      const result = await complete.mutateAsync({
        challengeToken: challenge.challengeToken,
        ticket: null,
        code: payload.code ?? null,
        recoveryCode: payload.recoveryCode ?? null,
      })
      onSuccess(result)
    } catch (cause) {
      if (isProblemCode(cause, 'Identity.InvalidTwoFactorChallenge')) {
        expired.current = true
        onBack()
        return
      }
      setError(
        isProblemCode(cause, 'Identity.InvalidTwoFactorCode')
          ? t('auth.twoFactor.invalidCode')
          : t('auth.errors.network'),
      )
    }
  }

  const pending = complete.isPending || secondsLeft === 0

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

      <p className="text-sm text-muted-foreground" aria-live="polite">
        {t('auth.twoFactor.expiresIn', { seconds: secondsLeft })}
      </p>

      {error && (
        <p role="alert" className="text-sm text-destructive">
          {error}
        </p>
      )}

      {recoveryMode ? (
        <form
          className="grid gap-4"
          noValidate
          onSubmit={(event) => {
            event.preventDefault()
            void submit({ recoveryCode: recoveryCode.trim() })
          }}
        >
          <FormField
            id="two-factor-recovery-code"
            label={t('auth.twoFactor.recoveryCodeLabel')}
            type="text"
            autoComplete="one-time-code"
            autoFocus
            value={recoveryCode}
            onChange={(event) => setRecoveryCode(event.target.value)}
          />
          <Button type="submit" size="lg" disabled={pending || recoveryCode.trim().length === 0}>
            {pending ? (
              <LoaderCircle aria-hidden className="size-4 animate-spin" />
            ) : (
              t('auth.twoFactor.submit')
            )}
          </Button>
        </form>
      ) : (
        <div className="grid gap-4">
          {passkeySupported && (
            <Button
              type="button"
              size="lg"
              variant="outline"
              disabled={pending}
              onClick={async () => {
                try {
                  const options = await authApi.passkeyLoginOptions(challenge.challengeToken)
                  const assertion = await authenticatePasskey(options)
                  if (!assertion) return
                  const result = (await authApi.passkeyLoginVerify(challenge.challengeToken, assertion)) as TwoFactorLoginResponse
                  setSession(result, true)
                  onSuccess(result)
                } catch (error) {
                  setError(error instanceof Error ? error.message : t('auth.errors.network'))
                }
              }}
            >
              {t('auth.login.passkeySignIn')}
            </Button>
          )}
          <p id="two-factor-otp-label" className="text-sm font-medium">
            {t('auth.twoFactor.codeLabel')}
          </p>
          <InputOTP
            value={code}
            onChange={setCode}
            onComplete={(value) => void submit({ code: value })}
            maxLength={6}
            pattern={REGEXP_ONLY_DIGITS}
            autoComplete="one-time-code"
            aria-labelledby="two-factor-otp-label"
            containerClassName="justify-center"
            disabled={pending}
          >
            <InputOTPGroup>
              {Array.from({ length: 6 }, (_, index) => (
                <InputOTPSlot key={index} index={index} />
              ))}
            </InputOTPGroup>
          </InputOTP>
          {code.length === 6 && (
            <Button
              type="button"
              size="lg"
              disabled={pending}
              onClick={() => void submit({ code })}
            >
              {t('auth.twoFactor.submit')}
            </Button>
          )}
        </div>
      )}

      <div className="flex flex-col items-center gap-2">
        <button
          type="button"
          className="text-sm text-muted-foreground underline transition-colors hover:text-foreground"
          onClick={() => {
            setRecoveryMode((current) => !current)
            setError(null)
          }}
        >
          {recoveryMode ? t('auth.twoFactor.useTotp') : t('auth.twoFactor.useRecoveryCode')}
        </button>
        <button
          type="button"
          className="flex cursor-pointer items-center gap-1.5 text-sm text-muted-foreground transition-colors hover:text-foreground"
          onClick={onBack}
        >
          <ArrowLeft aria-hidden className="size-3.5" />
          {t('auth.twoFactor.back')}
        </button>
      </div>
    </div>
  )
}

function remainingSeconds(expiresAt: string): number {
  const expires = Date.parse(expiresAt)
  return Number.isNaN(expires) ? 0 : Math.max(0, Math.ceil((expires - Date.now()) / 1_000))
}
