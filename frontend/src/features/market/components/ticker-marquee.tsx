import { Link } from '@tanstack/react-router'
import { useTranslation } from 'react-i18next'

import { Skeleton } from '@/components/ui/skeleton'
import type { CoinSummary } from '@/lib/api/types'
import { useFormat } from '@/lib/format'
import { cn } from '@/lib/utils'

import { CoinIcon } from './coin-icon'
import { PriceChange } from './price-change'

type TickerMarqueeProps = {
  coins: CoinSummary[]
  isLoading?: boolean
  className?: string
}

const MAX_MARQUEE_COINS = 12

/**
 * Continuous top-12 market ticker strip: duplicated track for seamless loop,
 * pauses on hover via `.marquee-viewport`, clone marked `aria-hidden`, and
 * animation disabled automatically under `prefers-reduced-motion`.
 */
export function TickerMarquee({ coins, isLoading, className }: TickerMarqueeProps) {
  const { t } = useTranslation()
  const { price } = useFormat()
  const items = coins.slice(0, MAX_MARQUEE_COINS)

  if (isLoading && items.length === 0) {
    return (
      <div
        aria-hidden
        className={cn('flex h-10 items-center gap-6 overflow-hidden rounded-lg border bg-card px-4', className)}
      >
        {Array.from({ length: 8 }, (_, i) => (
          <div key={i} className="flex shrink-0 items-center gap-2">
            <Skeleton className="size-4 rounded-full" />
            <Skeleton className="h-3.5 w-10" />
            <Skeleton className="h-3.5 w-16" />
          </div>
        ))}
      </div>
    )
  }

  if (items.length === 0) return null

  const renderTrack = (clone: boolean) => (
    <div className="flex shrink-0 items-center" aria-hidden={clone || undefined}>
      {items.map((coin) => (
        <Link
          key={clone ? `clone-${coin.slug}` : coin.slug}
          to="/coins/$slug"
          params={{ slug: coin.slug }}
          tabIndex={clone ? -1 : undefined}
          className="flex shrink-0 items-center gap-2 border-r border-border/60 px-4 py-2 text-xs transition-colors duration-150 hover:bg-accent/50"
        >
          <CoinIcon
            src={coin.imageUrl}
            symbol={coin.symbol}
            slug={coin.slug}
            className="size-4"
          />
          <span className="font-semibold text-foreground uppercase">{coin.symbol}</span>
          <span className="font-medium text-foreground tabular-nums">{price(coin.price)}</span>
          <PriceChange value={coin.change24hPct} className="px-1 py-0 text-[11px]" />
        </Link>
      ))}
    </div>
  )

  return (
    <div
      role="region"
      aria-label={t('market.marquee.label')}
      className={cn(
        'marquee-viewport overflow-hidden rounded-lg border bg-card motion-reduce:overflow-x-auto',
        className,
      )}
    >
      <div className="flex w-max animate-marquee [--marquee-duration:45s]">
        {renderTrack(false)}
        {renderTrack(true)}
      </div>
    </div>
  )
}
