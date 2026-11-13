import { zodResolver } from '@hookform/resolvers/zod'
import { MailCheck } from 'lucide-react'
import type { TFunction } from 'i18next'
import { useMemo } from 'react'
import { useForm } from 'react-hook-form'
import { useTranslation } from 'react-i18next'
import { toast } from 'sonner'
import { z } from 'zod'

import { Button } from '@/components/ui/button'
import { Card, CardContent } from '@/components/ui/card'
import { FormField } from '@/features/auth/components/form-field'
import { applyServerErrors } from '@/lib/forms'

import { useSetAntiPhishingCode } from '../hooks/use-security'
import { SecurityCardHeader } from './security-card-header'

const CODE_MIN = 4
const CODE_MAX = 20

const makeSchema = (t: TFunction) =>
  z.object({
    code: z
      .string()
      .trim()
      .min(
        CODE_MIN,
        t('account.security.antiPhishing.codeLength', { min: CODE_MIN, max: CODE_MAX }),
      )
      .max(
        CODE_MAX,
        t('account.security.antiPhishing.codeLength', { min: CODE_MIN, max: CODE_MAX }),
      ),
    password: z.string().min(1, t('account.security.twoFactor.passwordRequired')),
  })

type Values = { code: string; password: string }

/**
 * Set or replace the anti-phishing code (SEC-004). There is no read endpoint — the API only
 * accepts a password-confirmed write — so the form is always "set or change", never a display.
 */
export function AntiPhishingCard() {
  const { t } = useTranslation()
  const schema = useMemo(() => makeSchema(t), [t])
  const setCode = useSetAntiPhishingCode()
  const form = useForm<Values>({ resolver: zodResolver(schema) })

  const onSubmit = form.handleSubmit(async (values) => {
    try {
      await setCode.mutateAsync({ code: values.code.trim(), password: values.password })
      form.reset()
      toast.success(t('account.security.antiPhishing.savedToast'))
    } catch (error) {
      applyServerErrors(error, form.setError, ['code', 'password'], t('auth.errors.network'))
    }
  })

  return (
    <Card>
      <SecurityCardHeader
        icon={MailCheck}
        title={t('account.security.antiPhishing.title')}
        description={t('account.security.antiPhishing.description')}
      />
      <CardContent>
        <form onSubmit={onSubmit} className="grid max-w-md gap-4" noValidate>
          <FormField
            id="anti-phishing-code"
            label={t('account.security.antiPhishing.codeLabel')}
            type="text"
            autoComplete="off"
            error={form.formState.errors.code?.message}
            {...form.register('code')}
          />
          <FormField
            id="anti-phishing-password"
            label={t('auth.fields.password')}
            type="password"
            autoComplete="current-password"
            error={form.formState.errors.password?.message}
            {...form.register('password')}
          />
          {form.formState.errors.root?.server && (
            <p role="alert" className="text-sm text-destructive">
              {form.formState.errors.root.server.message}
            </p>
          )}
          <div className="flex items-center gap-3">
            <Button type="submit" disabled={form.formState.isSubmitting}>
              <MailCheck aria-hidden className="size-4" />
              {form.formState.isSubmitting
                ? t('account.common.saving')
                : t('account.security.antiPhishing.save')}
            </Button>
            <p className="text-xs text-muted-foreground">
              {t('account.security.antiPhishing.lengthHint', { min: CODE_MIN, max: CODE_MAX })}
            </p>
          </div>
        </form>
      </CardContent>
    </Card>
  )
}
