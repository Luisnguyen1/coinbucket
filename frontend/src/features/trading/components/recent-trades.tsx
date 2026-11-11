import { useVirtualizer } from '@tanstack/react-virtual'
import { useRef } from 'react'
import { useTranslation } from 'react-i18next'

import { Skeleton } from '@/components/ui/skeleton'
import { cn } from '@/lib/utils'

import type { PublicTrade, TradingPair } from '../api/types'
import { decimalsOfIncrement } from '../lib/math'
import { useTerminalFormat } from '../lib/format'

const ROW_HEIGHT = 22

/** Newest-first trades tape: time hh:mm:ss, price colored by side, quantity. */
export function RecentTrades({
  pair,
  trades,
}: {
  pair: TradingPair
  trades: readonly PublicTrade[]
}) {
  const { t } = useTranslation()
  const fmt = useTerminalFormat()
  const priceDecimals = decimalsOfIncrement(pair.tickSize)
  const qtyDecimals = decimalsOfIncrement(pair.stepSize)
  const scrollRef = useRef<HTMLDivElement>(null)

  // eslint-disable-next-line react-hooks/incompatible-library -- fixed-height rows, no dynamic measure
  const virtualizer = useVirtualizer({
    count: trades.length,
    getScrollElement: () => scrollRef.current,
    estimateSize: () => ROW_HEIGHT,
    overscan: 20,
  })

  return (
    <section className="flex min-h-0 flex-col" aria-label={t('trading.trades.title')}>
      <header className="border-b px-2 py-1 text-xs font-medium">
        {t('trading.trades.title')}
      </header>
      <div className="grid grid-cols-3 px-2 py-1 text-[10px] text-muted-foreground">
        <span className="text-left">{t('trading.trades.time')}</span>
        <span className="text-right">
          {t('trading.book.price')} ({pair.quoteAsset})
        </span>
        <span className="text-right">
          {t('trading.book.amount')} ({pair.baseAsset})
        </span>
      </div>
      <div ref={scrollRef} className="min-h-0 flex-1 overflow-y-auto" data-testid="trades-list">
        {trades.length === 0 ? (
          <div className="flex flex-col gap-1 p-2">
            {Array.from({ length: 8 }, (_, i) => (
              <Skeleton key={i} className="h-5 w-full" />
            ))}
          </div>
        ) : (
          <div style={{ height: virtualizer.getTotalSize(), position: 'relative' }}>
            {virtualizer.getVirtualItems().map((item) => {
              const trade = trades[item.index]!
              return (
                <div
                  key={trade.id}
                  data-testid="trade-row"
                  data-side={trade.side}
                  className="absolute inset-x-0 grid grid-cols-3 px-2 text-[11px] leading-[22px]"
                  style={{ top: 0, transform: `translateY(${item.start}px)`, height: ROW_HEIGHT }}
                >
                  <span className="text-left text-muted-foreground tabular-nums">
                    {fmt.time(trade.timestamp)}
                  </span>
                  <span
                    className={cn(
                      'text-right tabular-nums',
                      trade.side === 'buy' ? 'text-up' : 'text-down',
                    )}
                  >
                    {fmt.amount(trade.price, priceDecimals)}
                  </span>
                  <span className="text-right tabular-nums">
                    {fmt.amount(trade.quantity, qtyDecimals)}
                  </span>
                </div>
              )
            })}
          </div>
        )}
      </div>
    </section>
  )
}
