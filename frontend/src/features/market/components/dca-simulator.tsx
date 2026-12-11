import { CalendarClock, Info } from 'lucide-react'
import { useMemo, useState } from 'react'
import { useTranslation } from 'react-i18next'

import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import type { Candle } from '@/lib/api/types'
import { useFormat } from '@/lib/format'
import { cn } from '@/lib/utils'

import { PriceChange } from './price-change'

const STEP_AMOUNTS_USD = [50, 100, 500, 1000] as const
const STEP_INTERVALS = [1, 4, 7, 14, 24] as const

export type DcaSimulatorCoin = {
  slug: string
  symbol: string
  name: string
  price: number
}

type DcaResult = {
  stepsCount: number
  totalInvestedUsd: number
  accumulatedCoins: number
  avgCostUsd: number
  currentValueUsd: number
  roiPct: number
}

function computeDca(
  candles: Candle[],
  amountPerStepUsd: number,
  stepInterval: number,
  livePriceUsd: number,
): DcaResult | null {
  const valid = [...candles]
    .filter((c) => Number.isFinite(c.close) && c.close > 0)
    .sort((a, b) => a.time - b.time)

  if (valid.length < 2) return null

  const sampled: Candle[] = []
  for (let i = 0; i < valid.length; i += stepInterval) {
    const candle = valid[i]
    if (candle) sampled.push(candle)
  }
  if (sampled.length === 0) return null

  const stepsCount = sampled.length
  const totalInvestedUsd = stepsCount * amountPerStepUsd
  const accumulatedCoins = sampled.reduce((sum, c) => sum + amountPerStepUsd / c.close, 0)
  const avgCostUsd = accumulatedCoins > 0 ? totalInvestedUsd / accumulatedCoins : 0
  const lastCandle = valid[valid.length - 1]
  const referencePrice = livePriceUsd > 0 ? livePriceUsd : (lastCandle?.close ?? 0)
  const currentValueUsd = accumulatedCoins * referencePrice
  const roiPct =
    totalInvestedUsd > 0 ? ((currentValueUsd - totalInvestedUsd) / totalInvestedUsd) * 100 : 0

  return {
    stepsCount,
    totalInvestedUsd,
    accumulatedCoins,
    avgCostUsd,
    currentValueUsd,
    roiPct,
  }
}

/**
 * Historical Dollar-Cost Averaging (DCA) backtester over the currently loaded candle series.
 * Purely analytical/research simulation.
 */
export function DcaSimulator({
  coin,
  candles,
}: {
  coin: DcaSimulatorCoin
  candles: Candle[] | undefined
}) {
  const { t } = useTranslation()
  const { price, number } = useFormat()
  const [amountUsd, setAmountUsd] = useState<number>(100)
  const [stepInterval, setStepInterval] = useState<number>(7)

  const symbol = coin.symbol.toUpperCase()
  const result = useMemo(
    () => (candles ? computeDca(candles, amountUsd, stepInterval, coin.price) : null),
    [candles, amountUsd, stepInterval, coin.price],
  )

  return (
    <Card className="enter-up">
      <CardHeader className="flex-row flex-wrap items-start justify-between gap-3">
        <div className="flex flex-col gap-1">
          <CardTitle className="flex items-center gap-2 text-base">
            <CalendarClock aria-hidden className="size-4 text-primary" />
            {t('market.dca.title')}
          </CardTitle>
          <CardDescription>{t('market.dca.subtitle')}</CardDescription>
        </div>
      </CardHeader>

      <CardContent className="flex flex-col gap-4">
        {/* Controls: USD per step & candle step interval */}
        <div className="flex flex-wrap items-center justify-between gap-3">
          <div className="flex flex-wrap items-center gap-2">
            <span className="text-xs font-medium text-muted-foreground">
              {t('market.dca.amountPerStep')}
            </span>
            <div className="inline-flex rounded-lg border bg-muted/40 p-0.5">
              {STEP_AMOUNTS_USD.map((amt) => {
                const active = amountUsd === amt
                return (
                  <button
                    key={amt}
                    type="button"
                    aria-pressed={active}
                    onClick={() => setAmountUsd(amt)}
                    className={cn(
                      'rounded-md px-2.5 py-1 text-xs font-medium tabular-nums transition-colors',
                      active
                        ? 'bg-primary text-primary-foreground'
                        : 'text-muted-foreground hover:text-foreground',
                    )}
                  >
                    ${amt}
                  </button>
                )
              })}
            </div>
          </div>

          <div className="flex flex-wrap items-center gap-2">
            <span className="text-xs font-medium text-muted-foreground">1 / N</span>
            <div className="inline-flex rounded-lg border bg-muted/40 p-0.5">
              {STEP_INTERVALS.map((n) => {
                const active = stepInterval === n
                return (
                  <button
                    key={n}
                    type="button"
                    aria-pressed={active}
                    onClick={() => setStepInterval(n)}
                    className={cn(
                      'rounded-md px-2.5 py-1 text-xs font-medium tabular-nums transition-colors',
                      active
                        ? 'bg-secondary text-foreground'
                        : 'text-muted-foreground hover:text-foreground',
                    )}
                  >
                    {n}
                  </button>
                )
              })}
            </div>
          </div>
        </div>

        {!result ? (
          <p className="rounded-lg border border-dashed px-4 py-8 text-center text-sm text-muted-foreground">
            {t('market.dca.insufficient')}
          </p>
        ) : (
          <div className="grid grid-cols-2 gap-px overflow-hidden rounded-lg border bg-border sm:grid-cols-3">
            <div className="flex flex-col gap-1 bg-card px-3.5 py-3">
              <span className="text-xs text-muted-foreground">{t('market.dca.stepsCount')}</span>
              <span className="text-sm font-semibold tabular-nums">
                {number(result.stepsCount)}
              </span>
            </div>
            <div className="flex flex-col gap-1 bg-card px-3.5 py-3">
              <span className="text-xs text-muted-foreground">{t('market.dca.totalInvested')}</span>
              <span className="text-sm font-semibold tabular-nums">
                {price(result.totalInvestedUsd)}
              </span>
            </div>
            <div className="flex flex-col gap-1 bg-card px-3.5 py-3">
              <span className="text-xs text-muted-foreground">
                {t('market.dca.accumulatedCoins')}
              </span>
              <span className="truncate text-sm font-semibold tabular-nums">
                {result.accumulatedCoins.toFixed(6)} {symbol}
              </span>
            </div>
            <div className="flex flex-col gap-1 bg-card px-3.5 py-3">
              <span className="text-xs text-muted-foreground">{t('market.dca.avgCost')}</span>
              <span className="text-sm font-semibold tabular-nums">{price(result.avgCostUsd)}</span>
            </div>
            <div className="flex flex-col gap-1 bg-card px-3.5 py-3">
              <span className="text-xs text-muted-foreground">{t('market.dca.currentValue')}</span>
              <span className="text-sm font-semibold tabular-nums">
                {price(result.currentValueUsd)}
              </span>
            </div>
            <div className="flex flex-col gap-1 bg-card px-3.5 py-3">
              <span className="text-xs text-muted-foreground">{t('market.dca.roi')}</span>
              <div>
                <PriceChange value={result.roiPct} />
              </div>
            </div>
          </div>
        )}

        <p className="flex items-start gap-2 text-xs leading-relaxed text-muted-foreground">
          <Info aria-hidden className="mt-0.5 size-3.5 shrink-0 text-primary" />
          <span>{t('market.dca.disclaimer')}</span>
        </p>
      </CardContent>
    </Card>
  )
}
