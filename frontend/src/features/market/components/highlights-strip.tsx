import { Link } from '@tanstack/react-router'
import { Eye, Flame, TrendingDown, TrendingUp } from 'lucide-react'
import { useTranslation } from 'react-i18next'

import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { useFormat } from '@/lib/format'
import { cn } from '@/lib/utils'

import type { HighlightCoin } from '../api/market-api'
import { useHighlights } from '../hooks/use-market-queries'
import { CoinIcon } from './coin-icon'
import { PriceChange } from './price-change'

type HighlightsStripProps = {
  className?: string
}

const MAX_ROWS = 3

/**
 * Three-column Market Highlights strip: Top Gainers 24h, Top Losers 24h, and
 * Trending Lookups (ranked by 24h coin views). Numbers come strictly from
 * GET /api/market/highlights; errors fail silently so the main table stays usable.
 */
export function HighlightsStrip({ className }: HighlightsStripProps) {
  const { t } = useTranslation()
  const { data, isLoading, isError } = useHighlights()

  if (isLoading) {
    return (
      <div className={cn('grid gap-4 md:grid-cols-3', className)} aria-hidden>
        {Array.from({ length: 3 }, (_, i) => (
          <Card key={i} className="gap-3 py-4">
            <CardHeader className="px-4">
              <Skeleton className="h-4 w-32" />
            </CardHeader>
            <CardContent className="flex flex-col gap-2.5 px-4">
              {Array.from({ length: 3 }, (__, j) => (
                <div key={j} className="flex items-center justify-between py-1">
                  <div className="flex items-center gap-2.5">
                    <Skeleton className="size-6 rounded-full" />
                    <Skeleton className="h-4 w-20" />
                  </div>
                  <Skeleton className="h-4 w-16" />
                </div>
              ))}
            </CardContent>
          </Card>
        ))}
      </div>
    )
  }

  if (isError || !data) return null

  return (
    <div className={cn('grid gap-4 md:grid-cols-3', className)}>
      <HighlightPanel
        title={t('market.highlights.topGainers')}
        icon={<TrendingUp aria-hidden className="size-4 text-up" />}
        coins={data.topGainers.slice(0, MAX_ROWS)}
        mode="change"
      />
      <HighlightPanel
        title={t('market.highlights.topLosers')}
        icon={<TrendingDown aria-hidden className="size-4 text-down" />}
        coins={data.topLosers.slice(0, MAX_ROWS)}
        mode="change"
      />
      <HighlightPanel
        title={t('market.highlights.trending')}
        icon={<Flame aria-hidden className="size-4 text-link" />}
        coins={data.trending.slice(0, MAX_ROWS)}
        mode="trending"
      />
    </div>
  )
}

function HighlightPanel({
  title,
  icon,
  coins,
  mode,
}: {
  title: string
  icon: React.ReactNode
  coins: HighlightCoin[]
  mode: 'change' | 'trending'
}) {
  const { t } = useTranslation()
  const { price, compactNumber } = useFormat()

  return (
    <Card className="gap-2 py-4">
      <CardHeader className="px-4">
        <CardTitle className="flex items-center gap-2 text-sm font-medium">
          {icon}
          <span>{title}</span>
        </CardTitle>
      </CardHeader>
      <CardContent className="px-2">
        {coins.length === 0 ? (
          <p className="px-2 py-4 text-xs text-muted-foreground">{t('market.highlights.empty')}</p>
        ) : (
          <div className="flex flex-col">
            {coins.map((coin, index) => (
              <Link
                key={coin.slug}
                to="/coins/$slug"
                params={{ slug: coin.slug }}
                className="group flex items-center justify-between gap-3 rounded-md px-2 py-2 transition-colors duration-150 hover:bg-accent/60"
              >
                <div className="flex min-w-0 items-center gap-2.5">
                  <span className="w-3 text-xs text-muted-foreground tabular-nums">
                    {index + 1}
                  </span>
                  <CoinIcon
                    src={coin.imageUrl}
                    symbol={coin.symbol}
                    slug={coin.slug}
                    className="size-6"
                  />
                  <div className="flex min-w-0 items-baseline gap-1.5">
                    <span className="truncate text-sm font-medium text-foreground transition-colors group-hover:text-link">
                      {coin.name}
                    </span>
                    <span className="shrink-0 text-[11px] text-muted-foreground uppercase">
                      {coin.symbol}
                    </span>
                  </div>
                </div>
                <div className="flex shrink-0 items-center gap-2">
                  <span className="text-xs font-medium text-foreground tabular-nums">
                    {price(coin.price)}
                  </span>
                  {mode === 'trending' && coin.views24h != null && coin.views24h > 0 ? (
                    <span
                      className="inline-flex items-center gap-1 rounded-md bg-secondary px-1.5 py-0.5 text-[11px] font-medium text-muted-foreground tabular-nums"
                      title={t('market.highlights.views24h', { count: coin.views24h })}
                    >
                      <Eye aria-hidden className="size-3" />
                      {compactNumber(coin.views24h)}
                    </span>
                  ) : (
                    <PriceChange value={coin.change24hPct} className="text-xs" />
                  )}
                </div>
              </Link>
            ))}
          </div>
        )}
      </CardContent>
    </Card>
  )
}
