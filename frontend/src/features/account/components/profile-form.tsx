import { zodResolver } from '@hookform/resolvers/zod'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { z } from 'zod'

import { Button } from '@/components/ui/button'
import type { Profile } from '@/lib/api/types'
import { applyServerErrors } from '@/lib/forms'

import { FormField } from '@/features/auth/components/form-field'

import { useUpdateProfile } from '../hooks/use-account'

const schema = z.object({
  displayName: z
    .string()
    .trim()
    .min(1, 'Display name is required')
    .max(64, 'At most 64 characters')
    .refine(
      (value) =>
        !Array.from(value).some((char) => char.charCodeAt(0) < 32 || char.charCodeAt(0) === 127),
      {
        message: 'Display name must not contain control characters',
      },
    ),
})

type ProfileValues = z.infer<typeof schema>

export function ProfileForm({ profile }: { profile: Profile }) {
  const updateProfile = useUpdateProfile()
  const [saved, setSaved] = useState(false)
  const {
    register,
    handleSubmit,
    setError,
    formState: { errors, isSubmitting, isDirty },
  } = useForm<ProfileValues>({
    resolver: zodResolver(schema),
    defaultValues: { displayName: profile.displayName },
  })

  const onSubmit = handleSubmit(async (values) => {
    setSaved(false)
    try {
      await updateProfile.mutateAsync({ displayName: values.displayName })
      setSaved(true)
    } catch (error) {
      applyServerErrors(error, setError, ['displayName'])
    }
  })

  return (
    <form onSubmit={onSubmit} className="grid gap-4" noValidate>
      <FormField
        id="displayName"
        label="Display name"
        autoComplete="nickname"
        error={errors.displayName?.message}
        {...register('displayName', { onChange: () => setSaved(false) })}
      />
      <div className="grid gap-2">
        <p className="text-sm text-muted-foreground">
          Email: <span className="text-foreground">{profile.email}</span>
        </p>
        {saved && (
          <p role="status" className="text-sm text-up">
            Profile updated.
          </p>
        )}
        {errors.root?.server && (
          <p role="alert" className="text-sm text-destructive">
            {errors.root.server.message}
          </p>
        )}
      </div>
      <div>
        <Button type="submit" disabled={isSubmitting || !isDirty}>
          {isSubmitting ? 'Saving…' : 'Save profile'}
        </Button>
      </div>
    </form>
  )
}
