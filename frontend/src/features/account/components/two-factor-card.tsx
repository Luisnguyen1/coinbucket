import { zodResolver } from '@hookform/resolvers/zod'
import { AlertTriangle, ShieldCheck, ShieldOff } from 'lucide-react'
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
import { useTwoFactorEnabled } from '@/features/auth/hooks/use-auth'
import { isProblemCode } from '@/lib/api/client'
import { applyServerErrors } from '@/lib/forms'

import {
  useRegenerateRecoveryCodes,
  useTwoFactorDisable,
  useTwoFactorStatus,
} from '../hooks/use-two-factor'

import { RecoveryCodes } from './recovery-codes'
import { TwoFactorSetupDialog } from './two-factor-setup-dialog'

const makeCredentialSchema = (t: TFunction) =>
  z.object({
    password: z.string().min(1, t('account.security.twoFactor.passwordRequired')),
    code: z.string().min(6, t('account.security.twoFactor.codeInvalid')),
  })

type Credentials = { password: string; code: string }

/** Two-factor status, one-time setup wizard, recovery-code rotation and disable action. */
export function TwoFactorCard() {
  const { t } = useTranslation()
  const flag = useTwoFactorEnabled() ?? false
  const { data: status, error: statusError } = useTwoFactorStatus()
  const enabled = status?.enabled ?? flag
  const remaining = status?.recoveryCodesLeft ?? 0

  const disable = useTwoFactorDisable()
  const regenerate = useRegenerateRecoveryCodes()

  const [setupOpen, setSetupOpen] = useState(false)
  const [disableOpen, setDisableOpen] = useState(false)
  const [regenerateOpen, setRegenerateOpen] = useState(false)
  const [newCodes, setNewCodes] = useState<string[]>([])
  const [newCodesSaved, setNewCodesSaved] = useState(false)

  const schema = useMemo(() => makeCredentialSchema(t), [t])
  const disableForm = useForm<Credentials>({ resolver: zodResolver(schema) })
  const regenerateForm = useForm<Credentials>({ resolver: zodResolver(schema) })

  const closeDisable = () => {
    setDisableOpen(false)
    disableForm.reset()
  }

  const closeRegenerate = () => {
    if (newCodes.length > 0 && !newCodesSaved) return
    setRegenerateOpen(false)
    setNewCodes([])
    setNewCodesSaved(false)
    regenerateForm.reset()
  }

  const onDisable = disableForm.handleSubmit(async (values) => {
    try {
      await disable.mutateAsync(values)
      closeDisable()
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

  const onRegenerate = regenerateForm.handleSubmit(async (values) => {
    try {
      const result = await regenerate.mutateAsync(values)
      setNewCodes(result.recoveryCodes)
      regenerateForm.reset()
    } catch (error) {
      applyServerErrors(
        error,
        regenerateForm.setError,
        ['password', 'code'],
        t('account.security.twoFactor.invalidCode'),
      )
    }
  })

  const emailNotVerified = isProblemCode(statusError, 'Identity.EmailNotVerified')

  return (
    <Card>
      <CardHeader>
        <CardTitle>{t('account.security.twoFactor.title')}</CardTitle>
        <CardDescription>{t('account.security.twoFactor.description')}</CardDescription>
      </CardHeader>
      <CardContent className="flex flex-col gap-4">
        {emailNotVerified && (
          <Alert variant="warning">
            <AlertTitle>{t('account.security.twoFactor.emailNotVerifiedTitle')}</AlertTitle>
            <AlertDescription>{t('account.security.twoFactor.emailNotVerified')}</AlertDescription>
          </Alert>
        )}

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
          {enabled ? (
            <div className="flex flex-wrap gap-2">
              <Button variant="outline" onClick={() => setRegenerateOpen(true)}>
                {t('account.security.twoFactor.regenerateAction')}
              </Button>
              <Button variant="outline" onClick={() => setDisableOpen(true)}>
                {t('account.security.twoFactor.disableAction')}
              </Button>
            </div>
          ) : (
            <Button onClick={() => setSetupOpen(true)}>
              {t('account.security.twoFactor.enableAction')}
            </Button>
          )}
        </div>

        {enabled && status && (
          <p className="text-sm text-muted-foreground">
            {t('account.security.twoFactor.recoveryCodesLeft', { count: remaining })}
          </p>
        )}
        {enabled && status && remaining <= 3 && (
          <Alert variant="warning">
            <AlertTriangle aria-hidden />
            <AlertTitle>{t('account.security.twoFactor.lowCodesTitle')}</AlertTitle>
            <AlertDescription>{t('account.security.twoFactor.lowCodes')}</AlertDescription>
          </Alert>
        )}

        <TwoFactorSetupDialog open={setupOpen} onOpenChange={setSetupOpen} />

        <Dialog
          open={disableOpen}
          onOpenChange={(next) => {
            if (next) setDisableOpen(true)
            else closeDisable()
          }}
        >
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
                label={t('account.security.twoFactor.codeOrRecoveryLabel')}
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
                <Button type="button" variant="outline" onClick={closeDisable}>
                  {t('account.common.cancel')}
                </Button>
                <Button type="submit" variant="destructive" disabled={disable.isPending}>
                  {disable.isPending
                    ? t('account.common.working')
                    : t('account.security.twoFactor.disableAction')}
                </Button>
              </DialogFooter>
            </form>
          </DialogContent>
        </Dialog>

        <Dialog
          open={regenerateOpen}
          onOpenChange={(next) => {
            if (next) setRegenerateOpen(true)
            else closeRegenerate()
          }}
        >
          <DialogContent>
            <DialogHeader>
              <DialogTitle>{t('account.security.twoFactor.regenerateTitle')}</DialogTitle>
              <DialogDescription>
                {t('account.security.twoFactor.regenerateDescription')}
              </DialogDescription>
            </DialogHeader>
            {newCodes.length === 0 ? (
              <form onSubmit={onRegenerate} className="grid gap-4" noValidate>
                <FormField
                  id="twofa-regenerate-password"
                  label={t('auth.fields.password')}
                  type="password"
                  autoComplete="current-password"
                  error={regenerateForm.formState.errors.password?.message}
                  {...regenerateForm.register('password')}
                />
                <FormField
                  id="twofa-regenerate-code"
                  label={t('account.security.twoFactor.codeOrRecoveryLabel')}
                  type="text"
                  autoComplete="one-time-code"
                  error={regenerateForm.formState.errors.code?.message}
                  {...regenerateForm.register('code')}
                />
                {regenerateForm.formState.errors.root?.server && (
                  <p role="alert" className="text-sm text-destructive">
                    {regenerateForm.formState.errors.root.server.message}
                  </p>
                )}
                <DialogFooter>
                  <Button type="button" variant="outline" onClick={closeRegenerate}>
                    {t('account.common.cancel')}
                  </Button>
                  <Button type="submit" disabled={regenerate.isPending}>
                    {regenerate.isPending
                      ? t('account.common.working')
                      : t('account.common.continue')}
                  </Button>
                </DialogFooter>
              </form>
            ) : (
              <RecoveryCodes
                codes={newCodes}
                saved={newCodesSaved}
                onSavedChange={setNewCodesSaved}
                onDone={closeRegenerate}
              />
            )}
          </DialogContent>
        </Dialog>
      </CardContent>
    </Card>
  )
}
