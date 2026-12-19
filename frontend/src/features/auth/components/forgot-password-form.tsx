import { zodResolver } from '@hookform/resolvers/zod'
import { Link } from '@tanstack/react-router'
import { LoaderCircle, MailCheck } from 'lucide-react'
import type { TFunction } from 'i18next'
import { useMemo, useState } from 'react'
import { useForm } from 'react-hook-form'
import { useTranslation } from 'react-i18next'
import { z } from 'zod'

import { Button, buttonVariants } from '@/components/ui/button'
import { applyServerErrors, retryAfterSeconds } from '@/lib/forms'

import { useForgotPassword } from '../hooks/use-auth'
import { useRateLimitCooldown } from '../hooks/use-rate-limit-cooldown'
import { FormField } from './form-field'

const makeSchema = (t: TFunction) =>
  z.object({
    email: z.email(t('auth.errors.emailInvalid')),
  })

type ForgotPasswordValues = z.infer<ReturnType<typeof makeSchema>>

/**
 * The same message is shown for every email, so the form cannot be used to find out
 * which addresses have an account.
 */
export function ForgotPasswordForm() {
  const { t } = useTranslation()
  const forgotPassword = useForgotPassword()
  const cooldown = useRateLimitCooldown()
  const [sent, setSent] = useState(false)
  const [rateLimited, setRateLimited] = useState<string | null>(null)
  const schema = useMemo(() => makeSchema(t), [t])
  const {
    register,
    handleSubmit,
    setError,
    formState: { errors, isSubmitting },
  } = useForm<ForgotPasswordValues>({ resolver: zodResolver(schema) })

  const onSubmit = handleSubmit(async (values) => {
    setRateLimited(null)
    try {
      await forgotPassword.mutateAsync(values)
      setSent(true)
    } catch (error) {
      const seconds = retryAfterSeconds(error)
      if (seconds !== null) {
        setRateLimited(t('auth.errors.rateLimited', { seconds }))
        cooldown.start(seconds)
        return
      }

      applyServerErrors(error, setError, ['email'])
    }
  })

  if (sent) {
    return (
      <div className="grid gap-4">
        <div className="flex items-start gap-3 rounded-lg border bg-card px-4 py-3.5">
          <MailCheck aria-hidden className="mt-0.5 size-4 shrink-0 text-up" />
          <div className="grid gap-1">
            <p className="text-sm font-medium">{t('auth.forgot.sentTitle')}</p>
            <p className="text-sm leading-relaxed text-muted-foreground">
              {t('auth.forgot.sentDescription')}
            </p>
          </div>
        </div>
        <Link to="/login" className={buttonVariants({ variant: 'outline', size: 'lg' })}>
          {t('auth.forgot.backToLogin')}
        </Link>
      </div>
    )
  }

  return (
    <form onSubmit={onSubmit} className="grid gap-5" noValidate>
      <FormField
        id="email"
        label={t('auth.fields.email')}
        type="email"
        autoComplete="email"
        error={errors.email?.message}
        {...register('email')}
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
        className="w-full"
        disabled={isSubmitting || cooldown.isCoolingDown}
      >
        {cooldown.isCoolingDown ? (
          t('auth.login.retryIn', { seconds: cooldown.seconds })
        ) : isSubmitting ? (
          <>
            <LoaderCircle aria-hidden className="size-4 animate-spin" />
            {t('auth.forgot.submitting')}
          </>
        ) : (
          t('auth.forgot.submit')
        )}
      </Button>
      <p className="text-center text-sm text-muted-foreground">
        {t('auth.forgot.remembered')}{' '}
        <Link to="/login" className="text-link font-medium hover:underline">
          {t('nav.login')}
        </Link>
      </p>
    </form>
  )
}
