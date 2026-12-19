import { zodResolver } from '@hookform/resolvers/zod'
import type { TFunction } from 'i18next'
import { useMemo, useState } from 'react'
import { useForm } from 'react-hook-form'
import { useTranslation } from 'react-i18next'
import { z } from 'zod'

import { Button } from '@/components/ui/button'
import { isProblemCode } from '@/lib/api/client'
import { applyServerErrors } from '@/lib/forms'

import { FormField } from '@/features/auth/components/form-field'
import { makePasswordSchema, PASSWORD_MAX_LENGTH } from '@/features/auth/lib/password'

import { useChangePassword } from '../hooks/use-account'

const makeSchema = (t: TFunction) =>
  z
    .object({
      currentPassword: z.string().min(1, t('account.security.changePassword.currentRequired')),
      newPassword: makePasswordSchema(t),
      confirmPassword: z.string(),
    })
    .refine((values) => values.newPassword === values.confirmPassword, {
      path: ['confirmPassword'],
      message: t('auth.errors.passwordsNoMatch'),
    })

type ChangePasswordValues = z.infer<ReturnType<typeof makeSchema>>

export function ChangePasswordForm() {
  const { t } = useTranslation()
  const changePassword = useChangePassword()
  const [saved, setSaved] = useState(false)
  const schema = useMemo(() => makeSchema(t), [t])
  const {
    register,
    handleSubmit,
    setError,
    reset,
    watch,
    formState: { errors, isSubmitting },
  } = useForm<ChangePasswordValues>({ resolver: zodResolver(schema) })

  const onSubmit = handleSubmit(async ({ currentPassword, newPassword }) => {
    setSaved(false)
    try {
      await changePassword.mutateAsync({ currentPassword, newPassword })
      reset()
      setSaved(true)
    } catch (error) {
      if (isProblemCode(error, 'Identity.InvalidPassword')) {
        setError('currentPassword', {
          message: t('account.security.changePassword.incorrectCurrent'),
        })
        return
      }
      applyServerErrors(error, setError, ['currentPassword', 'newPassword'])
    }
  })

  return (
    <form onSubmit={onSubmit} className="grid gap-4" noValidate>
      <FormField
        id="currentPassword"
        label={t('account.security.changePassword.currentPassword')}
        type="password"
        autoComplete="current-password"
        error={errors.currentPassword?.message}
        {...register('currentPassword')}
      />
      <FormField
        id="newPassword"
        label={t('auth.reset.newPassword')}
        type="password"
        autoComplete="new-password"
        error={errors.newPassword?.message}
        {...register('newPassword')}
      />
      <p className="text-xs text-muted-foreground">{t('auth.fields.passwordHint')}</p>
      <div aria-hidden className="h-1 w-full overflow-hidden rounded bg-muted">
        <div
          className="h-full bg-primary transition-colors"
          style={{
            width: `${Math.min(100, ((watch('newPassword')?.length ?? 0) / PASSWORD_MAX_LENGTH) * 100)}%`,
          }}
        />
      </div>
      <FormField
        id="confirmPassword"
        label={t('auth.reset.confirmPassword')}
        type="password"
        autoComplete="new-password"
        error={errors.confirmPassword?.message}
        {...register('confirmPassword')}
      />
      {saved && (
        <p role="status" className="text-sm text-up">
          {t('account.security.changePassword.saved')}
        </p>
      )}
      {errors.root?.server && (
        <p role="alert" className="text-sm text-destructive">
          {errors.root.server.message}
        </p>
      )}
      <div>
        <Button type="submit" disabled={isSubmitting}>
          {isSubmitting
            ? t('account.security.changePassword.submitting')
            : t('account.security.changePassword.submit')}
        </Button>
      </div>
    </form>
  )
}
