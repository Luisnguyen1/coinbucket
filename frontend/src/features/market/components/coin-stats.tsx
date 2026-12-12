import {
  ArrowDownRight,
  ArrowUpRight,
  Coins,
  Infinity as InfinityIcon,
  Landmark,
  ChartColumn,
  Layers,
  TrendingUp,
  type LucideIcon,
} from 'lucide-react'
import { useTranslation } from 'react-i18next'

import type { CoinDetail } from '@/lib/api/types'
import { useFormat } from '@/lib/format'
import { cn } from '@/lib/utils'

type StatTile = {
  label: string
  value: string
  /** Optional muted second line for long values (e.g. a date under the ATH). */
  sub?: string
  icon: LucideIcon
}

/**
 * Key statistics as a hairline lattice of quiet tiles: lucide glyph, muted label,
 * one tabular value. Same lattice language as the home market-pulse strip.
 */
export function CoinStats({ coin }: { coin: CoinDetail }) {
  const { t } = useTranslation()
  const { price, compactCurrency, compactNumber, date } = useFormat()
  const symbol = coin.symbol.toUpperCase()

  const tiles: StatTile[] = [
    {
      label: t('market.coinStats.marketCap'),
      value: compactCurrency(coin.marketCap),
      icon: Landmark,
    },
    {
      label: t('market.coinStats.volume24h'),
      value: compactCurrency(coin.volume24h),
      icon: ChartColumn,
    },
    { label: t('market.coinStats.high24h'), value: price(coin.high24h), icon: ArrowUpRight },
    { label: t('market.coinStats.low24h'), value: price(coin.low24h), icon: ArrowDownRight },
    {
      label: t('market.coinStats.circulatingSupply'),
      value: `${compactNumber(coin.circulatingSupply)} ${symbol}`,
      icon: Coins,
    },
    {
      label: t('market.coinStats.totalSupply'),
      value: `${compactNumber(coin.totalSupply)} ${symbol}`,
      icon: Layers,
    },
    {
      label: t('market.coinStats.maxSupply'),
      value: coin.maxSupply == null ? '∞' : `${compactNumber(coin.maxSupply)} ${symbol}`,
      icon: InfinityIcon,
    },
    {
      label: t('market.coinStats.ath'),
      value: coin.ath == null ? t('common.noData') : price(coin.ath),
      sub: coin.ath == null ? undefined : date(coin.athDate),
      icon: TrendingUp,
    },
  ]

  return (
    <div className="grid grid-cols-1 gap-px overflow-hidden rounded-lg border bg-border sm:grid-cols-2">
      {tiles.map((tile) => {
        const Icon = tile.icon
        return (
          <div key={tile.label} className="flex items-center gap-3 bg-card px-3.5 py-3">
            <span
              aria-hidden
              className="flex size-8 shrink-0 items-center justify-center rounded-md bg-muted text-muted-foreground"
            >
              <Icon className="size-4" />
            </span>
            <div className="flex min-w-0 flex-col gap-0.5">
              <span className="text-xs text-muted-foreground">{tile.label}</span>
              <span className="truncate text-sm font-medium tabular-nums">{tile.value}</span>
              <span
                aria-hidden={!tile.sub}
                className={cn(
                  'truncate text-[11px] tabular-nums text-muted-foreground',
                  !tile.sub && 'invisible',
                )}
              >
                {tile.sub ?? '\u00a0'}
              </span>
            </div>
          </div>
        )
      })}
    </div>
  )
}
