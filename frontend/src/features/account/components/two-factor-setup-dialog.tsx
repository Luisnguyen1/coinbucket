import { useQueryClient } from '@tanstack/react-query'
import { zodResolver } from '@hookform/resolvers/zod'
import { REGEXP_ONLY_DIGITS } from 'input-otp'
import { QRCodeSVG } from 'qrcode.react'
import { useMemo, useState } from 'react'
import { useForm } from 'react-hook-form'
import { useTranslation } from 'react-i18next'
import { z } from 'zod'

import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog'
import { InputOTP, InputOTPGroup, InputOTPSlot } from '@/components/ui/input-otp'
import { FormField } from '@/features/auth/components/form-field'
import { ApiError, isProblemCode } from '@/lib/api/client'
import { applyServerErrors } from '@/lib/forms'

import { accountKeys } from '../api/account-api'
import { useTwoFactorEnable, useTwoFactorSetup } from '../hooks/use-two-factor'

import { CopyButton } from './copy-button'
import { RecoveryCodes } from './recovery-codes'

type SetupStep = 'password' | 'qr' | 'verify' | 'recovery'

/**
 * Enable 2FA wizard: password → QR/manual key → six-digit code → one-time recovery codes.
 * Secrets live only in this component's state and are wiped whenever the dialog closes.
 */
export function TwoFactorSetupDialog({
  open,
  onOpenChange,
}: {
  open: boolean
  onOpenChange: (open: boolean) => void
}) {
  const { t } = useTranslation()
  const setup = useTwoFactorSetup()
  const enable = useTwoFactorEnable()
  const queryClient = useQueryClient()

  const [step, setStep] = useState<SetupStep>('password')
  const [authenticatorUri, setAuthenticatorUri] = useState<string | null>(null)
  const [sharedKey, setSharedKey] = useState<string | null>(null)
  const [recoveryCodes, setRecoveryCodes] = useState<string[]>([])
  const [savedCodes, setSavedCodes] = useState(false)
  const [emailNotVerified, setEmailNotVerified] = useState(false)

  const passwordSchema = useMemo(
    () =>
      z.object({ password: z.string().min(1, t('account.security.twoFactor.passwordRequired')) }),
    [t],
  )
  const passwordForm = useForm<{ password: string }>({ resolver: zodResolver(passwordSchema) })
  const codeForm = useForm<{ code: string }>({ defaultValues: { code: '' } })
  const [code, setCode] = useState('')

  const forgetSecrets = () => {
    setStep('password')
    setAuthenticatorUri(null)
    setSharedKey(null)
    setRecoveryCodes([])
    setSavedCodes(false)
    setEmailNotVerified(false)
    passwordForm.reset()
    codeForm.reset({ code: '' })
    setCode('')
  }

  const handleOpenChange = (next: boolean) => {
    // The recovery step cannot be dismissed until the user confirms the codes were saved.
    if (!next && step === 'recovery' && !savedCodes) return
    if (!next) forgetSecrets()
    onOpenChange(next)
  }

  const onPassword = passwordForm.handleSubmit(async ({ password }) => {
    setEmailNotVerified(false)
    try {
      const result = await setup.mutateAsync(password)
      setAuthenticatorUri(result.authenticatorUri)
      setSharedKey(result.sharedKey)
      setStep('qr')
    } catch (error) {
      if (isProblemCode(error, 'Identity.EmailNotVerified')) {
        setEmailNotVerified(true)
        return
      }
      // 409 = already enabled; refetch so the card adopts the server truth.
      if (error instanceof ApiError && error.status === 409) {
        await queryClient.invalidateQueries({ queryKey: accountKeys.twoFactor() })
        handleOpenChange(false)
        return
      }
      applyServerErrors(error, passwordForm.setError, ['password'], t('auth.errors.network'))
    }
  })

  const onVerify = codeForm.handleSubmit(async ({ code: value }) => {
    setEmailNotVerified(false)
    if (value.length !== 6) {
      codeForm.setError('code', { message: t('account.security.twoFactor.codeInvalid') })
      return
    }

    try {
      const result = await enable.mutateAsync(value)
      setRecoveryCodes(result.recoveryCodes)
      setStep('recovery')
    } catch (error) {
      if (isProblemCode(error, 'Identity.EmailNotVerified')) {
        setEmailNotVerified(true)
        return
      }
      applyServerErrors(
        error,
        codeForm.setError,
        ['code'],
        t('account.security.twoFactor.invalidCode'),
      )
    }
  })

  return (
    <Dialog open={open} onOpenChange={handleOpenChange}>
      <DialogContent showCloseButton={step !== 'recovery'}>
        <DialogHeader>
          <DialogTitle>{t('account.security.twoFactor.title')}</DialogTitle>
          <DialogDescription>
            {step === 'password' && t('account.security.twoFactor.setupIntro')}
            {step === 'qr' && t('account.security.twoFactor.qrHelp')}
            {step === 'verify' && t('account.security.twoFactor.verifyHelp')}
            {step === 'recovery' && t('account.security.twoFactor.recoveryIntro')}
          </DialogDescription>
        </DialogHeader>

        {emailNotVerified && (
          <Alert variant="warning">
            <AlertTitle>{t('account.security.twoFactor.emailNotVerifiedTitle')}</AlertTitle>
            <AlertDescription>{t('account.security.twoFactor.emailNotVerified')}</AlertDescription>
          </Alert>
        )}

        {step === 'password' && (
          <form onSubmit={onPassword} className="grid gap-4" noValidate>
            <FormField
              id="twofa-setup-password"
              label={t('auth.fields.password')}
              type="password"
              autoComplete="current-password"
              error={passwordForm.formState.errors.password?.message}
              {...passwordForm.register('password')}
            />
            {passwordForm.formState.errors.root?.server && (
              <p role="alert" className="text-sm text-destructive">
                {passwordForm.formState.errors.root.server.message}
              </p>
            )}
            <div className="flex gap-2">
              <Button type="submit" disabled={setup.isPending}>
                {setup.isPending ? t('account.common.continuing') : t('account.common.continue')}
              </Button>
              <Button type="button" variant="ghost" onClick={() => handleOpenChange(false)}>
                {t('account.common.cancel')}
              </Button>
            </div>
          </form>
        )}

        {step === 'qr' && sharedKey && authenticatorUri && (
          <div className="grid gap-4">
            <div
              role="img"
              aria-label={t('account.security.twoFactor.qrAlt')}
              className="flex justify-center rounded-xl border bg-white p-4"
            >
              <QRCodeSVG value={authenticatorUri} size={184} marginSize={1} />
            </div>
            <div className="grid gap-1">
              <p className="text-xs font-medium text-muted-foreground">
                {t('account.security.twoFactor.manualUri')}
              </p>
              <div className="flex items-start gap-2">
                <code className="min-w-0 flex-1 rounded-md bg-muted px-2 py-1.5 text-[11px] break-all">
                  {sharedKey}
                </code>
                <CopyButton value={sharedKey} label={t('account.security.twoFactor.manualUri')} />
              </div>
            </div>
            <div className="flex gap-2">
              <Button type="button" onClick={() => setStep('verify')}>
                {t('account.common.continue')}
              </Button>
              <Button type="button" variant="ghost" onClick={() => handleOpenChange(false)}>
                {t('account.common.cancel')}
              </Button>
            </div>
          </div>
        )}

        {step === 'verify' && (
          <form onSubmit={onVerify} className="grid gap-4" noValidate>
            <div className="grid gap-2">
              <p id="twofa-verify-label" className="text-sm font-medium">
                {t('auth.twoFactor.codeLabel')}
              </p>
              <InputOTP
                value={code}
                onChange={(value) => {
                  setCode(value)
                  codeForm.setValue('code', value)
                }}
                maxLength={6}
                pattern={REGEXP_ONLY_DIGITS}
                autoComplete="one-time-code"
                aria-labelledby="twofa-verify-label"
                containerClassName="justify-center"
              >
                <InputOTPGroup>
                  {Array.from({ length: 6 }, (_, index) => (
                    <InputOTPSlot key={index} index={index} />
                  ))}
                </InputOTPGroup>
              </InputOTP>
              {codeForm.formState.errors.code?.message && (
                <p role="alert" className="text-sm text-destructive">
                  {codeForm.formState.errors.code.message}
                </p>
              )}
              {codeForm.formState.errors.root?.server && (
                <p role="alert" className="text-sm text-destructive">
                  {codeForm.formState.errors.root.server.message}
                </p>
              )}
            </div>
            <div className="flex gap-2">
              <Button type="submit" disabled={enable.isPending || code.length !== 6}>
                {enable.isPending
                  ? t('account.common.verifying')
                  : t('account.security.twoFactor.verifyAction')}
              </Button>
              <Button type="button" variant="ghost" onClick={() => handleOpenChange(false)}>
                {t('account.common.cancel')}
              </Button>
            </div>
          </form>
        )}

        {step === 'recovery' && (
          <RecoveryCodes
            codes={recoveryCodes}
            saved={savedCodes}
            onSavedChange={setSavedCodes}
            onDone={() => handleOpenChange(false)}
          />
        )}
      </DialogContent>
    </Dialog>
  )
}
