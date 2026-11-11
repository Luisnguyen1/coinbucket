import { zodResolver } from '@hookform/resolvers/zod'
import { Link, useNavigate } from '@tanstack/react-router'
import type { TFunction } from 'i18next'
import { useMemo } from 'react'
import { useForm } from 'react-hook-form'
import { useTranslation } from 'react-i18next'
import { z } from 'zod'

import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { applyServerErrors } from '@/lib/forms'

import { useLogin, useRegister } from '../hooks/use-auth'
import { FormField } from './form-field'

// Basic client-side checks only; the backend Identity password policy is the source of truth
// and its validation errors are mapped back onto the fields.
const makeSchema = (t: TFunction) =>
  z
    .object({
      displayName: z
        .string()
        .trim()
        .min(2, t('auth.errors.displayNameMin'))
        .max(50, t('auth.errors.displayNameMax')),
      email: z.email(t('auth.errors.emailInvalid')),
      password: z.string().min(8, t('auth.errors.passwordMin')),
      confirmPassword: z.string(),
    })
    .refine((v) => v.password === v.confirmPassword, {
      path: ['confirmPassword'],
      message: t('auth.errors.passwordsNoMatch'),
    })

type RegisterValues = {
  displayName: string
  email: string
  password: string
  confirmPassword: string
}

export function RegisterForm() {
  const { t } = useTranslation()
  const navigate = useNavigate()
  const registerUser = useRegister()
  const login = useLogin()
  const schema = useMemo(() => makeSchema(t), [t])
  const {
    register,
    handleSubmit,
    setError,
    formState: { errors, isSubmitting },
  } = useForm<RegisterValues>({ resolver: zodResolver(schema) })

  const onSubmit = handleSubmit(async ({ displayName, email, password }) => {
    try {
      await registerUser.mutateAsync({ displayName, email, password })
      await login.mutateAsync({ email, password })
      await navigate({ to: '/' })
    } catch (error) {
      applyServerErrors(
        error,
        setError,
        ['displayName', 'email', 'password'],
        t('auth.errors.network'),
      )
    }
  })

  return (
    <Card className="w-full max-w-sm">
      <CardHeader>
        <CardTitle className="text-xl">{t('auth.register.title')}</CardTitle>
        <CardDescription>{t('auth.register.description')}</CardDescription>
      </CardHeader>
      <CardContent>
        <form onSubmit={onSubmit} className="grid gap-4" noValidate>
          <FormField
            id="displayName"
            label={t('auth.fields.displayName')}
            autoComplete="nickname"
            error={errors.displayName?.message}
            {...register('displayName')}
          />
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
            autoComplete="new-password"
            error={errors.password?.message}
            {...register('password')}
          />
          <FormField
            id="confirmPassword"
            label={t('auth.fields.confirmPassword')}
            type="password"
            autoComplete="new-password"
            error={errors.confirmPassword?.message}
            {...register('confirmPassword')}
          />
          {errors.root?.server && (
            <p role="alert" className="text-sm text-destructive">
              {errors.root.server.message}
            </p>
          )}
          <Button type="submit" disabled={isSubmitting}>
            {isSubmitting ? t('auth.register.submitting') : t('auth.register.submit')}
          </Button>
          <p className="text-center text-sm text-muted-foreground">
            {t('auth.register.hasAccount')}{' '}
            <Link to="/login" className="text-link hover:underline">
              {t('nav.login')}
            </Link>
          </p>
        </form>
      </CardContent>
    </Card>
  )
}
