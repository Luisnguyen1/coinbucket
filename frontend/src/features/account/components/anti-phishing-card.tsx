import { zodResolver } from '@hookform/resolvers/zod'
import { MailCheck, ShieldOff } from 'lucide-react'
import type { TFunction } from 'i18next'
import { useMemo, useState } from 'react'
import { useForm } from 'react-hook-form'
import { useTranslation } from 'react-i18next'
import { toast } from 'sonner'
import { z } from 'zod'

import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent } from '@/components/ui/card'
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
  DialogTrigger,
} from '@/components/ui/dialog'
import { FormField } from '@/features/auth/components/form-field'
import { ApiError } from '@/lib/api/client'
import { applyServerErrors } from '@/lib/forms'

import {
  useRemoveAntiPhishingCode,
  useSecuritySummary,
  useSetAntiPhishingCodeV2,
} from '../hooks/use-security-settings'
import { SecurityCardHeader } from './security-card-header'

const CODE_MIN = 4
const CODE_MAX = 20
const CODE_RE = /^[A-Za-z0-9_-]{4,20}$/

const makeSetSchema = (t: TFunction) =>
  z.object({
    code: z
      .string()
      .trim()
      .min(CODE_MIN, t('account.security.antiPhishing.codeLength', { min: CODE_MIN, max: CODE_MAX }))
      .max(CODE_MAX, t('account.security.antiPhishing.codeLength', { min: CODE_MIN, max: CODE_MAX }))
      .regex(CODE_RE, t('account.security.antiPhishing.codeFormat')),
    password: z.string().min(1, t('account.security.twoFactor.passwordRequired')),
    twoFactorCode: z.string().optional(),
  })

const makeRemoveSchema = (t: TFunction) =>
  z.object({
    password: z.string().min(1, t('account.security.twoFactor.passwordRequired')),
    twoFactorCode: z.string().optional(),
  })

type SetValues = { code: string; password: string; twoFactorCode?: string }
type RemoveValues = { password: string; twoFactorCode?: string }

function mapApiError(error: unknown, setError: (name: 'password' | 'twoFactorCode' | 'root.server', err: { message: string }) => void, t: TFunction) {
  if (error instanceof ApiError) {
    if (error.problem?.code === 'Identity.InvalidPassword') {
      setError('password', { message: t('account.security.antiPhishing.invalidPassword') })
      return
    }
    if (error.problem?.code === 'Identity.InvalidTwoFactorCode') {
      setError('twoFactorCode', { message: t('account.security.antiPhishing.invalidTwoFactorCode') })
      return
    }
  }
  setError('root.server', { message: error instanceof Error ? error.message : t('auth.errors.network') })
}

export function AntiPhishingCard() {
  const { t } = useTranslation()
  const summary = useSecuritySummary()
  const setCode = useSetAntiPhishingCodeV2()
  const removeCode = useRemoveAntiPhishingCode()
  const [setOpen, setSetOpen] = useState(false)
  const [removeOpen, setRemoveOpen] = useState(false)

  const setSchema = useMemo(() => makeSetSchema(t), [t])
  const removeSchema = useMemo(() => makeRemoveSchema(t), [t])
  const setForm = useForm<SetValues>({ resolver: zodResolver(setSchema) })
  const removeForm = useForm<RemoveValues>({ resolver: zodResolver(removeSchema) })

  const twoFactorEnabled = summary.data?.twoFactorEnabled ?? false

  const onSet = setForm.handleSubmit(async (values) => {
    try {
      await setCode.mutateAsync({
        code: values.code.trim(),
        password: values.password,
        twoFactorCode: values.twoFactorCode?.trim() || undefined,
      })
      setForm.reset()
      setSetOpen(false)
      toast.success(t('account.security.antiPhishing.savedToast'))
    } catch (error) {
      mapApiError(error, (name, err) => setForm.setError(name as never, err), t)
      applyServerErrors(error, setForm.setError, ['code', 'password'], t('auth.errors.network'))
    }
  })

  const onRemove = removeForm.handleSubmit(async (values) => {
    try {
      await removeCode.mutateAsync({
        password: values.password,
        twoFactorCode: values.twoFactorCode?.trim() || undefined,
      })
      removeForm.reset()
      setRemoveOpen(false)
      toast.success(t('account.security.antiPhishing.removedToast'))
    } catch (error) {
      mapApiError(error, (name, err) => removeForm.setError(name as never, err), t)
      applyServerErrors(error, removeForm.setError, ['password'], t('auth.errors.network'))
    }
  })

  return (
    <Card>
      <SecurityCardHeader
        icon={MailCheck}
        title={t('account.security.antiPhishing.title')}
        description={t('account.security.antiPhishing.description')}
      />
      <CardContent className="flex flex-col gap-4">
        <div className="flex flex-wrap items-center gap-2 text-sm">
          <span className="text-muted-foreground">{t('account.security.antiPhishing.statusLabel')}</span>
          {summary.data?.antiPhishingCodeSet ? (
            <>
              <Badge variant="secondary">{t('account.security.antiPhishing.set')}</Badge>
              <span className="font-mono">{summary.data.antiPhishingCodeMasked ?? '****'}</span>
            </>
          ) : (
            <Badge variant="outline">{t('account.security.antiPhishing.notSet')}</Badge>
          )}
        </div>

        <div className="flex flex-wrap gap-2">
          <Dialog open={setOpen} onOpenChange={setSetOpen}>
            <DialogTrigger asChild>
              <Button variant="outline">
                <MailCheck aria-hidden className="size-4" />
                {summary.data?.antiPhishingCodeSet
                  ? t('account.security.antiPhishing.change')
                  : t('account.security.antiPhishing.save')}
              </Button>
            </DialogTrigger>
            <DialogContent>
              <DialogHeader>
                <DialogTitle>{t('account.security.antiPhishing.dialogTitle')}</DialogTitle>
                <DialogDescription>{t('account.security.antiPhishing.dialogDescription')}</DialogDescription>
              </DialogHeader>
              <form onSubmit={onSet} className="grid gap-4" noValidate>
                <FormField
                  id="anti-phishing-code"
                  label={t('account.security.antiPhishing.codeLabel')}
                  type="text"
                  autoComplete="off"
                  error={setForm.formState.errors.code?.message}
                  {...setForm.register('code')}
                />
                <FormField
                  id="anti-phishing-password"
                  label={t('auth.fields.password')}
                  type="password"
                  autoComplete="current-password"
                  error={setForm.formState.errors.password?.message}
                  {...setForm.register('password')}
                />
                {twoFactorEnabled ? (
                  <FormField
                    id="anti-phishing-2fa"
                    label={t('account.security.antiPhishing.twoFactorCode')}
                    type="text"
                    autoComplete="one-time-code"
                    error={setForm.formState.errors.twoFactorCode?.message}
                    {...setForm.register('twoFactorCode')}
                  />
                ) : null}
                {setForm.formState.errors.root?.server ? (
                  <p role="alert" className="text-sm text-destructive">{setForm.formState.errors.root.server.message}</p>
                ) : null}
                <DialogFooter>
                  <Button type="submit" disabled={setForm.formState.isSubmitting}>
                    {setForm.formState.isSubmitting ? t('account.common.saving') : t('account.security.antiPhishing.save')}
                  </Button>
                </DialogFooter>
              </form>
            </DialogContent>
          </Dialog>

          {summary.data?.antiPhishingCodeSet ? (
            <Dialog open={removeOpen} onOpenChange={setRemoveOpen}>
              <DialogTrigger asChild>
                <Button variant="ghost" className="text-destructive hover:text-destructive">
                  <ShieldOff aria-hidden className="size-4" />
                  {t('account.security.antiPhishing.remove')}
                </Button>
              </DialogTrigger>
              <DialogContent>
                <DialogHeader>
                  <DialogTitle>{t('account.security.antiPhishing.removeTitle')}</DialogTitle>
                  <DialogDescription>{t('account.security.antiPhishing.removeDescription')}</DialogDescription>
                </DialogHeader>
                <form onSubmit={onRemove} className="grid gap-4" noValidate>
                  <FormField
                    id="anti-phishing-remove-password"
                    label={t('auth.fields.password')}
                    type="password"
                    autoComplete="current-password"
                    error={removeForm.formState.errors.password?.message}
                    {...removeForm.register('password')}
                  />
                  {twoFactorEnabled ? (
                    <FormField
                      id="anti-phishing-remove-2fa"
                      label={t('account.security.antiPhishing.twoFactorCode')}
                      type="text"
                      autoComplete="one-time-code"
                      error={removeForm.formState.errors.twoFactorCode?.message}
                      {...removeForm.register('twoFactorCode')}
                    />
                  ) : null}
                  {removeForm.formState.errors.root?.server ? (
                    <p role="alert" className="text-sm text-destructive">{removeForm.formState.errors.root.server.message}</p>
                  ) : null}
                  <DialogFooter>
                    <Button type="submit" variant="destructive" disabled={removeForm.formState.isSubmitting}>
                      {removeForm.formState.isSubmitting ? t('account.common.working') : t('account.security.antiPhishing.remove')}
                    </Button>
                  </DialogFooter>
                </form>
              </DialogContent>
            </Dialog>
          ) : null}
        </div>
      </CardContent>
    </Card>
  )
}
