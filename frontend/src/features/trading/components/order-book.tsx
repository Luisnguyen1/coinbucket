import { useVirtualizer } from '@tanstack/react-virtual'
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

const ROW_HEIGHT = 22

/**
 * Virtualized ladder: asks (worst→best, so the best ask sits against the spread),
 * the spread row carrying the last price, bids (best→worst). Cumulative-quantity
 * depth bars behind each row; clicking a price fills the order form.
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

  return (
    <section className="flex min-h-0 flex-col" aria-label={t('trading.book.title')}>
      <header className="flex items-center gap-1 border-b px-2 py-1">
        <span className="text-xs font-medium">{t('trading.book.title')}</span>
        <div
          className="ml-auto flex gap-0.5"
          role="group"
          aria-label={t('trading.book.levelLabel')}
        >
          {([5, 20] as const).map((option) => (
            <Button
              key={option}
              size="sm"
              variant={option === level ? 'secondary' : 'ghost'}
              className="h-5 px-1.5 text-[11px]"
              aria-pressed={option === level}
              onClick={() => onLevelChange(option)}
            >
              {option}
            </Button>
          ))}
        </div>
      </header>

      <div className="grid grid-cols-3 px-2 py-1 text-[10px] text-muted-foreground">
        <span className="text-left">
          {t('trading.book.price')} ({pair.quoteAsset})
        </span>
        <span className="text-right">
          {t('trading.book.amount')} ({pair.baseAsset})
        </span>
        <span className="text-right">{t('trading.book.total')}</span>
      </div>

      {!depth ? (
        <div className="flex flex-col gap-1 p-2" data-testid="book-skeleton">
          {Array.from({ length: 8 }, (_, i) => (
            <Skeleton key={i} className="h-5 w-full" />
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

          <div className="flex items-center justify-between border-y px-2 py-1">
            {ticker ? (
              <span
                className={cn(
                  'text-sm leading-5 font-semibold tabular-nums',
                  change !== null && change > 0
                    ? 'text-up'
                    : change !== null && change < 0
                      ? 'text-down'
                      : null,
                )}
              >
                {fmt.amount(ticker.lastPrice, priceDecimals)}
              </span>
            ) : (
              <Skeleton className="h-5 w-20" />
            )}
            {spread.spread !== null && (
              <span className="text-[10px] text-muted-foreground tabular-nums">
                {t('trading.book.spread')} {fmt.amount(spread.spread, priceDecimals)}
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
              className="absolute inset-x-0 grid cursor-pointer grid-cols-3 px-2 text-[11px] leading-[22px] transition-colors hover:bg-accent"
              style={{ top: 0, transform: `translateY(${item.start}px)`, height: ROW_HEIGHT }}
              onClick={() => onPriceClick(row.price)}
            >
              {/* Cumulative depth bar — subtle, from the direction tokens. */}
              <span
                aria-hidden
                data-testid="depth-bar"
                className={cn(
                  'absolute inset-y-[2px] right-0 rounded-sm',
                  side === 'bid' ? 'bg-up/10' : 'bg-down/10',
                )}
                style={{ width: `${Math.round(row.share * 100)}%` }}
              />
              <span
                className={cn(
                  'relative z-10 text-left tabular-nums',
                  side === 'bid' ? 'text-up' : 'text-down',
                )}
              >
                {fmt.amount(row.price, priceDecimals)}
              </span>
              <span className="relative z-10 text-right tabular-nums">
                {fmt.amount(row.quantity, qtyDecimals)}
              </span>
              <span className="relative z-10 text-right text-muted-foreground tabular-nums">
                {fmt.amount(row.cumulative, qtyDecimals)}
              </span>
            </button>
          )
        })}
      </div>
    </div>
  )
}
