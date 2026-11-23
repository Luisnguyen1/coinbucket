import { zodResolver } from '@hookform/resolvers/zod'
import { CircleCheck, CircleX } from 'lucide-react'
import type { TFunction } from 'i18next'
import { useEffect, useMemo } from 'react'
import { useForm, useWatch } from 'react-hook-form'
import { useTranslation } from 'react-i18next'
import { z } from 'zod'

import { Button } from '@/components/ui/button'
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogTitle,
} from '@/components/ui/dialog'
import { Label } from '@/components/ui/label'
import { errorCode, type KycReview } from '@/features/admin/api/admin-api'
import { useDecideKycReview } from '@/features/admin/hooks/use-admin-mutations'
import { useAdminFormat } from '@/features/admin/lib/format'
import { cn } from '@/lib/utils'

/** Frontend hardening on top of the API rules (non-empty on reject, max 1024). */
export const REJECT_REASON_MIN = 10
const REASON_MAX = 1024

const makeSchema = (t: TFunction) =>
  z
    .object({
      decision: z.enum(['approve', 'reject']),
      reason: z
        .string()
        .trim()
        .max(REASON_MAX, t('admin.kyc.decision.reasonMax', { max: REASON_MAX })),
    })
    .superRefine((values, ctx) => {
      if (values.decision === 'reject' && values.reason.length < REJECT_REASON_MIN) {
        ctx.addIssue({
          code: 'custom',
          path: ['reason'],
          message:
            values.reason.length === 0
              ? t('admin.kyc.decision.reasonRequired')
              : t('admin.kyc.decision.reasonMin', { min: REJECT_REASON_MIN }),
        })
      }
    })

type DecisionValues = z.infer<ReturnType<typeof makeSchema>>

/** i18n keys for the API's stable error codes; unknown failures keep their message. */
const SERVER_ERROR_KEYS = {
  'Kyc.CannotReviewOwnApplication': 'admin.kyc.decision.errors.own',
  'Kyc.ReviewAlreadyDecided': 'admin.kyc.decision.errors.alreadyDecided',
  'Kyc.ReviewNotFound': 'admin.kyc.decision.errors.notFound',
  'Kyc.InvalidTransition': 'admin.kyc.decision.errors.stale',
} as const

function serverErrorKey(code: string | undefined) {
  if (code !== undefined && code in SERVER_ERROR_KEYS)
    return SERVER_ERROR_KEYS[code as keyof typeof SERVER_ERROR_KEYS]
  return undefined
}

/** Approve/reject dialog for a provider-escalated KYC application. */
export function DecisionDialog({
  review,
  open,
  onOpenChange,
}: {
  review: KycReview
  open: boolean
  onOpenChange: (open: boolean) => void
}) {
  const { t } = useTranslation()
  const { shortId } = useAdminFormat()
  const decide = useDecideKycReview()
  const schema = useMemo(() => makeSchema(t), [t])

  const {
    register,
    handleSubmit,
    reset,
    setValue,
    control,
    setError,
    formState: { errors, isSubmitting },
  } = useForm<DecisionValues>({
    resolver: zodResolver(schema),
    defaultValues: { decision: 'approve', reason: '' },
  })

  useEffect(() => {
    if (open) reset({ decision: 'approve', reason: '' })
  }, [open, review.id, reset])

  const decision = useWatch({ control, name: 'decision' })

  const onSubmit = handleSubmit(async (values) => {
    try {
      await decide.mutateAsync({
        reviewId: review.id,
        decision: values.decision,
        reason: values.reason || undefined,
      })
      onOpenChange(false)
    } catch (error) {
      const key = serverErrorKey(errorCode(error))
      setError('root.server', {
        message:
          key !== undefined
            ? t(key)
            : t('admin.kyc.decision.errors.fallback', {
                message: error instanceof Error ? error.message : '',
              }),
      })
    }
  })

  const choice = (
    value: DecisionValues['decision'],
    label: string,
    activeClass: string,
    icon: 'approve' | 'reject',
  ) => {
    const Glyph = icon === 'approve' ? CircleCheck : CircleX
    return (
      <Button
        type="button"
        variant="outline"
        aria-pressed={decision === value}
        className={cn('flex-1', decision === value && activeClass)}
        onClick={() => setValue('decision', value, { shouldDirty: true })}
      >
        <Glyph aria-hidden className="size-4" />
        {label}
      </Button>
    )
  }

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent>
        <DialogTitle>{t('admin.kyc.decision.title')}</DialogTitle>
        <DialogDescription>
          {t('admin.kyc.queue.columns.user')}{' '}
          <span className="font-mono text-xs">{shortId(review.userId)}</span>
          {' · '}
          {t('admin.common.tier', { tier: review.tier })}
        </DialogDescription>

        <form className="flex flex-col gap-4" onSubmit={onSubmit} noValidate>
          <div
            className="flex items-center gap-2"
            role="group"
            aria-label={t('admin.kyc.decision.title')}
          >
            {choice(
              'approve',
              t('admin.kyc.decision.approve'),
              'border-up bg-up/10 text-up hover:text-up',
              'approve',
            )}
            {choice(
              'reject',
              t('admin.kyc.decision.reject'),
              'border-down bg-down/10 text-down hover:text-down',
              'reject',
            )}
          </div>

          <div className="flex flex-col gap-1.5">
            <Label htmlFor="kyc-decision-reason">
              {t('admin.kyc.decision.reason')}{' '}
              <span className="font-normal text-muted-foreground">
                (
                {decision === 'reject'
                  ? t('admin.kyc.decision.reasonRequiredHint')
                  : t('admin.kyc.decision.reasonOptional')}
                )
              </span>
            </Label>
            <textarea
              id="kyc-decision-reason"
              rows={3}
              className="flex w-full rounded-md border border-input bg-transparent px-3 py-2 text-sm shadow-xs transition-[color,box-shadow] outline-none placeholder:text-muted-foreground focus-visible:border-ring focus-visible:ring-[3px] focus-visible:ring-ring/50 disabled:cursor-not-allowed disabled:opacity-50 aria-invalid:border-destructive aria-invalid:ring-destructive/20"
              placeholder={t('admin.kyc.decision.reasonPlaceholder')}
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
              variant={decision === 'reject' ? 'destructive' : 'default'}
              disabled={isSubmitting}
            >
              {isSubmitting ? t('admin.kyc.decision.submitting') : t('admin.kyc.decision.submit')}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}
