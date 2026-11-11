import { zodResolver } from '@hookform/resolvers/zod'
import { Link, useNavigate } from '@tanstack/react-router'
import type { TFunction } from 'i18next'
import { useMemo, useState } from 'react'
import { useForm } from 'react-hook-form'
import { useTranslation } from 'react-i18next'
import { z } from 'zod'

import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { isTwoFactorChallenge } from '@/lib/api/types'
import { applyServerErrors } from '@/lib/forms'

import { useLogin, useLoginTwoFactor } from '../hooks/use-auth'
import { FormField } from './form-field'

// Validation messages are strings from the active language; the schema is rebuilt on switch.
const makeSchema = (t: TFunction) =>
  z.object({
    email: z.email(t('auth.errors.emailInvalid')),
    password: z.string().min(1, t('auth.errors.passwordRequired')),
  })

const makeCodeSchema = (t: TFunction) =>
  z.object({
    code: z.string().min(6, t('auth.twoFactor.codeInvalid')).max(20, t('auth.twoFactor.codeInvalid')),
  })

type LoginValues = { email: string; password: string }
type CodeValues = { code: string }

export function LoginForm({ redirectTo }: { redirectTo?: string }) {
  const { t } = useTranslation()
  const navigate = useNavigate()
  const login = useLogin()
  const loginTwoFactor = useLoginTwoFactor()
  const [ticket, setTicket] = useState<string | null>(null)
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
    try {
      const result = await login.mutateAsync(values)
      if (isTwoFactorChallenge(result)) {
        setTicket(result.ticket)
      } else {
        await navigate({ to: redirectTo ?? '/' })
      }
    } catch (error) {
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
      applyServerErrors(
        error,
        codeForm.setError,
        ['code'],
        t('auth.twoFactor.invalidCode'),
      )
    }
  })

  if (ticket) {
    return (
      <Card className="w-full max-w-sm">
        <CardHeader>
          <CardTitle className="text-xl">{t('auth.twoFactor.title')}</CardTitle>
          <CardDescription>{t('auth.twoFactor.description')}</CardDescription>
        </CardHeader>
        <CardContent>
          <form onSubmit={onSubmitCode} className="grid gap-4" noValidate>
            <FormField
              id="two-factor-code"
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
            <Button type="submit" disabled={codeForm.formState.isSubmitting}>
              {codeForm.formState.isSubmitting
                ? t('auth.login.submitting')
                : t('auth.twoFactor.submit')}
            </Button>
            <button
              type="button"
              className="text-sm text-muted-foreground hover:text-foreground"
              onClick={() => setTicket(null)}
            >
              {t('auth.twoFactor.back')}
            </button>
          </form>
        </CardContent>
      </Card>
    )
  }

  return (
    <Card className="w-full max-w-sm">
      <CardHeader>
        <CardTitle className="text-xl">{t('auth.login.title')}</CardTitle>
        <CardDescription>{t('auth.login.description')}</CardDescription>
      </CardHeader>
      <CardContent>
        <form onSubmit={onSubmit} className="grid gap-4" noValidate>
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
          <Button type="submit" disabled={isSubmitting}>
            {isSubmitting ? t('auth.login.submitting') : t('auth.login.submit')}
          </Button>
          <p className="text-center text-sm text-muted-foreground">
            {t('auth.login.noAccount')}{' '}
            <Link to="/register" className="text-link hover:underline">
              {t('auth.login.createOne')}
            </Link>
          </p>
        </form>
      </CardContent>
    </Card>
  )
}
