import { useTranslation } from 'react-i18next'

import { Badge } from '@/components/ui/badge'
import { Skeleton } from '@/components/ui/skeleton'
import { Tooltip, TooltipContent, TooltipProvider, TooltipTrigger } from '@/components/ui/tooltip'
import { cn } from '@/lib/utils'

import type { PairTicker, TradingFees, TradingPair } from '../api/types'
import { usePairTicker, useTradingFees } from '../hooks/use-trading-queries'
import { decimalsOfIncrement, percentOf } from '../lib/math'
import { useTerminalFormat } from '../lib/format'
import { PairSelector } from './pair-selector'
import { PriceFlash } from './price-flash'

/** Change cell: sign-colored percent, already on the percent scale on the wire. */
function ChangeText({ changePercent }: { changePercent: number | null }) {
  if (changePercent === null) return <span className="tabular-nums">—</span>
  return (
    <span
      className={cn(
        'tabular-nums',
        changePercent > 0 ? 'text-up' : changePercent < 0 ? 'text-down' : null,
      )}
    >
      {changePercent > 0 ? '+' : ''}
      {changePercent.toFixed(2)}%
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
    <div className="flex min-h-12 flex-wrap items-center gap-x-5 gap-y-1 border-b px-3 py-2">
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
            {t('trading.ticker.maker')}: {(fees.makerBps / 100).toFixed(3)}%
          </p>
          <p className="tabular-nums">
            {t('trading.ticker.taker')}: {(fees.takerBps / 100).toFixed(3)}%
          </p>
        </TooltipContent>
      </Tooltip>
    </TooltipProvider>
  )
}

export type { PairTicker }
