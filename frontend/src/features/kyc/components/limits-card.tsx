import Decimal from 'decimal.js'
import { AlertCircle, Gauge } from 'lucide-react'
import { useTranslation } from 'react-i18next'

import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { useMyLimits } from '@/features/kyc/hooks/use-kyc'
import type { KycLimitUsage } from '@/lib/api/types'
import { formatUsdString } from '@/lib/format'
import { localeOf } from '@/lib/i18n'
import { cn } from '@/lib/utils'

const OPERATIONS = ['Trade', 'Deposit', 'Withdrawal'] as const
const PERIODS = ['Daily', 'Monthly'] as const

/** Literal i18n keys keep `t()` typed (the label segment is not interpolated). */
const OPERATION_LABELS: Record<
  (typeof OPERATIONS)[number],
  'admin.kyc.limits.actions.trade' | 'admin.kyc.limits.actions.deposit' | 'admin.kyc.limits.actions.withdraw'
> = {
  Trade: 'admin.kyc.limits.actions.trade',
  Deposit: 'admin.kyc.limits.actions.deposit',
  Withdrawal: 'admin.kyc.limits.actions.withdraw',
}

const PERIOD_LABELS: Record<
  (typeof PERIODS)[number],
  'account.kyc.limits.daily' | 'account.kyc.limits.monthly'
> = {
  Daily: 'account.kyc.limits.daily',
  Monthly: 'account.kyc.limits.monthly',
}

/**
 * KYC-003 limits card: current tier caps, rolling usage and remaining room per operation and period.
 * Caps arrive as invariant strings; decimal.js computes the progress percentage without float drift.
 */
export function LimitsCard({ currentTier, active = false }: { currentTier: number; active?: boolean }) {
  const { t, i18n } = useTranslation()
  const locale = localeOf(i18n.language)
  const limits = useMyLimits(active)

  const byKey = new Map(
    (limits.data ?? []).map((row) => [`${row.operation}:${row.period}`, row] as const),
  )

  return (
    <Card>
      <CardHeader>
        <CardTitle className="flex items-center gap-2">
          <Gauge aria-hidden className="size-4 text-muted-foreground" />
          {t('account.kyc.limits.title')}
        </CardTitle>
        <CardDescription>{t('account.kyc.limits.description')}</CardDescription>
      </CardHeader>
      <CardContent className="flex flex-col gap-4">
        {limits.isLoading ? (
          <div className="flex flex-col gap-3">
            {Array.from({ length: 3 }, (_, index) => (
              <Skeleton key={index} className="h-12 w-full" />
            ))}
          </div>
        ) : limits.isError ? (
          <p role="alert" className="flex items-center gap-2 text-sm text-destructive">
            <AlertCircle aria-hidden className="size-4" />
            {t('account.kyc.limits.error')}
          </p>
        ) : byKey.size === 0 ? (
          <p className="text-sm text-muted-foreground">{t('account.kyc.limits.empty')}</p>
        ) : (
          <div className="grid grid-cols-[minmax(0,1fr)_minmax(0,1.5fr)_minmax(0,1.5fr)] items-center gap-x-4 gap-y-3">
            <span className="text-xs font-medium tracking-wide text-muted-foreground uppercase">
              {t('account.kyc.limits.operation')}
            </span>
            {PERIODS.map((period) => (
              <span
                key={period}
                className="text-xs font-medium tracking-wide text-muted-foreground uppercase"
              >
                {t(PERIOD_LABELS[period])}
              </span>
            ))}

            {OPERATIONS.map((operation) => (
              <LimitsRow
                key={operation}
                operation={operation}
                byKey={byKey}
                locale={locale}
                unlimitedLabel={t('account.kyc.limits.unlimited')}
              />
            ))}
          </div>
        )}

        {currentTier < 2 ? (
          <p className="text-xs text-muted-foreground">{t('account.kyc.limits.upgradeCta')}</p>
        ) : null}
      </CardContent>
    </Card>
  )
}

function LimitsRow({
  operation,
  byKey,
  locale,
  unlimitedLabel,
}: {
  operation: (typeof OPERATIONS)[number]
  byKey: Map<string, KycLimitUsage>
  locale: 'vi-VN' | 'en-US'
  unlimitedLabel: string
}) {
  const { t } = useTranslation()

  return (
    <>
      <span className="text-sm font-medium">
        {t(OPERATION_LABELS[operation])}
      </span>
      {PERIODS.map((period) => {
        const usage = byKey.get(`${operation}:${period}`)
        return (
          <LimitMeter
            key={period}
            usage={usage}
            locale={locale}
            unlimitedLabel={unlimitedLabel}
            ariaLabel={`${operation} ${period}`}
          />
        )
      })}
    </>
  )
}

function LimitMeter({
  usage,
  locale,
  unlimitedLabel,
  ariaLabel,
}: {
  usage: KycLimitUsage | undefined
  locale: 'vi-VN' | 'en-US'
  unlimitedLabel: string
  ariaLabel: string
}) {
  if (!usage) {
    return <span className="text-sm text-muted-foreground">—</span>
  }

  const max = usage.maxAmountUsd
  const unlimited = max === null
  const percent = unlimited
    ? 0
    : Math.min(100, Math.max(0, new Decimal(usage.usedAmountUsd).div(max).mul(100).toNumber()))

  return (
    <div className="flex min-w-0 flex-col gap-1.5">
      <div className="flex items-baseline justify-between gap-2 text-xs">
        <span className="font-medium tabular-nums">{formatUsdString(usage.usedAmountUsd, locale)}</span>
        <span className="truncate text-muted-foreground tabular-nums">
          {unlimited ? unlimitedLabel : formatUsdString(max, locale)}
        </span>
      </div>
      <div
        role="progressbar"
        aria-label={ariaLabel}
        aria-valuemin={0}
        aria-valuemax={100}
        aria-valuenow={unlimited ? undefined : Math.round(percent)}
        className="h-1.5 overflow-hidden rounded-full bg-muted"
      >
        <div
          className={cn('h-full rounded-full transition-[width]', percent >= 100 ? 'bg-destructive' : 'bg-primary')}
          style={{ width: `${percent}%` }}
        />
      </div>
    </div>
  )
}
