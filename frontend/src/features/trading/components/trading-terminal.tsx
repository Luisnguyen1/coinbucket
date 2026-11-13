import { useMemo, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { TriangleAlert } from 'lucide-react'

import { Skeleton } from '@/components/ui/skeleton'
import { useAuth } from '@/features/auth/hooks/use-auth'
import { cn } from '@/lib/utils'

import '../trading.css'

import type { DepthLevel } from '../api/trading-api'
import type { TradingInterval } from '../api/types'
import { spreadOf } from '../lib/book'
import { useTradingHub } from '../hooks/use-trading-hub'
import {
  useMyAssets,
  usePairTicker,
  useTradingCandles,
  useTradingFees,
  useTradingPairs,
} from '../hooks/use-trading-queries'
import { OrderBook } from './order-book'
import { OrderForm, type PriceFill } from './order-form'
import { OrdersStrip } from './orders-strip'
import { PairSelector } from './pair-selector'
import { RecentTrades } from './recent-trades'
import { TickerBar } from './ticker-bar'
import { TradingChart } from './trading-chart'

/**
 * Binance-style 4-zone terminal.
 * - ≥xl: [pairs sidebar 240px] [chart + orders strip] [book + trades 300px] [order form 300px]
 * - lg:   pair selector folds into the ticker bar; book/trades stacked right; form below chart
 * - <lg:  single column — chart, form, book/trades (tabbed), orders (collapsible)
 * No horizontal scrolling at any breakpoint (min-w-0 all the way down).
 */
export function TradingTerminal({ pairSymbol }: { pairSymbol: string }) {
  const { t } = useTranslation()
  const { isAuthenticated } = useAuth()

  const pairsQuery = useTradingPairs()
  const pair = useMemo(
    () => pairsQuery.data?.find((candidate) => candidate.symbol === pairSymbol),
    [pairsQuery.data, pairSymbol],
  )

  const [interval, setInterval] = useState<TradingInterval>('15m')
  const [depthLevel, setDepthLevel] = useState<DepthLevel>(20)
  const [priceFill, setPriceFill] = useState<PriceFill | null>(null)
  const [mobilePanel, setMobilePanel] = useState<'book' | 'trades'>('book')

  const hub = useTradingHub(pairSymbol, depthLevel)
  const tickerQuery = usePairTicker(pairSymbol)
  const candlesQuery = useTradingCandles(pairSymbol, interval)
  const assetsQuery = useMyAssets(isAuthenticated)
  const feesQuery = useTradingFees(isAuthenticated)

  // Pair list known but symbol absent → genuinely unknown pair.
  if (!pairsQuery.isLoading && pairsQuery.data && !pair) {
    return (
      <div className="flex flex-col items-center gap-3 py-24 text-center">
        <h1 className="text-xl font-semibold">{t('trading.pairNotFound', { pair: pairSymbol })}</h1>
        <p className="text-sm text-muted-foreground">{t('trading.pairNotFoundHint')}</p>
      </div>
    )
  }

  if (!pair) {
    return (
      <div className="flex flex-col gap-3">
        <Skeleton className="h-12 w-full" />
        <div className="grid gap-3 xl:grid-cols-[240px_minmax(0,1fr)_300px_300px]">
          <Skeleton className="hidden h-[560px] xl:block" />
          <Skeleton className="h-[560px]" />
          <Skeleton className="hidden h-[560px] xl:block" />
          <Skeleton className="hidden h-[560px] xl:block" />
        </div>
      </div>
    )
  }

  const halted = pair.status === 'halted'
  const { bestBid, bestAsk } = spreadOf(hub.feed.book)

  function fillPrice(price: string) {
    setPriceFill({ price, nonce: (priceFill?.nonce ?? 0) + 1 })
  }

  return (
    <div className="flex flex-col gap-2">
      {halted && (
        <div
          role="alert"
          className="flex items-center gap-2 rounded-lg border border-warning/40 bg-warning/10 px-3 py-2 text-sm text-warning"
        >
          <TriangleAlert aria-hidden className="size-4 shrink-0" />
          {t('trading.haltedBanner')}
        </div>
      )}

      {/* Zone 0: stats strip (pair dropdown below xl). Entrance choreography:
          panels fade + rise once on load, 60ms stagger (trading.css, honors
          prefers-reduced-motion). */}
      <div className="cb-panel-in rounded-lg border bg-card">
        <TickerBar pair={pair} showPairDropdown hubStatus={hub.status} />
      </div>

      {/* 4-zone grid. DOM order = desktop placement; mobile re-orders via order-*
          (chart → form → book/trades → orders). */}
      <div className="grid min-w-0 grid-cols-1 items-stretch gap-2 lg:grid-cols-[minmax(0,1fr)_300px] xl:h-[calc(100dvh-190px)] xl:grid-cols-[240px_minmax(0,1fr)_300px_300px] xl:grid-rows-[minmax(0,1fr)_260px]">
        {/* Zone 1: pair sidebar (≥xl only). */}
        <aside className="cb-panel-in hidden min-h-0 min-w-0 flex-col overflow-hidden rounded-lg border bg-card xl:col-start-1 xl:row-span-2 xl:row-start-1 xl:flex">
          <PairSelector activePair={pairSymbol} variant="sidebar" />
        </aside>

        {/* Zone 2: chart. */}
        <div className="cb-panel-in cb-panel-in-1 order-1 flex min-h-[440px] min-w-0 flex-col overflow-hidden rounded-lg border bg-card lg:order-none xl:col-start-2 xl:row-start-1 xl:min-h-0">
          {candlesQuery.isError || candlesQuery.data?.length === 0 ? (
            <p className="flex flex-1 items-center justify-center p-6 text-center text-xs text-muted-foreground">
              {t(candlesQuery.isError ? 'trading.chart.unavailable' : 'trading.chart.noHistory')}
            </p>
          ) : (
            <TradingChart
              pair={pair}
              candles={candlesQuery.data}
              interval={interval}
              onIntervalChange={setInterval}
              lastTrade={hub.feed.lastTrade}
            />
          )}
        </div>

        {/* Orders strip: under the chart at lg+, collapsible at the bottom on mobile. */}
        <div className="cb-panel-in cb-panel-in-4 order-4 flex h-[300px] min-h-0 min-w-0 flex-col overflow-hidden rounded-lg border bg-card lg:order-none xl:col-start-2 xl:row-start-2 xl:h-auto">
          <OrdersStrip pair={pair} isAuthenticated={isAuthenticated} collapsible />
        </div>

        {/* Zone 3: order book + trades (stacked right; tabbed on mobile). */}
        <div className="order-3 flex min-h-0 min-w-0 flex-col gap-2 lg:row-span-2 xl:col-start-3 xl:row-span-2 xl:row-start-1">
          <div
            className="grid grid-cols-2 gap-1 lg:hidden"
            role="group"
            aria-label={t('trading.panelSwitch')}
          >
            {(['book', 'trades'] as const).map((panel) => (
              <button
                key={panel}
                type="button"
                aria-pressed={mobilePanel === panel}
                className={cn(
                  'min-h-11 rounded-md border px-2 text-xs transition-colors',
                  mobilePanel === panel
                    ? 'bg-secondary font-medium text-secondary-foreground'
                    : 'text-muted-foreground',
                )}
                onClick={() => setMobilePanel(panel)}
              >
                {t(panel === 'book' ? 'trading.book.title' : 'trading.trades.title')}
              </button>
            ))}
          </div>
          <div
            className={cn(
              'cb-panel-in cb-panel-in-2 flex min-h-[360px] flex-col overflow-hidden rounded-lg border bg-card xl:min-h-0 xl:flex-1',
              mobilePanel === 'trades' && 'hidden lg:flex',
            )}
          >
            <OrderBook
              pair={pair}
              depth={hub.feed.book}
              level={depthLevel}
              onLevelChange={setDepthLevel}
              ticker={tickerQuery.data}
              onPriceClick={fillPrice}
            />
          </div>
          <div
            className={cn(
              'cb-panel-in cb-panel-in-2 flex min-h-[360px] flex-col overflow-hidden rounded-lg border bg-card xl:min-h-0 xl:flex-1',
              mobilePanel === 'book' && 'hidden lg:flex',
            )}
          >
            <RecentTrades pair={pair} trades={hub.feed.trades} />
          </div>
        </div>

        {/* Zone 4: order ticket. */}
        <div className="cb-panel-in cb-panel-in-3 order-2 min-h-0 min-w-0 overflow-y-auto rounded-lg border bg-card lg:order-none xl:col-start-4 xl:row-span-2 xl:row-start-1">
          <OrderForm
            pair={pair}
            halted={halted}
            balances={assetsQuery.data?.balances}
            bestBid={bestBid}
            bestAsk={bestAsk}
            fees={feesQuery.data}
            priceFill={priceFill}
            isAuthenticated={isAuthenticated}
          />
        </div>
      </div>
    </div>
  )
}
