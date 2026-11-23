import { useVirtualizer } from '@tanstack/react-virtual'
import { Layers } from 'lucide-react'
import { useMemo, useRef } from 'react'
import { useTranslation } from 'react-i18next'

import { Button } from '@/components/ui/button'
import { Skeleton } from '@/components/ui/skeleton'
import { cn } from '@/lib/utils'

import type { DepthLevel } from '../api/trading-api'
import type { PairTicker, TradingDepth, TradingPair } from '../api/types'
import { bookRows, spreadOf, type BookRow } from '../lib/book'
import { decimalsOfIncrement, percentOf } from '../lib/math'
import { useTerminalFormat } from '../lib/format'
import { PanelHeader } from './panel-header'
import { PriceFlash } from './price-flash'

const ROW_HEIGHT = 22

/** The two depth modes the REST endpoint and the hub snapshot both support. */
const LEVELS = [5, 20] as const satisfies readonly DepthLevel[]

/**
 * The ladder: asks (worst→best, so the best ask sits against the spread), the
 * emphasized mid/spread row carrying the flashing last price, bids (best→worst).
 * Cumulative-quantity depth bars sit behind each row (10% side tint, width
 * transitions 150ms); clicking a price fills the order form.
 */
export function OrderBook({
  pair,
  depth,
  level,
  onLevelChange,
  ticker,
  onPriceClick,
}: {
  pair: TradingPair
  depth: TradingDepth | null
  level: DepthLevel
  onLevelChange: (level: DepthLevel) => void
  ticker: PairTicker | undefined
  onPriceClick: (price: string) => void
}) {
  const { t } = useTranslation()
  const fmt = useTerminalFormat()
  const priceDecimals = decimalsOfIncrement(pair.tickSize)
  const qtyDecimals = decimalsOfIncrement(pair.stepSize)

  const { asks, bids, spread } = useMemo(() => {
    // Asks render worst-first so the best ask visually touches the spread row.
    const askRows = bookRows(depth?.asks ?? [], level).reverse()
    const bidRows = bookRows(depth?.bids ?? [], level)
    return { asks: askRows, bids: bidRows, spread: spreadOf(depth) }
  }, [depth, level])

  // changePercent is a wire PERCENT value; null until the first trade in the window.
  const change = ticker ? percentOf(ticker.changePercent) : null

  // Spread as a share of mid — display-only ratio of two already-rounded prices.
  const spreadPct = useMemo(() => {
    const bid = spread.bestBid === null ? null : Number(spread.bestBid)
    const ask = spread.bestAsk === null ? null : Number(spread.bestAsk)
    if (bid === null || ask === null || bid <= 0 || ask <= 0) return null
    return (((ask - bid) / ((ask + bid) / 2)) * 100).toFixed(3)
  }, [spread.bestBid, spread.bestAsk])

  return (
    <section className="flex min-h-0 flex-col" aria-label={t('trading.book.title')}>
      <PanelHeader
        title={t('trading.book.title')}
        icon={<Layers aria-hidden className="size-3.5 text-muted-foreground" />}
        actions={
          <div
            className="flex items-center gap-0.5 rounded-md bg-muted p-0.5"
            role="group"
            aria-label={t('trading.book.levelLabel')}
          >
            {LEVELS.map((option) => (
              <Button
                key={option}
                size="sm"
                variant="ghost"
                className={cn(
                  'h-5 rounded px-1.5 text-[11px] tabular-nums',
                  option === level
                    ? 'bg-background font-semibold text-foreground shadow-xs'
                    : 'text-muted-foreground hover:text-foreground',
                )}
                aria-pressed={option === level}
                onClick={() => onLevelChange(option)}
              >
                {option}
              </Button>
            ))}
          </div>
        }
      />

      <div
        className="grid grid-cols-[1fr_auto_auto] items-center gap-2 px-2.5 pt-1 pb-0.5 text-[10px] tracking-wide text-muted-foreground"
        aria-hidden
      >
        <span className="text-left">{t('trading.book.price')}</span>
        <span className="text-right">
          {t('trading.book.amount')} <span className="opacity-70">({pair.baseAsset})</span>
        </span>
        <span className="w-14 text-right">{t('trading.book.total')}</span>
      </div>

      {!depth ? (
        <div className="flex flex-col gap-1 p-2" data-testid="book-skeleton">
          {Array.from({ length: 11 }, (_, i) => (
            <Skeleton key={i} className={cn('h-4 w-full', i === 5 && 'my-1 w-2/3 opacity-60')} />
          ))}
        </div>
      ) : (
        <div className="flex min-h-0 flex-1 flex-col overflow-hidden">
          <BookSide
            rows={asks}
            side="ask"
            priceDecimals={priceDecimals}
            qtyDecimals={qtyDecimals}
            onPriceClick={onPriceClick}
            ariaLabel={t('trading.book.asks')}
          />

          {/* Mid row: the live price is the anchor of the whole panel. */}
          <div className="flex items-baseline justify-between gap-2 border-y bg-accent/40 px-2.5 py-1">
            {ticker ? (
              <PriceFlash
                value={ticker.lastPrice}
                format={(value) => fmt.amount(value, priceDecimals)}
                className={cn(
                  'text-[15px] leading-5 font-semibold tabular-nums',
                  change !== null && change > 0
                    ? 'text-up'
                    : change !== null && change < 0
                      ? 'text-down'
                      : 'text-foreground',
                )}
              />
            ) : (
              <Skeleton className="h-5 w-24" />
            )}
            {spread.spread !== null && (
              <span className="flex items-baseline gap-1 text-[10px] text-muted-foreground tabular-nums">
                <span>
                  {t('trading.book.spread')} {fmt.amount(spread.spread, priceDecimals)}
                </span>
                {spreadPct && <span className="opacity-70">({spreadPct}%)</span>}
              </span>
            )}
          </div>

          <BookSide
            rows={bids}
            side="bid"
            priceDecimals={priceDecimals}
            qtyDecimals={qtyDecimals}
            onPriceClick={onPriceClick}
            ariaLabel={t('trading.book.bids')}
          />
        </div>
      )}
    </section>
  )
}

/** One side of the ladder. Fixed row heights; virtualized through @tanstack/react-virtual. */
function BookSide({
  rows,
  side,
  priceDecimals,
  qtyDecimals,
  onPriceClick,
  ariaLabel,
}: {
  rows: BookRow[]
  side: 'bid' | 'ask'
  priceDecimals: number
  qtyDecimals: number
  onPriceClick: (price: string) => void
  ariaLabel: string
}) {
  const fmt = useTerminalFormat()
  const scrollRef = useRef<HTMLDivElement>(null)
  // eslint-disable-next-line react-hooks/incompatible-library -- fixed-height rows, no dynamic measure
  const virtualizer = useVirtualizer({
    count: rows.length,
    getScrollElement: () => scrollRef.current,
    estimateSize: () => ROW_HEIGHT,
    overscan: 10,
  })

  return (
    <div
      ref={scrollRef}
      className="min-h-0 flex-1 overflow-y-auto"
      role="list"
      aria-label={ariaLabel}
    >
      <div style={{ height: virtualizer.getTotalSize(), position: 'relative' }}>
        {virtualizer.getVirtualItems().map((item) => {
          const row = rows[item.index]!
          return (
            <button
              key={item.key}
              type="button"
              role="listitem"
              data-testid="book-row"
              data-side={side}
              data-price={row.price}
              aria-label={`${ariaLabel} ${row.price}`}
              className="absolute inset-x-0 grid cursor-pointer grid-cols-[1fr_auto_auto] items-center gap-2 px-2.5 text-[11px] leading-[22px] transition-colors hover:bg-accent focus-visible:bg-accent focus-visible:outline-none active:bg-accent"
              style={{ top: 0, transform: `translateY(${item.start}px)`, height: ROW_HEIGHT }}
              onClick={() => onPriceClick(row.price)}
            >
              {/* Cumulative depth bar — animates by width only, 150ms. */}
              <span
                aria-hidden
                data-testid="depth-bar"
                className={cn(
                  'absolute inset-y-[2px] right-0 rounded-sm transition-[width] duration-150 ease-out motion-reduce:transition-none',
                  side === 'bid' ? 'bg-up/10' : 'bg-down/10',
                )}
                style={{ width: `${Math.round(row.share * 100)}%` }}
              />
              <span
                className={cn(
                  'relative z-10 text-left font-medium tabular-nums',
                  side === 'bid' ? 'text-up' : 'text-down',
                )}
              >
                {fmt.amount(row.price, priceDecimals)}
              </span>
              <span className="relative z-10 text-right tabular-nums">
                {fmt.amount(row.quantity, qtyDecimals)}
              </span>
              <span className="relative z-10 w-14 text-right text-muted-foreground tabular-nums">
                {fmt.amount(row.cumulative, qtyDecimals)}
              </span>
            </button>
          )
        })}
      </div>
    </div>
  )
}
