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
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { errorCode } from '@/features/admin/api/admin-api'
import type { AdminPair } from '@/lib/api/types'

import { useCreatePair, useUpdatePair } from '../hooks/use-admin-trading'

const DECIMAL = /^\d+(\.\d+)?$/
const ASSET = /^[A-Za-z0-9]+$/

type PairValues = {
  symbol: string
  baseAsset: string
  quoteAsset: string
  tickSize: string
  stepSize: string
  minNotional: string
  bandPercent: string
}

const required = (t: TFunction, field: string) => t('admin.pairs.form.required', { field })

const positiveDecimal = (t: TFunction, field: string) =>
  z
    .string()
    .trim()
    .min(1, required(t, field))
    .refine((value) => DECIMAL.test(value) && Number(value) > 0, {
      message: t('admin.pairs.form.positive', { field }),
    })

const nonNegativeDecimal = (t: TFunction, field: string) =>
  z
    .string()
    .trim()
    .min(1, required(t, field))
    .refine((value) => DECIMAL.test(value) && Number(value) >= 0, {
      message: t('admin.pairs.form.nonNegative', { field }),
    })

/**
 * Schema dùng chung cho cả tạo và sửa; ở chế độ sửa, symbol/asset bị ẩn và bỏ qua kiểm tra.
 * Nhờ vậy một kiểu `PairValues` duy nhất, không phải ép kiểu union của hai schema.
 */
const makeSchema = (t: TFunction, mode: 'create' | 'edit') => {
  const schema = z.object({
    symbol: z.string().trim(),
    baseAsset: z.string().trim(),
    quoteAsset: z.string().trim(),
    tickSize: positiveDecimal(t, t('admin.pairs.form.tickSize')),
    stepSize: positiveDecimal(t, t('admin.pairs.form.stepSize')),
    minNotional: nonNegativeDecimal(t, t('admin.pairs.form.minNotional')),
    bandPercent: z
      .string()
      .trim()
      .refine(
        (value) =>
          value === '' || (DECIMAL.test(value) && Number(value) > 0 && Number(value) <= 100),
        { message: t('admin.pairs.form.band') },
      ),
  })

  if (mode === 'edit') return schema

  return schema
    .refine((values) => values.symbol.length > 0, {
      message: required(t, t('admin.pairs.form.symbol')),
      path: ['symbol'],
    })
    .refine((values) => ASSET.test(values.symbol), {
      message: t('admin.pairs.form.symbolPattern'),
      path: ['symbol'],
    })
    .refine((values) => values.baseAsset.length > 0, {
      message: required(t, t('admin.pairs.form.baseAsset')),
      path: ['baseAsset'],
    })
    .refine((values) => ASSET.test(values.baseAsset), {
      message: t('admin.pairs.form.assetPattern', { field: t('admin.pairs.form.baseAsset') }),
      path: ['baseAsset'],
    })
    .refine((values) => values.quoteAsset.length > 0, {
      message: required(t, t('admin.pairs.form.quoteAsset')),
      path: ['quoteAsset'],
    })
    .refine((values) => ASSET.test(values.quoteAsset), {
      message: t('admin.pairs.form.assetPattern', { field: t('admin.pairs.form.quoteAsset') }),
      path: ['quoteAsset'],
    })
    .refine((values) => values.baseAsset.toUpperCase() !== values.quoteAsset.toUpperCase(), {
      message: t('admin.pairs.form.sameAssets'),
      path: ['quoteAsset'],
    })
}

/** Mã lỗi ổn định từ API → khóa i18n. */
const SERVER_ERROR_KEYS = {
  'Trading.DuplicatePair': 'admin.pairs.form.errors.duplicate',
  'Trading.PairNotFound': 'admin.pairs.form.errors.notFound',
} as const

function serverErrorKey(code: string | undefined) {
  if (code !== undefined && code in SERVER_ERROR_KEYS)
    return SERVER_ERROR_KEYS[code as keyof typeof SERVER_ERROR_KEYS]
  return undefined
}

const EMPTY: PairValues = {
  symbol: '',
  baseAsset: '',
  quoteAsset: '',
  tickSize: '',
  stepSize: '',
  minNotional: '',
  bandPercent: '',
}

/**
 * ADX-001: hộp thoại tạo/sửa cặp. Tạo cặp gửi cả symbol + hai asset; sửa cặp chỉ gửi bộ lọc
 * vì symbol/asset là khóa nhận diện và không đổi được.
 */
export function PairFormDialog({
  pair,
  open,
  onOpenChange,
}: {
  pair?: AdminPair
  open: boolean
  onOpenChange: (open: boolean) => void
}) {
  const { t } = useTranslation()
  const mode = pair ? 'edit' : 'create'
  const create = useCreatePair()
  const update = useUpdatePair()
  const schema = useMemo(() => makeSchema(t, mode), [t, mode])

  const {
    register,
    handleSubmit,
    reset,
    setError,
    formState: { errors, isSubmitting },
  } = useForm<PairValues>({
    resolver: zodResolver(schema),
    defaultValues: EMPTY,
  })

  // Mỗi lần mở lại nạp đúng dữ liệu của cặp đang chọn (hoặc form trống khi tạo mới).
  useEffect(() => {
    if (!open) return
    reset(
      pair
        ? {
            ...EMPTY,
            tickSize: pair.tickSize,
            stepSize: pair.stepSize,
            minNotional: pair.minNotional,
            bandPercent: pair.bandPercent,
          }
        : EMPTY,
    )
  }, [open, pair, reset])

  const onSubmit = handleSubmit(async (values) => {
    try {
      if (pair) {
        await update.mutateAsync({
          symbol: pair.symbol,
          values: {
            tickSize: values.tickSize,
            stepSize: values.stepSize,
            minNotional: values.minNotional,
            bandPercent: values.bandPercent || null,
            status: null,
          },
        })
      } else {
        await create.mutateAsync({
          symbol: values.symbol.toUpperCase(),
          baseAsset: values.baseAsset.toUpperCase(),
          quoteAsset: values.quoteAsset.toUpperCase(),
          tickSize: values.tickSize,
          stepSize: values.stepSize,
          minNotional: values.minNotional,
          bandPercent: values.bandPercent || null,
        })
      }
      onOpenChange(false)
    } catch (error) {
      const key = serverErrorKey(errorCode(error))
      setError('root.server', {
        message:
          key !== undefined
            ? t(key)
            : t('admin.pairs.form.errors.fallback', {
                message: error instanceof Error ? error.message : '',
              }),
      })
    }
  })

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent>
        <DialogTitle>
          {pair
            ? t('admin.pairs.form.editTitle', { symbol: pair.symbol })
            : t('admin.pairs.form.createTitle')}
        </DialogTitle>
        <DialogDescription>
          {pair ? t('admin.pairs.form.editBody') : t('admin.pairs.form.createBody')}
        </DialogDescription>

        <form className="flex flex-col gap-4" onSubmit={onSubmit} noValidate>
          {!pair ? (
            <div className="grid gap-3 sm:grid-cols-3">
              <Field
                id="pair-symbol"
                label={t('admin.pairs.form.symbol')}
                error={errors.symbol?.message}
              >
                <Input
                  id="pair-symbol"
                  placeholder="BTCUSDT"
                  aria-invalid={errors.symbol ? 'true' : undefined}
                  {...register('symbol')}
                />
              </Field>
              <Field
                id="pair-base"
                label={t('admin.pairs.form.baseAsset')}
                error={errors.baseAsset?.message}
              >
                <Input
                  id="pair-base"
                  placeholder="BTC"
                  aria-invalid={errors.baseAsset ? 'true' : undefined}
                  {...register('baseAsset')}
                />
              </Field>
              <Field
                id="pair-quote"
                label={t('admin.pairs.form.quoteAsset')}
                error={errors.quoteAsset?.message}
              >
                <Input
                  id="pair-quote"
                  placeholder="USDT"
                  aria-invalid={errors.quoteAsset ? 'true' : undefined}
                  {...register('quoteAsset')}
                />
              </Field>
            </div>
          ) : null}

          <div className="grid gap-3 sm:grid-cols-2">
            <Field
              id="pair-tick"
              label={t('admin.pairs.form.tickSize')}
              hint={t('admin.pairs.form.tickSizeHint')}
              error={errors.tickSize?.message}
            >
              <Input
                id="pair-tick"
                inputMode="decimal"
                placeholder="0.01"
                aria-invalid={errors.tickSize ? 'true' : undefined}
                {...register('tickSize')}
              />
            </Field>
            <Field
              id="pair-step"
              label={t('admin.pairs.form.stepSize')}
              hint={t('admin.pairs.form.stepSizeHint')}
              error={errors.stepSize?.message}
            >
              <Input
                id="pair-step"
                inputMode="decimal"
                placeholder="0.00001"
                aria-invalid={errors.stepSize ? 'true' : undefined}
                {...register('stepSize')}
              />
            </Field>
            <Field
              id="pair-min-notional"
              label={t('admin.pairs.form.minNotional')}
              hint={t('admin.pairs.form.minNotionalHint')}
              error={errors.minNotional?.message}
            >
              <Input
                id="pair-min-notional"
                inputMode="decimal"
                placeholder="5"
                aria-invalid={errors.minNotional ? 'true' : undefined}
                {...register('minNotional')}
              />
            </Field>
            <Field
              id="pair-band"
              label={t('admin.pairs.form.bandPercent')}
              hint={t('admin.pairs.form.bandPercentHint')}
              error={errors.bandPercent?.message}
            >
              <Input
                id="pair-band"
                inputMode="decimal"
                placeholder="10"
                aria-invalid={errors.bandPercent ? 'true' : undefined}
                {...register('bandPercent')}
              />
            </Field>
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
                ? t('admin.pairs.form.saving')
                : pair
                  ? t('admin.pairs.form.save')
                  : t('admin.pairs.form.create')}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}

function Field({
  id,
  label,
  hint,
  error,
  children,
}: {
  id: string
  label: string
  hint?: string
  error?: string
  children: React.ReactNode
}) {
  return (
    <div className="flex flex-col gap-1.5">
      <Label htmlFor={id}>{label}</Label>
      {children}
      {error ? (
        <p role="alert" className="text-xs text-destructive">
          {error}
        </p>
      ) : hint ? (
        <p className="text-xs text-muted-foreground">{hint}</p>
      ) : null}
    </div>
  )
}
