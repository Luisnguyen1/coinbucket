import { zodResolver } from '@hookform/resolvers/zod'
import { BellRing, LoaderCircle, Trash2 } from 'lucide-react'
import { useMemo, useState } from 'react'
import { useForm, useWatch } from 'react-hook-form'
import { useTranslation } from 'react-i18next'
import { toast } from 'sonner'

import { Button } from '@/components/ui/button'
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
  DialogTrigger,
} from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Skeleton } from '@/components/ui/skeleton'
import { ApiError } from '@/lib/api/client'
import { cn } from '@/lib/utils'

import type { PriceAlertKind } from '../api/types'
import {
  useCreatePriceAlert,
  useDeletePriceAlert,
  usePriceAlerts,
  alertErrorKey,
} from '../hooks/use-alerts'
import { makeAlertSchema, type AlertFormValues } from '../lib/validation'
import { AlertStatusChip, KindGlyph, TriggerNote, alertCondition } from './alert-bits'

const KINDS: PriceAlertKind[] = ['above', 'below', 'percentUp', 'percentDown']

/**
 * Bell next to the coin price: opens the create form (kind select with a per-kind
 * input — price level for above/below, percent for percentUp/percentDown) plus the
 * caller's alerts for this coin with one-click cancel.
 */
export function AlertsDialogButton({
  slug,
  symbol,
  name,
}: {
  slug: string
  symbol: string
  name: string
}) {
  const { t } = useTranslation()
  const [open, setOpen] = useState(false)

  return (
    <Dialog open={open} onOpenChange={setOpen}>
      <DialogTrigger asChild>
        <Button
          variant="ghost"
          size="icon"
          className="size-8"
          aria-label={t('market.alerts.openButton', { name })}
          aria-haspopup="dialog"
        >
          <BellRing aria-hidden className="size-4" />
        </Button>
      </DialogTrigger>
      <DialogContent className="max-w-md">
        <DialogHeader>
          <DialogTitle>{t('market.alerts.dialogTitle')}</DialogTitle>
          <DialogDescription>{t('market.alerts.dialogDescription', { name })}</DialogDescription>
        </DialogHeader>
        <AlertForm slug={slug} onCreated={() => setOpen(false)} />
        <MyCoinAlerts slug={slug} symbol={symbol} />
      </DialogContent>
    </Dialog>
  )
}

function AlertForm({ slug, onCreated }: { slug: string; onCreated: () => void }) {
  const { t } = useTranslation()
  const create = useCreatePriceAlert(onCreated)
  const schema = useMemo(() => makeAlertSchema(t), [t])
  const {
    register,
    handleSubmit,
    setValue,
    setError,
    control,
    formState: { errors, isSubmitting },
  } = useForm<AlertFormValues>({
    resolver: zodResolver(schema),
    defaultValues: { kind: 'above', value: '', percent: '' },
  })
  const kind = useWatch({ control, name: 'kind' })
  const isPriceKind = kind === 'above' || kind === 'below'

  const onSubmit = handleSubmit(async (values) => {
    try {
      await create.mutateAsync({
        slug,
        kind: values.kind,
        ...(isPriceKind ? { value: Number(values.value) } : { percent: Number(values.percent) }),
      })
      toast.success(t('market.alerts.createdToast'))
      setValue('value', '')
      setValue('percent', '')
    } catch (error) {
      const code = error instanceof ApiError ? error.problem?.code : undefined
      const key = alertErrorKey(code)
      if (key) {
        setError('root', { message: t(key) })
      } else {
        setError('root', {
          message: t('alerts.errors.Unknown', { message: (error as Error).message }),
        })
      }
    }
  })

  return (
    <form onSubmit={onSubmit} className="grid gap-3" noValidate>
      {/* Direction as a segmented control: up kinds tint green, down kinds red — never generic. */}
      <div className="grid gap-1.5">
        <Label id="alert-kind-label" className="text-[13px]">
          {t('market.alerts.kindLabel')}
        </Label>
        <div
          role="radiogroup"
          aria-labelledby="alert-kind-label"
          className="grid grid-cols-2 gap-2"
        >
          {KINDS.map((k) => {
            const active = kind === k
            const up = k === 'above' || k === 'percentUp'
            return (
              <button
                key={k}
                type="button"
                role="radio"
                aria-checked={active}
                onClick={() => setValue('kind', k, { shouldValidate: true })}
                className={cn(
                  'flex min-h-11 items-center gap-2 rounded-lg border px-3 py-2 text-left text-[13px] transition-colors',
                  'focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none',
                  active
                    ? up
                      ? 'border-up/50 bg-up/10 text-up'
                      : 'border-down/50 bg-down/10 text-down'
                    : 'border-border text-foreground hover:border-foreground/25',
                )}
              >
                <KindGlyph kind={k} className={cn(!active && 'text-muted-foreground')} />
                <span className="truncate">{t(`market.alerts.kind_${k}`)}</span>
              </button>
            )
          })}
        </div>
      </div>

      {isPriceKind ? (
        <div className="grid gap-1.5">
          <Label htmlFor="alert-value">{t('market.alerts.valueLabel')}</Label>
          <div className="relative">
            <Input
              id="alert-value"
              inputMode="decimal"
              autoComplete="off"
              placeholder={t('market.alerts.valuePlaceholder')}
              className="pr-12 tabular-nums"
              aria-invalid={errors.value ? true : undefined}
              {...register('value')}
            />
            <span
              aria-hidden
              className="pointer-events-none absolute top-1/2 right-3 -translate-y-1/2 text-xs font-medium text-muted-foreground"
            >
              USD
            </span>
          </div>
          {errors.value && (
            <p role="alert" className="text-sm text-destructive">
              {errors.value.message}
            </p>
          )}
        </div>
      ) : (
        <div className="grid gap-1.5">
          <Label htmlFor="alert-percent">{t('market.alerts.percentLabel')}</Label>
          <div className="relative">
            <Input
              id="alert-percent"
              inputMode="decimal"
              autoComplete="off"
              placeholder={t('market.alerts.percentPlaceholder')}
              className="pr-8 tabular-nums"
              aria-invalid={errors.percent ? true : undefined}
              {...register('percent')}
            />
            <span
              aria-hidden
              className="pointer-events-none absolute top-1/2 right-3 -translate-y-1/2 text-sm text-muted-foreground"
            >
              {t('market.alerts.percentSuffix')}
            </span>
          </div>
          {errors.percent && (
            <p role="alert" className="text-sm text-destructive">
              {errors.percent.message}
            </p>
          )}
        </div>
      )}

      {errors.root && (
        <p role="alert" className="text-sm text-destructive">
          {errors.root.message}
        </p>
      )}

      <Button
        type="submit"
        disabled={isSubmitting}
        className="w-full transition-transform active:scale-[0.98]"
      >
        {isSubmitting ? (
          <>
            <LoaderCircle aria-hidden className="size-4 animate-spin" />
            {t('market.alerts.submitting')}
          </>
        ) : (
          t('market.alerts.submit')
        )}
      </Button>
    </form>
  )
}

function MyCoinAlerts({ slug, symbol }: { slug: string; symbol: string }) {
  const { t } = useTranslation()
  const alerts = usePriceAlerts(undefined, true)
  const remove = useDeletePriceAlert()

  const mine = (alerts.data ?? []).filter((a) => a.slug === slug)

  return (
    <div className="grid gap-2">
      <p className="text-sm font-medium">{t('market.alerts.myAlerts', { symbol })}</p>
      {alerts.isLoading ? (
        <Skeleton className="h-14 w-full" />
      ) : mine.length === 0 ? (
        <p className="text-sm text-muted-foreground">{t('market.alerts.noAlerts')}</p>
      ) : (
        <ul className="grid max-h-64 gap-1 overflow-y-auto">
          {mine.map((alert) => (
            <li
              key={alert.id}
              className="flex items-center justify-between gap-2 rounded-lg border px-3 py-2"
            >
              <div className="flex min-w-0 flex-col gap-0.5">
                <span className="flex items-center gap-1.5 truncate text-sm">
                  <KindGlyph kind={alert.kind} />
                  {alertCondition(alert, t)}
                </span>
                <span className="flex items-center gap-2">
                  <AlertStatusChip status={alert.status} />
                  <TriggerNote alert={alert} />
                </span>
              </div>
              {alert.status === 'active' && (
                <Button
                  type="button"
                  variant="ghost"
                  size="icon"
                  className="size-11 shrink-0 text-muted-foreground hover:text-destructive"
                  aria-label={t('alerts.cancel')}
                  disabled={remove.isPending}
                  onClick={() => {
                    remove.mutate(alert.id, {
                      onSuccess: () => toast.success(t('alerts.canceledToast')),
                    })
                  }}
                >
                  <Trash2 aria-hidden className="size-4" />
                </Button>
              )}
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}
