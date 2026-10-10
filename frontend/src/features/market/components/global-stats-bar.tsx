import type { ReactNode } from 'react'

import { Skeleton } from '@/components/ui/skeleton'
import { formatCompactUsd } from '@/lib/format'

import { useGlobalStats } from '../hooks/use-market-queries'

function Stat({ label, value }: { label: string; value: ReactNode }) {
  return (
    <div className="flex flex-col gap-1 rounded-lg border bg-card px-4 py-3">
      <span className="text-xs text-muted-foreground">{label}</span>
      <span className="text-lg font-semibold tabular-nums">{value}</span>
    </div>
  )
}

export function GlobalStatsBar() {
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
      <Stat label="Market cap" value={formatCompactUsd(data.totalMarketCapUsd)} />
      <Stat label="24h volume" value={formatCompactUsd(data.totalVolume24hUsd)} />
      <Stat
        label="BTC dominance"
        value={data.btcDominancePct == null ? '—' : `${data.btcDominancePct.toFixed(1)}%`}
      />
      <Stat label="Coins tracked" value={data.activeCoins.toLocaleString('en-US')} />
    </div>
  )
}
