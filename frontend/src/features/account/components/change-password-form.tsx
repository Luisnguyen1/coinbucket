import { zodResolver } from '@hookform/resolvers/zod'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { z } from 'zod'

import { Button } from '@/components/ui/button'
import { isProblemCode } from '@/lib/api/client'
import { applyServerErrors } from '@/lib/forms'

import { FormField } from '@/features/auth/components/form-field'
import { passwordHint, passwordSchema } from '@/features/auth/lib/password'

import { useChangePassword } from '../hooks/use-account'

const password = passwordSchema

const schema = z
  .object({
    currentPassword: z.string().min(1, 'Current password is required'),
    newPassword: password,
    confirmPassword: z.string(),
  })
  .refine((values) => values.newPassword === values.confirmPassword, {
    path: ['confirmPassword'],
    message: 'Passwords do not match',
  })

type ChangePasswordValues = z.infer<typeof schema>

export function ChangePasswordForm() {
  const changePassword = useChangePassword()
  const [saved, setSaved] = useState(false)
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
        setError('currentPassword', { message: 'The current password is incorrect' })
        return
      }
      applyServerErrors(error, setError, ['currentPassword', 'newPassword'])
    }
  })

  return (
    <form onSubmit={onSubmit} className="grid gap-4" noValidate>
      <FormField
        id="currentPassword"
        label="Current password"
        type="password"
        autoComplete="current-password"
        error={errors.currentPassword?.message}
        {...register('currentPassword')}
      />
      <FormField
        id="newPassword"
        label="New password"
        type="password"
        autoComplete="new-password"
        error={errors.newPassword?.message}
        {...register('newPassword')}
      />
      <p className="text-xs text-muted-foreground">{passwordHint}</p>
      <div aria-hidden className="h-1 w-full overflow-hidden rounded bg-muted">
        <div
          className="h-full bg-primary transition-colors"
          style={{ width: `${Math.min(100, ((watch('newPassword')?.length ?? 0) / 128) * 100)}%` }}
        />
      </div>
      <FormField
        id="confirmPassword"
        label="Confirm new password"
        type="password"
        autoComplete="new-password"
        error={errors.confirmPassword?.message}
        {...register('confirmPassword')}
      />
      {saved && (
        <p role="status" className="text-sm text-up">
          Password changed. All other devices have been signed out.
        </p>
      )}
      {errors.root?.server && (
        <p role="alert" className="text-sm text-destructive">
          {errors.root.server.message}
        </p>
      )}
      <div>
        <Button type="submit" disabled={isSubmitting}>
          {isSubmitting ? 'Changing…' : 'Change password'}
        </Button>
      </div>
    </form>
  )
}
