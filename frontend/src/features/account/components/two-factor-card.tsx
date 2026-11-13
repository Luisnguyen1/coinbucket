import { zodResolver } from '@hookform/resolvers/zod'
import { Download, ShieldCheck, ShieldOff } from 'lucide-react'
import type { TFunction } from 'i18next'
import { useMemo, useState } from 'react'
import { useForm } from 'react-hook-form'
import { useTranslation } from 'react-i18next'
import { toast } from 'sonner'
import { z } from 'zod'

import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog'
import { FormField } from '@/features/auth/components/form-field'
import { useSetTwoFactorEnabled, useTwoFactorEnabled } from '@/features/auth/hooks/use-auth'
import { ApiError } from '@/lib/api/client'
import { applyServerErrors } from '@/lib/forms'

import { useTwoFactorDisable, useTwoFactorEnable, useTwoFactorSetup } from '../hooks/use-security'

import { CopyButton } from './copy-button'

type SetupStep = 'idle' | 'password' | 'qr' | 'verify' | 'recovery'

const makeSchema = (t: TFunction) =>
  z.object({ password: z.string().min(1, t('account.security.twoFactor.passwordRequired')) })

const makeCodeSchema = (t: TFunction) =>
  z.object({
    code: z
      .string()
      .min(6, t('account.security.twoFactor.codeInvalid'))
      .max(20, t('account.security.twoFactor.codeInvalid')),
  })

/** Two-factor management: enable (password → QR → verify → recovery codes once), disable. */
export function TwoFactorCard() {
  const { t } = useTranslation()
  const enabled = useTwoFactorEnabled() ?? false
  const setFlag = useSetTwoFactorEnabled()
  const setup = useTwoFactorSetup()
  const enable = useTwoFactorEnable()
  const disable = useTwoFactorDisable()

  const [step, setStep] = useState<SetupStep>('idle')
  const [otpauthUri, setOtpauthUri] = useState<string | null>(null)
  const [qrPng, setQrPng] = useState<string | null>(null)
  const [setupPassword, setSetupPassword] = useState('')
  const [recoveryCodes, setRecoveryCodes] = useState<string[]>([])
  const [disableOpen, setDisableOpen] = useState(false)

  const passwordSchema = useMemo(() => makeSchema(t), [t])
  const codeSchema = useMemo(() => makeCodeSchema(t), [t])
  const passwordForm = useForm<{ password: string }>({ resolver: zodResolver(passwordSchema) })
  const codeForm = useForm<{ code: string }>({ resolver: zodResolver(codeSchema) })
  const disableForm = useForm<{ password: string; code: string }>({
    resolver: zodResolver(
      z.object({
        password: z.string().min(1, t('account.security.twoFactor.passwordRequired')),
        code: z
          .string()
          .min(6, t('account.security.twoFactor.codeInvalid'))
          .max(20, t('account.security.twoFactor.codeInvalid')),
      }),
    ),
  })

  const cancelSetup = () => {
    setStep('idle')
    setOtpauthUri(null)
    setQrPng(null)
    setSetupPassword('')
    setRecoveryCodes([])
    passwordForm.reset()
    codeForm.reset()
  }

  const onPassword = passwordForm.handleSubmit(async ({ password }) => {
    try {
      const result = await setup.mutateAsync(password)
      setSetupPassword(password)
      setOtpauthUri(result.otpauthUri)
      setQrPng(result.qrCodePngBase64)
      setStep('qr')
    } catch (error) {
      // 409 = already enabled (possible when the local flag was unknown) — adopt the truth.
      if (error instanceof ApiError && error.status === 409) {
        setFlag(true)
        toast.info(t('account.security.twoFactor.alreadyEnabled'))
        cancelSetup()
        return
      }
      applyServerErrors(error, passwordForm.setError, ['password'], t('auth.errors.network'))
    }
  })

  const onVerify = codeForm.handleSubmit(async ({ code }) => {
    try {
      const result = await enable.mutateAsync({ password: setupPassword, code })
      setRecoveryCodes(result.recoveryCodes)
      setStep('recovery')
    } catch (error) {
      applyServerErrors(
        error,
        codeForm.setError,
        ['code'],
        t('account.security.twoFactor.invalidCode'),
      )
    }
  })

  const onDisable = disableForm.handleSubmit(async (values) => {
    try {
      await disable.mutateAsync(values)
      setDisableOpen(false)
      disableForm.reset()
      toast.success(t('account.security.twoFactor.disabledToast'))
    } catch (error) {
      applyServerErrors(
        error,
        disableForm.setError,
        ['password', 'code'],
        t('account.security.twoFactor.invalidCode'),
      )
    }
  })

  const downloadCodes = () => {
    const blob = new Blob([recoveryCodes.join('\n')], { type: 'text/plain' })
    const url = URL.createObjectURL(blob)
    const anchor = document.createElement('a')
    anchor.href = url
    anchor.download = 'coinbucket-recovery-codes.txt'
    document.body.append(anchor)
    anchor.click()
    anchor.remove()
    URL.revokeObjectURL(url)
  }

  return (
    <Card>
      <CardHeader>
        <CardTitle>{t('account.security.twoFactor.title')}</CardTitle>
        <CardDescription>{t('account.security.twoFactor.description')}</CardDescription>
      </CardHeader>
      <CardContent className="flex flex-col gap-4">
        <div className="flex flex-wrap items-center justify-between gap-4">
          <div className="flex items-center gap-3">
            <span
              aria-hidden
              className={
                'flex size-9 items-center justify-center rounded-lg ' +
                (enabled ? 'bg-up/10 text-up' : 'bg-primary/10 text-primary')
              }
            >
              {enabled ? <ShieldCheck className="size-4.5" /> : <ShieldOff className="size-4.5" />}
            </span>
            <div className="flex items-center gap-2">
              <span className="text-sm font-medium">{t('account.security.twoFactor.status')}</span>
              <Badge variant={enabled ? 'up' : 'warning'}>
                {enabled
                  ? t('account.security.twoFactor.enabled')
                  : t('account.security.twoFactor.disabled')}
              </Badge>
            </div>
          </div>
          {step === 'idle' &&
            (enabled ? (
              <Button variant="outline" onClick={() => setDisableOpen(true)}>
                {t('account.security.twoFactor.disableAction')}
              </Button>
            ) : (
              <Button onClick={() => setStep('password')}>
                {t('account.security.twoFactor.enableAction')}
              </Button>
            ))}
        </div>

        {step === 'password' && (
          <form onSubmit={onPassword} className="grid max-w-sm gap-4" noValidate>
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
              <Button type="submit" disabled={passwordForm.formState.isSubmitting}>
                {passwordForm.formState.isSubmitting
                  ? t('account.common.continuing')
                  : t('account.common.continue')}
              </Button>
              <Button type="button" variant="ghost" onClick={cancelSetup}>
                {t('account.common.cancel')}
              </Button>
            </div>
          </form>
        )}

        {step === 'qr' && qrPng && otpauthUri && (
          <div className="grid gap-4 sm:grid-cols-[auto_1fr] sm:items-start">
            <div className="rounded-lg border bg-white p-2">
              <img
                src={`data:image/png;base64,${qrPng}`}
                alt={t('account.security.twoFactor.qrAlt')}
                className="size-40"
              />
            </div>
            <div className="flex flex-col gap-3">
              <p className="text-sm text-muted-foreground">
                {t('account.security.twoFactor.qrHelp')}
              </p>
              <div className="grid gap-1.5">
                <span className="flex items-center gap-2 text-xs text-muted-foreground">
                  {t('account.security.twoFactor.manualUri')}
                  <CopyButton
                    size="sm"
                    variant="ghost"
                    value={otpauthUri}
                    label={t('account.security.twoFactor.manualUri')}
                  />
                </span>
                <code className="overflow-x-auto rounded-lg bg-muted p-2.5 font-mono text-xs break-all">
                  {otpauthUri}
                </code>
              </div>
              <Button onClick={() => setStep('verify')} className="w-fit">
                {t('account.common.continue')}
              </Button>
            </div>
          </div>
        )}

        {step === 'verify' && (
          <form onSubmit={onVerify} className="grid max-w-sm gap-4" noValidate>
            <FormField
              id="twofa-verify-code"
              label={t('auth.twoFactor.codeLabel')}
              type="text"
              inputMode="text"
              autoComplete="one-time-code"
              autoFocus
              error={codeForm.formState.errors.code?.message}
              {...codeForm.register('code')}
            />
            {codeForm.formState.errors.root?.server && (
              <p role="alert" className="text-sm text-destructive">
                {codeForm.formState.errors.root.server.message}
              </p>
            )}
            <div className="flex gap-2">
              <Button type="submit" disabled={codeForm.formState.isSubmitting}>
                {codeForm.formState.isSubmitting
                  ? t('account.common.verifying')
                  : t('account.security.twoFactor.verifyAction')}
              </Button>
              <Button type="button" variant="ghost" onClick={cancelSetup}>
                {t('account.common.cancel')}
              </Button>
            </div>
          </form>
        )}

        {step === 'recovery' && (
          <div className="flex flex-col gap-4">
            <Alert variant="warning">
              <Download aria-hidden />
              <AlertTitle>{t('account.security.twoFactor.recoveryTitle')}</AlertTitle>
              <AlertDescription>
                <p>{t('account.security.twoFactor.recoveryWarning')}</p>
              </AlertDescription>
            </Alert>
            <ul className="grid grid-cols-2 gap-x-6 gap-y-1.5 rounded-lg border p-4 font-mono text-sm sm:grid-cols-2">
              {recoveryCodes.map((code) => (
                <li key={code} className="tabular-nums">
                  {code}
                </li>
              ))}
            </ul>
            <div className="flex flex-wrap gap-2">
              <CopyButton
                value={recoveryCodes.join('\n')}
                label={t('account.security.twoFactor.recoveryTitle')}
              >
                {t('account.security.twoFactor.copyAllCodes')}
              </CopyButton>
              <Button variant="outline" onClick={downloadCodes}>
                <Download aria-hidden className="size-4" />
                {t('account.security.twoFactor.downloadCodes')}
              </Button>
              <Button
                onClick={() => {
                  cancelSetup()
                  toast.success(t('account.security.twoFactor.enabledToast'))
                }}
              >
                {t('account.security.twoFactor.savedCodes')}
              </Button>
            </div>
          </div>
        )}
      </CardContent>

      <Dialog open={disableOpen} onOpenChange={setDisableOpen}>
        <DialogContent>
          <DialogHeader>
            <DialogTitle>{t('account.security.twoFactor.disableTitle')}</DialogTitle>
            <DialogDescription>
              {t('account.security.twoFactor.disableDescription')}
            </DialogDescription>
          </DialogHeader>
          <form onSubmit={onDisable} className="grid gap-4" noValidate>
            <FormField
              id="twofa-disable-password"
              label={t('auth.fields.password')}
              type="password"
              autoComplete="current-password"
              error={disableForm.formState.errors.password?.message}
              {...disableForm.register('password')}
            />
            <FormField
              id="twofa-disable-code"
              label={t('auth.twoFactor.codeLabel')}
              type="text"
              autoComplete="one-time-code"
              error={disableForm.formState.errors.code?.message}
              {...disableForm.register('code')}
            />
            {disableForm.formState.errors.root?.server && (
              <p role="alert" className="text-sm text-destructive">
                {disableForm.formState.errors.root.server.message}
              </p>
            )}
            <DialogFooter>
              <Button type="button" variant="outline" onClick={() => setDisableOpen(false)}>
                {t('account.common.cancel')}
              </Button>
              <Button
                type="submit"
                variant="destructive"
                disabled={disableForm.formState.isSubmitting}
              >
                {disableForm.formState.isSubmitting
                  ? t('account.common.working')
                  : t('account.security.twoFactor.disableAction')}
              </Button>
            </DialogFooter>
          </form>
        </DialogContent>
      </Dialog>
    </Card>
  )
}
