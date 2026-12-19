import { useTranslation } from 'react-i18next'

import { Skeleton } from '@/components/ui/skeleton'
import { useFormat, formatDecimal } from '@/lib/format'
import { cn } from '@/lib/utils'

import { useGlobalStats } from '../hooks/use-market-queries'
import { useCountUp } from '../hooks/use-count-up'

type GlobalStatsBarProps = {
  className?: string
}

/**
 * Market-pulse strip under the home hero: one bordered surface, hairline lattice,
 * big tabular numerals that count up on first paint only (≤800ms, no layout shift;
 * later live refreshes snap — `useCountUp`). Numbers come straight from the global
 * stats query; nothing here is invented.
 */
export function GlobalStatsBar({ className }: GlobalStatsBarProps) {
  const { t } = useTranslation()
  const { data, isLoading, isError } = useGlobalStats()

  if (isLoading) {
    return (
      <div
        className={cn(
          'grid grid-cols-2 gap-px overflow-hidden rounded-lg border bg-border sm:grid-cols-3',
          className,
        )}
        aria-hidden
      >
        {Array.from({ length: 3 }, (_, i) => (
          <div key={i} className="bg-card px-2.5 py-3 md:px-5 md:py-5">
            <Skeleton className="h-3 w-16 md:w-20" />
            <Skeleton className="mt-2 h-5 w-20 md:h-7 md:w-28" />
          </div>
        ))}
      </div>
    )
  }

  if (isError || !data) return null

  return (
    <div
      className={cn(
        'grid grid-cols-2 gap-px overflow-hidden rounded-lg border bg-border sm:grid-cols-3',
        className,
      )}
    >
      <Stat
        label={t('market.stats.marketCap')}
        value={data.totalMarketCap}
        format="compactCurrency"
      />
      <Stat
        label={t('market.stats.volume24h')}
        value={data.totalVolume24h}
        format="compactCurrency"
      />
      <Stat
        label={t('market.stats.btcDominance')}
        value={data.btcDominancePct}
        format="dominance"
        className="max-sm:col-span-2"
      />
    </div>
  )
}

type StatFormat = 'compactCurrency' | 'dominance' | 'number'

function Stat({
  label,
  value,
  format,
  className,
}: {
  label: string
  value: number | null
  format: StatFormat
  className?: string
}) {
  const { compactCurrency, number } = useFormat()
  // Count-up runs once on first paint of the data; later updates snap (live-safe).
  const animated = useCountUp(value)

  let display: string
  if (animated == null) {
    display = '—'
  } else if (format === 'compactCurrency') {
    display = compactCurrency(animated)
  } else if (format === 'dominance') {
    display = `${formatDecimal(animated, 1)}%`
  } else {
    display = number(Math.round(animated))
  }

  return (
    <div className={cn('flex flex-col gap-1 bg-card px-2.5 py-3 md:gap-1.5 md:px-5 md:py-5', className)}>
      <span className="text-[11px] leading-tight text-muted-foreground md:text-xs">{label}</span>
      <span className="text-base font-semibold tracking-tight tabular-nums md:text-3xl">
        {display}
      </span>
    </div>
  )
}
