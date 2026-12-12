import { Link } from '@tanstack/react-router'
import { memo, useMemo } from 'react'
import { useTranslation } from 'react-i18next'

import { Badge } from '@/components/ui/badge'
import { Skeleton } from '@/components/ui/skeleton'
import { Tooltip, TooltipContent, TooltipProvider, TooltipTrigger } from '@/components/ui/tooltip'
import { cn } from '@/lib/utils'

import type { PairTicker, TradingFees, TradingPair } from '../api/types'
import {
  useAllPairTickers,
  usePairTicker,
  useTradingFees,
  useTradingPairs,
} from '../hooks/use-trading-queries'
import { decimalsOfIncrement, percentOf } from '../lib/math'
import { useTerminalFormat } from '../lib/format'
import { AssetIcon } from './asset-icon'
import { PairSelector } from './pair-selector'
import { PriceFlash } from './price-flash'
import { formatDecimal } from '@/lib/format'

/** One marquee entry: primitives only, so the memo below actually blocks re-renders. */
type MarqueeItem = {
  symbol: string
  base: string
  quote: string
  price: string
  change: number | null
}

const changeTint = (change: number | null) =>
  change === null ? null : change > 0 ? 'text-up' : change < 0 ? 'text-down' : null

/** One link tile of the ticker tape. Memoized: hub patches only touch changed rows. */
const TickerTile = memo(function TickerTile({
  item,
  focusable,
}: {
  item: MarqueeItem
  focusable: boolean
}) {
  return (
    <Link
      to="/trade/$pair"
      params={{ pair: item.symbol }}
      tabIndex={focusable ? undefined : -1}
      className="flex h-9 shrink-0 items-center gap-1.5 rounded-md px-2.5 text-[11px] transition-colors hover:bg-accent max-lg:h-11"
    >
      <AssetIcon asset={item.base} className="size-3.5" />
      <span className="font-medium">{item.base}</span>
      <span className="text-muted-foreground">/{item.quote}</span>
      <span className="tabular-nums">{item.price}</span>
      {item.change !== null && (
        <span className={cn('tabular-nums', changeTint(item.change))}>
          {item.change > 0 ? '+' : ''}
          {formatDecimal(item.change, 2)}%
        </span>
      )}
    </Link>
  )
})

function TickerTileList({
  items,
  focusable,
  clone,
}: {
  items: MarqueeItem[]
  focusable: boolean
  clone?: boolean
}) {
  return (
    <div
      aria-hidden={clone || undefined}
      className={cn('flex w-max items-center', clone && 'cb-marquee-clone')}
    >
      {items.map((item) => (
        <TickerTile key={item.symbol} item={item} focusable={focusable} />
      ))}
    </div>
  )
}

/**
 * Continuous element of the terminal (DESIGN.md elevation layer): the all-pairs
 * tape. Duplicated track animating to translateX(-50%) for a seamless loop,
 * 30–60s scaled by item count, pauses on hover; under reduced motion the CSS
 * hard-disables the animation (static overflow scroll, clone hidden) and the
 * clone is also untabbable, so keyboard users never enter hidden content.
 */
function PairMarquee() {
  const { t } = useTranslation()
  const fmt = useTerminalFormat()
  const pairsQuery = useTradingPairs()
  const tickers = useAllPairTickers().data

  const items = useMemo<MarqueeItem[]>(() => {
    const pairs = pairsQuery.data ?? []
    return pairs.flatMap((pair) => {
      const ticker = tickers?.[pair.symbol]
      if (!ticker?.lastPrice) return []
      return [
        {
          symbol: pair.symbol,
          base: pair.baseAsset,
          quote: pair.quoteAsset,
          price: fmt.amount(ticker.lastPrice, decimalsOfIncrement(pair.tickSize)),
          change: percentOf(ticker.changePercent),
        },
      ]
    })
  }, [pairsQuery.data, tickers, fmt])

  if (items.length === 0) {
    return (
      <div className="border-b px-3 py-2" aria-hidden>
        <Skeleton className="h-3 w-2/3 max-w-96" />
      </div>
    )
  }

  const duration = `${Math.round(Math.min(60, Math.max(30, items.length * 3.5)))}s`

  return (
    <div className="cb-marquee border-b" role="region" aria-label={t('trading.marquee.label')}>
      <div
        className="cb-marquee-track"
        style={{ '--cb-marquee-duration': duration } as React.CSSProperties}
      >
        <TickerTileList items={items} focusable />
        <TickerTileList items={items} focusable={false} clone />
      </div>
    </div>
  )
}

/** Change cell: sign-colored percent, already on the percent scale on the wire. */
function ChangeText({ changePercent }: { changePercent: number | null }) {
  if (changePercent === null) return <span className="tabular-nums">Chưa có</span>
  return (
    <span
      className={cn(
        'tabular-nums',
        changePercent > 0 ? 'text-up' : changePercent < 0 ? 'text-down' : null,
      )}
    >
      {changePercent > 0 ? '+' : ''}
      {formatDecimal(changePercent, 2)}%
    </span>
  )
}

/**
 * Dense stats strip over the chart: pair picker (dropdown below xl), flashing
 * last price, 24h change/high/low/volumes, live-status dot and the fee-tier
 * hover card.
 */
export function TickerBar({
  pair,
  showPairDropdown,
  hubStatus,
}: {
  pair: TradingPair
  showPairDropdown: boolean
  hubStatus: 'connecting' | 'live' | 'reconnecting' | 'offline'
}) {
  const { t } = useTranslation()
  const fmt = useTerminalFormat()
  const tickerQuery = usePairTicker(pair.symbol)
  const feesQuery = useTradingFees(true)
  const ticker = tickerQuery.data
  const priceDecimals = decimalsOfIncrement(pair.tickSize)
  const change = ticker ? percentOf(ticker.changePercent) : null

  return (
    <div className="flex min-h-0 flex-col">
      <PairMarquee />

      <div className="flex min-h-12 flex-wrap items-center gap-x-5 gap-y-1 px-3 py-2">
        {showPairDropdown && <PairSelector activePair={pair.symbol} variant="dropdown" />}

        <div className="flex items-baseline gap-2">
          {ticker ? (
            <PriceFlash
              value={ticker.lastPrice}
              format={(value) => fmt.amount(value, priceDecimals)}
              className={cn(
                'text-lg font-semibold',
                change !== null && change > 0
                  ? 'text-up'
                  : change !== null && change < 0
                    ? 'text-down'
                    : 'text-foreground',
              )}
            />
          ) : (
            <Skeleton className="h-6 w-24" />
          )}
          <span className="text-xs text-muted-foreground">
            {pair.baseAsset}/{pair.quoteAsset}
          </span>
        </div>

        <Stat label={t('trading.ticker.change24h')}>
          {ticker ? <ChangeText changePercent={change} /> : null}
        </Stat>
        <Stat
          label={t('trading.ticker.high24h')}
          value={ticker ? fmt.amount(ticker.highPrice, priceDecimals) : null}
        />
        <Stat
          label={t('trading.ticker.low24h')}
          value={ticker ? fmt.amount(ticker.lowPrice, priceDecimals) : null}
        />
        <Stat
          label={t('trading.ticker.volume24h', { base: pair.baseAsset })}
          value={ticker ? fmt.compact(ticker.volumeBase) : null}
        />
        <Stat
          label={t('trading.ticker.turnover24h', { quote: pair.quoteAsset })}
          value={ticker ? fmt.compact(ticker.volumeQuote) : null}
        />

        <div className="ml-auto flex items-center gap-3">
          <span
            className="inline-flex items-center gap-1.5 text-[10px] text-muted-foreground"
            title={t(`nav.status.${hubStatus}`)}
          >
            <span
              className={cn(
                'size-1.5 rounded-full',
                hubStatus === 'live' && 'animate-pulse bg-up',
                (hubStatus === 'connecting' || hubStatus === 'reconnecting') &&
                  'animate-pulse bg-primary',
                hubStatus === 'offline' && 'bg-down',
              )}
            />
          </span>
          <FeeBadge fees={feesQuery.data} loading={feesQuery.isLoading} />
        </div>
      </div>
    </div>
  )
}

function Stat({
  label,
  value,
  children,
}: {
  label: string
  value?: string | null
  children?: React.ReactNode
}) {
  return (
    <div className="flex min-w-0 flex-col">
      <span className="text-[10px] leading-tight text-muted-foreground">{label}</span>
      <span className="text-xs leading-tight tabular-nums">{children ?? value ?? '—'}</span>
    </div>
  )
}

function FeeBadge({ fees, loading }: { fees: TradingFees | undefined; loading: boolean }) {
  const { t } = useTranslation()
  if (loading || !fees) return <Skeleton className="h-5 w-14" />

  return (
    <TooltipProvider delayDuration={100}>
      <Tooltip>
        <TooltipTrigger asChild>
          <Badge variant="secondary" className="cursor-help tabular-nums">
            {t('trading.ticker.fees')}
          </Badge>
        </TooltipTrigger>
        <TooltipContent side="bottom" className="text-xs">
          <p className="font-medium">{t('trading.ticker.feesTier', { tier: fees.tier })}</p>
          <p className="tabular-nums">
            {t('trading.ticker.maker')}: {formatDecimal(fees.makerBps / 100, 3)}%
          </p>
          <p className="tabular-nums">
            {t('trading.ticker.taker')}: {formatDecimal(fees.takerBps / 100, 3)}%
          </p>
        </TooltipContent>
      </Tooltip>
    </TooltipProvider>
  )
}

export type { PairTicker }
