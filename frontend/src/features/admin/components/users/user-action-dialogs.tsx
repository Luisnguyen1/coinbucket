import { zodResolver } from '@hookform/resolvers/zod'
import type { TFunction } from 'i18next'
import { useEffect, useMemo } from 'react'
import { useForm } from 'react-hook-form'
import { useTranslation } from 'react-i18next'
import { toast } from 'sonner'
import { z } from 'zod'

import {
  AlertDialog,
  AlertDialogAction,
  AlertDialogCancel,
  AlertDialogContent,
  AlertDialogDescription,
  AlertDialogFooter,
  AlertDialogHeader,
  AlertDialogTitle,
} from '@/components/ui/alert-dialog'
import { Button } from '@/components/ui/button'
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogTitle,
} from '@/components/ui/dialog'
import { Label } from '@/components/ui/label'
import { errorCode, type AdminUserSummary } from '@/features/admin/api/admin-api'
import {
  useForceLogoutUser,
  useFreezeUser,
  useUnfreezeUser,
} from '@/features/admin/hooks/use-admin-mutations'

/** Mirrors the API rules (Identity validators): trimmed reason of 2-500 characters. */
export const REASON_MIN = 2
export const REASON_MAX = 500

const makeSchema = (t: TFunction) =>
  z.object({
    reason: z
      .string()
      .trim()
      .min(REASON_MIN, t('admin.users.actions.reasonMin', { min: REASON_MIN }))
      .max(REASON_MAX, t('admin.users.actions.reasonMax', { max: REASON_MAX })),
  })

type ReasonValues = z.infer<ReturnType<typeof makeSchema>>

/** i18n keys for the API's stable error codes; unknown failures keep their message. */
const SERVER_ERROR_KEYS = {
  'Identity.UserNotFound': 'admin.users.errors.notFound',
  'Identity.CannotFreezeSelf': 'admin.users.errors.self',
} as const

function serverErrorKey(code: string | undefined) {
  if (code !== undefined && code in SERVER_ERROR_KEYS)
    return SERVER_ERROR_KEYS[code as keyof typeof SERVER_ERROR_KEYS]
  return undefined
}

function fallbackMessage(t: TFunction, error: unknown) {
  return t('admin.users.errors.fallback', {
    message: error instanceof Error ? error.message : '',
  })
}

/**
 * Freeze/unfreeze share one reason-dialog shape: required reason (audited), an explicit
 * consequence warning, and server errors mapped by their stable code.
 */
export function UserReasonDialog({
  user,
  mode,
  open,
  onOpenChange,
}: {
  user: AdminUserSummary
  mode: 'freeze' | 'unfreeze'
  open: boolean
  onOpenChange: (open: boolean) => void
}) {
  const { t } = useTranslation()
  const freeze = useFreezeUser()
  const unfreeze = useUnfreezeUser()
  const schema = useMemo(() => makeSchema(t), [t])

  const {
    register,
    handleSubmit,
    reset,
    setError,
    formState: { errors, isSubmitting },
  } = useForm<ReasonValues>({
    resolver: zodResolver(schema),
    defaultValues: { reason: '' },
  })

  useEffect(() => {
    if (open) reset({ reason: '' })
  }, [open, user.id, reset])

  const onSubmit = handleSubmit(async (values) => {
    try {
      if (mode === 'freeze') {
        await freeze.mutateAsync({ userId: user.id, reason: values.reason })
      } else {
        await unfreeze.mutateAsync({ userId: user.id, reason: values.reason })
      }
      onOpenChange(false)
    } catch (error) {
      const key = serverErrorKey(errorCode(error))
      setError('root.server', {
        message: key !== undefined ? t(key) : fallbackMessage(t, error),
      })
    }
  })

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent>
        <DialogTitle>
          {mode === 'freeze'
            ? t('admin.users.actions.freezeTitle')
            : t('admin.users.actions.unfreezeTitle')}
        </DialogTitle>
        <DialogDescription>
          {user.displayName} · {user.email}
        </DialogDescription>

        {mode === 'freeze' ? (
          <p role="alert" className="rounded-md bg-down/10 px-3 py-2 text-sm text-down">
            {t('admin.users.actions.freezeWarning')}
          </p>
        ) : (
          <p className="text-sm text-muted-foreground">{t('admin.users.actions.unfreezeBody')}</p>
        )}

        <form className="flex flex-col gap-4" onSubmit={onSubmit} noValidate>
          <div className="flex flex-col gap-1.5">
            <Label htmlFor="admin-user-reason">
              {t('admin.users.actions.reason')}{' '}
              <span className="font-normal text-muted-foreground">
                ({t('admin.users.actions.reasonRequiredHint')})
              </span>
            </Label>
            <textarea
              id="admin-user-reason"
              rows={3}
              className="flex w-full rounded-md border border-input bg-transparent px-3 py-2 text-sm shadow-xs transition-[color,box-shadow] outline-none placeholder:text-muted-foreground focus-visible:border-ring focus-visible:ring-[3px] focus-visible:ring-ring/50 disabled:cursor-not-allowed disabled:opacity-50 aria-invalid:border-destructive aria-invalid:ring-destructive/20"
              placeholder={t('admin.users.actions.reasonPlaceholder')}
              aria-invalid={errors.reason ? 'true' : undefined}
              {...register('reason')}
            />
            {errors.reason ? (
              <p role="alert" className="text-xs text-destructive">
                {errors.reason.message}
              </p>
            ) : null}
          </div>

          {errors.root?.server ? (
            <p role="alert" className="text-sm text-destructive">
              {errors.root.server.message}
            </p>
          ) : null}

          <DialogFooter className="sm:justify-end">
            <Button type="button" variant="ghost" onClick={() => onOpenChange(false)}>
              {t('admin.common.cancel')}
            </Button>
            <Button
              type="submit"
              variant={mode === 'freeze' ? 'destructive' : 'default'}
              disabled={isSubmitting}
            >
              {isSubmitting
                ? t('admin.users.actions.submitting')
                : mode === 'freeze'
                  ? t('admin.users.actions.freezeSubmit')
                  : t('admin.users.actions.unfreezeSubmit')}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}

/** Force logout is a plain confirm: one click revokes every session. */
export function ForceLogoutDialog({
  user,
  open,
  onOpenChange,
}: {
  user: AdminUserSummary
  open: boolean
  onOpenChange: (open: boolean) => void
}) {
  const { t } = useTranslation()
  const forceLogout = useForceLogoutUser()

  const confirm = async () => {
    try {
      await forceLogout.mutateAsync({ userId: user.id })
      onOpenChange(false)
    } catch (error) {
      const key = serverErrorKey(errorCode(error))
      toast.error(key !== undefined ? t(key) : fallbackMessage(t, error))
    }
  }

  return (
    <AlertDialog open={open} onOpenChange={onOpenChange}>
      <AlertDialogContent>
        <AlertDialogHeader>
          <AlertDialogTitle>{t('admin.users.actions.logoutTitle')}</AlertDialogTitle>
          <AlertDialogDescription>
            {t('admin.users.actions.logoutBody', { email: user.email })}
          </AlertDialogDescription>
        </AlertDialogHeader>
        <AlertDialogFooter>
          <AlertDialogCancel>{t('admin.common.cancel')}</AlertDialogCancel>
          <AlertDialogAction onClick={() => void confirm()} disabled={forceLogout.isPending}>
            {forceLogout.isPending
              ? t('admin.users.actions.submitting')
              : t('admin.users.actions.logoutConfirm')}
          </AlertDialogAction>
        </AlertDialogFooter>
      </AlertDialogContent>
    </AlertDialog>
  )
}
