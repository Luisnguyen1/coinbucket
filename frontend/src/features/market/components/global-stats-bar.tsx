import { useTranslation } from 'react-i18next'

import { Skeleton } from '@/components/ui/skeleton'
import { useFormat } from '@/lib/format'

import { useGlobalStats } from '../hooks/use-market-queries'

function Stat({ label, value }: { label: string; value: string }) {
  return (
    <div className="flex flex-col gap-1 rounded-lg border bg-card px-4 py-3">
      <span className="text-xs text-muted-foreground">{label}</span>
      <span className="text-lg font-semibold tabular-nums">{value}</span>
    </div>
  )
}

export function GlobalStatsBar() {
  const { t } = useTranslation()
  const { compactCurrency, number } = useFormat()
  const { data, isLoading, isError } = useGlobalStats()

  if (isLoading) {
    return (
      <div className="grid grid-cols-2 gap-3 md:grid-cols-4">
        {Array.from({ length: 4 }, (_, i) => (
          <Skeleton key={i} className="h-[70px]" />
        ))}
      </div>
    )
  }

  if (isError || !data) return null

  return (
    <div className="grid grid-cols-2 gap-3 md:grid-cols-4">
      <Stat label={t('market.stats.marketCap')} value={compactCurrency(data.totalMarketCap)} />
      <Stat label={t('market.stats.volume24h')} value={compactCurrency(data.totalVolume24h)} />
      <Stat
        label={t('market.stats.btcDominance')}
        value={data.btcDominancePct == null ? '—' : `${data.btcDominancePct.toFixed(1)}%`}
      />
      <Stat label={t('market.stats.coinsTracked')} value={number(data.activeCoins)} />
    </div>
  )
}
