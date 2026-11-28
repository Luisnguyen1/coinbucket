import { zodResolver } from '@hookform/resolvers/zod'
import type { TFunction } from 'i18next'
import { useEffect, useMemo } from 'react'
import { useForm } from 'react-hook-form'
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
import { errorCode } from '@/features/admin/api/admin-api'
import { useAdminFormat } from '@/features/admin/lib/format'
import type { SettlementJob } from '@/lib/api/types'

import { useRetrySettlement } from '../hooks/use-admin-trading'

/** Khớp ràng buộc backend: lý do tối thiểu 10 ký tự, tối đa 1024. */
export const RETRY_REASON_MIN = 10
const REASON_MAX = 1024

const makeSchema = (t: TFunction) =>
  z.object({
    reason: z
      .string()
      .trim()
      .min(
        RETRY_REASON_MIN,
        t('admin.settlements.retryDialog.reasonMin', { min: RETRY_REASON_MIN }),
      )
      .max(REASON_MAX, t('admin.settlements.retryDialog.reasonMax', { max: REASON_MAX })),
  })

type RetryValues = z.infer<ReturnType<typeof makeSchema>>

/** Mã lỗi ổn định từ API → khóa i18n. */
const SERVER_ERROR_KEYS = {
  'Trading.TradeNotFound': 'admin.settlements.retryDialog.errors.notFound',
  'Trading.SettlementFailed': 'admin.settlements.retryDialog.errors.failed',
  'Trading.RetryReasonRequired': 'admin.settlements.retryDialog.reasonMin',
} as const

function serverErrorKey(code: string | undefined) {
  if (code !== undefined && code in SERVER_ERROR_KEYS)
    return SERVER_ERROR_KEYS[code as keyof typeof SERVER_ERROR_KEYS]
  return undefined
}

/** Hộp thoại thử lại một job quyết toán lỗi; lý do được ghi vào audit. */
export function SettlementRetryDialog({
  job,
  open,
  onOpenChange,
}: {
  job: SettlementJob
  open: boolean
  onOpenChange: (open: boolean) => void
}) {
  const { t } = useTranslation()
  const { shortId } = useAdminFormat()
  const retry = useRetrySettlement()
  const schema = useMemo(() => makeSchema(t), [t])

  const {
    register,
    handleSubmit,
    reset,
    setError,
    formState: { errors, isSubmitting },
  } = useForm<RetryValues>({
    resolver: zodResolver(schema),
    defaultValues: { reason: '' },
  })

  useEffect(() => {
    if (open) reset({ reason: '' })
  }, [open, job.tradeId, reset])

  const onSubmit = handleSubmit(async (values) => {
    try {
      await retry.mutateAsync({ tradeId: job.tradeId, reason: values.reason })
      onOpenChange(false)
    } catch (error) {
      const key = serverErrorKey(errorCode(error))
      setError('root.server', {
        message:
          key !== undefined
            ? t(key, { min: RETRY_REASON_MIN })
            : t('admin.settlements.retryDialog.errors.fallback', {
                message: error instanceof Error ? error.message : '',
              }),
      })
    }
  })

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent>
        <DialogTitle>{t('admin.settlements.retryDialog.title')}</DialogTitle>
        <DialogDescription>
          {t('admin.settlements.retryDialog.body', { id: shortId(job.tradeId) })}
        </DialogDescription>

        <form className="flex flex-col gap-4" onSubmit={onSubmit} noValidate>
          <div className="flex flex-col gap-1.5">
            <Label htmlFor="settlement-retry-reason">
              {t('admin.settlements.retryDialog.reason')}{' '}
              <span className="font-normal text-muted-foreground">
                ({t('admin.settlements.retryDialog.reasonHint', { min: RETRY_REASON_MIN })})
              </span>
            </Label>
            <textarea
              id="settlement-retry-reason"
              rows={3}
              className="flex w-full rounded-md border border-input bg-transparent px-3 py-2 text-sm shadow-xs transition-[color,box-shadow] outline-none placeholder:text-muted-foreground focus-visible:border-ring focus-visible:ring-[3px] focus-visible:ring-ring/50 disabled:cursor-not-allowed disabled:opacity-50 aria-invalid:border-destructive aria-invalid:ring-destructive/20"
              placeholder={t('admin.settlements.retryDialog.reasonPlaceholder')}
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
            <Button type="submit" disabled={isSubmitting}>
              {isSubmitting
                ? t('admin.settlements.retryDialog.submitting')
                : t('admin.settlements.retryDialog.submit')}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}
