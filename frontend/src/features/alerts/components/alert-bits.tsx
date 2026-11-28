import type { TFunction } from 'i18next'
import {
  ArrowDown,
  ArrowUp,
  BellRing,
  CircleCheck,
  CircleOff,
  TrendingDown,
  TrendingUp,
} from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'

import { Badge } from '@/components/ui/badge'
import { useFormat } from '@/lib/format'
import { cn } from '@/lib/utils'

import type { PriceAlert, PriceAlertKind } from '../api/types'

/**
 * Local coin glyph: real brand art from /coins/<slug>.svg with a letter-monogram
 * fallback if the asset is missing — every coin carries its brand.
 */
export function CoinBadge({
  slug,
  symbol,
  className,
}: {
  slug: string
  symbol: string
  className?: string
}) {
  const [failed, setFailed] = useState(false)

  if (failed) {
    return (
      <span
        aria-hidden
        className={cn(
          'inline-flex size-7 shrink-0 items-center justify-center rounded-full bg-muted text-[9px] font-semibold text-muted-foreground',
          className,
        )}
      >
        {symbol.slice(0, 3).toUpperCase()}
      </span>
    )
  }

  return (
    <img
      src={`/coins/${slug}.svg`}
      alt=""
      loading="lazy"
      onError={() => setFailed(true)}
      className={cn('size-7 shrink-0 rounded-full', className)}
    />
  )
}

/** Direction glyph for an alert kind: up-green / red-down, never generic success color. */
export function KindGlyph({
  kind,
  className,
}: {
  kind: PriceAlertKind | string
  className?: string
}) {
  const glyph =
    kind === 'above'
      ? ArrowUp
      : kind === 'below'
        ? ArrowDown
        : kind === 'percentUp'
          ? TrendingUp
          : TrendingDown
  const Glyph = glyph
  return (
    <Glyph
      aria-hidden
      className={cn(
        'size-3.5 shrink-0',
        kind === 'above' || kind === 'percentUp' ? 'text-up' : 'text-down',
        className,
      )}
    />
  )
}

/** Status chip: active = brand amber + bell, triggered = up-green + check, canceled = muted + off. */
export function AlertStatusChip({ status }: { status: string }) {
  const { t } = useTranslation()
  const key =
    status === 'active' || status === 'triggered' || status === 'canceled' ? status : 'active'
  const Glyph = key === 'active' ? BellRing : key === 'triggered' ? CircleCheck : CircleOff
  return (
    <Badge
      variant="secondary"
      className={cn(
        'normal-case',
        key === 'active' && 'border border-primary/40 text-primary',
        key === 'triggered' && 'border border-up/40 text-up',
        key === 'canceled' && 'text-muted-foreground',
      )}
    >
      <Glyph aria-hidden className="size-3" />
      {t(`alerts.status_${key}`)}
    </Badge>
  )
}

/**
 * Human sentence for an alert's condition, e.g. "Giá đạt trên 65,000" / "Tăng 10% so với lúc tạo".
 * Price thresholds are USD levels; percents are plain numbers.
 */
export function alertCondition(alert: PriceAlert, t: TFunction): string {
  if (alert.kind === 'above' || alert.kind === 'below') {
    return t(`alerts.kindDesc_${alert.kind}`, { value: plainNumber(alert.value) })
  }
  return t(`alerts.kindDesc_percent${alert.kind === 'percentUp' ? 'Up' : 'Down'}`, {
    percent: plainNumber(alert.percent ?? 0),
  })
}

/** The trigger line under a triggered alert ("at $64,980.12" — display-currency aware). */
export function TriggerNote({ alert }: { alert: PriceAlert }) {
  const { t } = useTranslation()
  const fmt = useFormat()
  if (alert.status !== 'triggered' || alert.triggerPrice == null) return null
  return (
    <span className="text-xs text-muted-foreground tabular-nums">
      {t('alerts.triggerPrice', { price: fmt.price(alert.triggerPrice) })}
    </span>
  )
}

/** Grouped plain number (no currency symbol) for thresholds and percents. */
function plainNumber(value: number): string {
  return new Intl.NumberFormat('en-US', { maximumFractionDigits: 8 }).format(value)
}
