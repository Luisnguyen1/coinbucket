import {
  Activity,
  BarChart3,
  Coins,
  Gauge,
  Layers,
  Minus,
  RefreshCw,
  ShieldAlert,
  TrendingDown,
  TrendingUp,
} from 'lucide-react'
import { useTranslation } from 'react-i18next'

import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { EMPTY, useFormat } from '@/lib/format'
import type { CandleInterval } from '@/lib/api/types'
import { cn } from '@/lib/utils'

import type { CoinAnalysisDto, TrendSignal } from '../types'
import { useCoinAnalysis } from '../use-analysis-queries'

const TREND_BADGE_VARIANT: Record<TrendSignal, 'up' | 'down' | 'secondary'> = {
  strong_bullish: 'up',
  bullish: 'up',
  neutral: 'secondary',
  bearish: 'down',
  strong_bearish: 'down',
}

/** Shared trend-signal badge used across coin details, comparison table, and AI references. */
export function TrendSignalBadge({ signal }: { signal: TrendSignal }) {
  const { t } = useTranslation()
  const Icon =
    signal === 'strong_bullish' || signal === 'bullish'
      ? TrendingUp
      : signal === 'strong_bearish' || signal === 'bearish'
        ? TrendingDown
        : Minus

  return (
    <Badge variant={TREND_BADGE_VARIANT[signal] ?? 'secondary'}>
      <Icon aria-hidden className="size-3" />
      {t(`market.analysis.trend_${signal}`)}
    </Badge>
  )
}

function formatRatio(value: number | null | undefined, digits = 2): string {
  if (value == null || !Number.isFinite(value)) return EMPTY
  return value.toFixed(digits)
}

function formatMacdNumber(value: number | null | undefined): string {
  if (value == null || !Number.isFinite(value)) return EMPTY
  const abs = Math.abs(value)
  if (abs >= 100) return value.toFixed(2)
  if (abs >= 1) return value.toFixed(3)
  return value.toFixed(5)
}

function CompositeScoreBar({ score }: { score: number }) {
  const clamped = Math.max(-100, Math.min(100, score))
  const markerPct = ((clamped + 100) / 200) * 100
  const isPositive = clamped > 5
  const isNegative = clamped < -5

  return (
    <div className="flex flex-col gap-1.5">
      <div className="relative h-2.5 w-full overflow-hidden rounded-full bg-muted">
        {/* Subtle bearish/bullish halves */}
        <div aria-hidden className="absolute inset-y-0 left-0 w-1/2 bg-down/15" />
        <div aria-hidden className="absolute inset-y-0 right-0 w-1/2 bg-up/15" />
        {/* Active bar from center */}
        {clamped >= 0 ? (
          <div
            aria-hidden
            className="absolute inset-y-0 left-1/2 w-1/2 origin-left bg-up/70 transition-transform duration-300 motion-reduce:transition-none"
            style={{ transform: `scaleX(${clamped / 100})` }}
          />
        ) : (
          <div
            aria-hidden
            className="absolute inset-y-0 right-1/2 w-1/2 origin-right bg-down/70 transition-transform duration-300 motion-reduce:transition-none"
            style={{ transform: `scaleX(${Math.abs(clamped) / 100})` }}
          />
        )}
        {/* Center zero tick */}
        <div aria-hidden className="absolute inset-y-0 left-1/2 w-px -translate-x-1/2 bg-border" />
        {/* Indicator dot */}
        <div
          aria-hidden
          className={cn(
            'absolute top-1/2 size-3 -translate-x-1/2 -translate-y-1/2 rounded-full ring-2 ring-background transition-transform duration-300 motion-reduce:transition-none',
            isPositive ? 'bg-up' : isNegative ? 'bg-down' : 'bg-primary',
          )}
          style={{ left: `${markerPct}%` }}
        />
      </div>
      <div className="flex justify-between text-[11px] text-muted-foreground tabular-nums">
        <span>-100</span>
        <span>0</span>
        <span>+100</span>
      </div>
    </div>
  )
}

function RsiZoneBar({ rsi }: { rsi: number | null }) {
  const value = rsi == null || !Number.isFinite(rsi) ? null : Math.max(0, Math.min(100, rsi))

  return (
    <div className="flex flex-col gap-1">
      <div className="relative h-2 w-full overflow-hidden rounded-full bg-muted">
        <div aria-hidden className="absolute inset-y-0 left-0 w-[30%] bg-up/25" />
        <div aria-hidden className="absolute inset-y-0 left-[30%] w-[40%] bg-muted-foreground/15" />
        <div aria-hidden className="absolute inset-y-0 right-0 w-[30%] bg-down/25" />
        {value != null && (
          <div
            aria-hidden
            className={cn(
              'absolute top-1/2 size-2.5 -translate-x-1/2 -translate-y-1/2 rounded-full ring-2 ring-card',
              value <= 30 ? 'bg-up' : value >= 70 ? 'bg-down' : 'bg-primary',
            )}
            style={{ left: `${value}%` }}
          />
        )}
      </div>
      <div className="flex justify-between text-[10px] text-muted-foreground tabular-nums">
        <span>0</span>
        <span>30</span>
        <span>70</span>
        <span>100</span>
      </div>
    </div>
  )
}

function SupportResistanceBar({
  priceValue,
  support,
  resistance,
}: {
  priceValue: number
  support: number | null
  resistance: number | null
}) {
  if (
    support == null ||
    resistance == null ||
    !Number.isFinite(support) ||
    !Number.isFinite(resistance) ||
    resistance <= support
  ) {
    return null
  }
  const pct = Math.max(0, Math.min(100, ((priceValue - support) / (resistance - support)) * 100))

  return (
    <div className="relative mt-1 h-1.5 w-full overflow-hidden rounded-full bg-muted">
      <div
        aria-hidden
        className="absolute inset-y-0 left-0 rounded-full bg-primary/50"
        style={{ width: `${pct}%` }}
      />
      <div
        aria-hidden
        className="absolute top-1/2 size-2.5 -translate-x-1/2 -translate-y-1/2 rounded-full bg-primary ring-2 ring-card"
        style={{ left: `${pct}%` }}
      />
    </div>
  )
}

/** True when at least one of the values is a usable finite number. */
function hasFinite(...values: Array<number | null | undefined>): boolean {
  return values.some((value) => value != null && Number.isFinite(value))
}

/** Display labels for the factor keys the analysis API can return. */
const FACTOR_LABEL_KEYS: Record<
  string,
  | 'market.analysis.rsi14'
  | 'market.analysis.macd'
  | 'market.analysis.momentum24h'
  | 'market.analysis.liquidityRatio'
> = {
  rsi14: 'market.analysis.rsi14',
  macd: 'market.analysis.macd',
  momentum_24h: 'market.analysis.momentum24h',
  liquidity: 'market.analysis.liquidityRatio',
}

export function IndicatorPanel({
  slug,
  symbol,
  interval,
}: {
  slug: string
  symbol: string
  interval: CandleInterval
}) {
  const { t } = useTranslation()
  const { price, compactCurrency, compactNumber, percent, relativeTime } = useFormat()
  const analysis = useCoinAnalysis(slug, interval)

  if (analysis.isLoading && !analysis.data) {
    return (
      <Card aria-busy>
        <CardHeader>
          <Skeleton className="h-5 w-56" />
          <Skeleton className="h-4 w-72" />
        </CardHeader>
        <CardContent className="grid gap-4 md:grid-cols-3">
          <Skeleton className="h-52 rounded-lg" />
          <Skeleton className="h-52 rounded-lg" />
          <Skeleton className="h-52 rounded-lg" />
        </CardContent>
      </Card>
    )
  }

  if (analysis.isError || !analysis.data) {
    return (
      <Card>
        <CardHeader className="flex-row flex-wrap items-center justify-between gap-2">
          <div>
            <CardTitle>{t('market.analysis.title')}</CardTitle>
            <CardDescription>{t('market.analysis.insufficientData')}</CardDescription>
          </div>
          <Button variant="outline" size="sm" onClick={() => void analysis.refetch()}>
            <RefreshCw aria-hidden className="size-3.5" />
            {t('market.errorRetry')}
          </Button>
        </CardHeader>
      </Card>
    )
  }

  const data: CoinAnalysisDto = analysis.data
  const { technical, quantitative, fundamental } = data
  const upperSymbol = symbol.toUpperCase()
  const supplyPct =
    fundamental.circulatingSupplyPct != null
      ? Math.max(0, Math.min(100, fundamental.circulatingSupplyPct))
      : null
  /** One readable empty marker instead of a lone dash (PICKS #9). */
  const noData = t('common.noData')
  const priceOr = (value: number | null | undefined) =>
    value == null || !Number.isFinite(value) ? noData : price(value)
  /** Raw enum tokens from the API become display strings (PICKS #6). */
  const factorText = (valueText: string) =>
    valueText.replace(/\b(insufficient_data|moderate|high|low)\b/gi, (token) => {
      switch (token.toLowerCase()) {
        case 'insufficient_data':
          return t('market.analysis.notEnoughData')
        case 'moderate':
          return t('market.analysis.liquidityModerate')
        case 'high':
          return t('market.analysis.liquidityHigh')
        default:
          return t('market.analysis.liquidityLow')
      }
    })
  const showOscillators = hasFinite(technical.rsi14, technical.macdLine, technical.macdHistogram)
  const showMovingAverages = hasFinite(
    technical.sma7,
    technical.sma25,
    technical.ema12,
    technical.ema26,
    technical.bollingerPercentB,
    technical.bollingerBandwidthPct,
  )
  const showQuantitative = hasFinite(
    quantitative.periodReturnPct,
    quantitative.annualizedVolatilityPct,
    quantitative.maxDrawdownPct,
    quantitative.sharpeLikeRatio,
  )

  return (
    <Card className="enter-up enter-delay-2">
      <CardHeader className="flex-row flex-wrap items-start justify-between gap-4 border-b pb-4">
        <div className="flex flex-col gap-1">
          <div className="flex flex-wrap items-center gap-2">
            <CardTitle className="flex items-center gap-2">
              <Gauge aria-hidden className="size-4 text-link" />
              {t('market.analysis.title')}
            </CardTitle>
            <Badge variant="outline" className="tabular-nums">
              {data.interval} · {data.candleCount}
            </Badge>
          </div>
          <CardDescription>
            {t('market.analysis.subtitle')} · {relativeTime(data.computedAt)}
          </CardDescription>
        </div>

        <div className="flex flex-wrap items-center gap-3">
          <div className="flex items-center gap-2.5 rounded-lg border bg-background/60 px-3 py-1.5">
            <span className="text-xs text-muted-foreground">
              {t('market.analysis.compositeScore')}
            </span>
            <span
              className={cn(
                'text-base font-semibold tabular-nums',
                data.compositeScore > 5
                  ? 'text-up'
                  : data.compositeScore < -5
                    ? 'text-down'
                    : 'text-foreground',
              )}
            >
              {data.compositeScore > 0 ? `+${data.compositeScore}` : data.compositeScore}
            </span>
            <TrendSignalBadge signal={data.trendSignal} />
          </div>
        </div>
      </CardHeader>

      <CardContent className="flex flex-col gap-6 pt-1">
        {/* Composite score bar */}
        <CompositeScoreBar score={data.compositeScore} />

        {/* 3 metric pillars */}
        <div className="grid gap-4 lg:grid-cols-3">
          {/* Technical */}
          <section className="flex flex-col gap-3 rounded-lg border bg-background/40 p-4">
            <div className="flex items-center gap-2 text-sm font-semibold">
              <Activity aria-hidden className="size-4 text-link" />
              <span>{t('analyst.methodologies.technical')}</span>
            </div>

            {showOscillators ? (
              <>
                {/* RSI 14 */}
                <div className="flex flex-col gap-1.5 rounded-md border bg-card p-3">
                  <div className="flex items-center justify-between gap-2">
                    <span className="text-xs text-muted-foreground">
                      {t('market.analysis.rsi14')}
                    </span>
                    <div className="flex items-center gap-1.5">
                      <span className="text-sm font-semibold tabular-nums">
                        {technical.rsi14 != null ? formatRatio(technical.rsi14, 1) : noData}
                      </span>
                      {technical.rsi14 != null &&
                        technical.rsiSignal &&
                        technical.rsiSignal !== 'insufficient_data' && (
                          <Badge
                            variant={
                              technical.rsiSignal === 'oversold'
                                ? 'up'
                                : technical.rsiSignal === 'overbought'
                                  ? 'down'
                                  : 'secondary'
                            }
                          >
                            {technical.rsiSignal === 'oversold'
                              ? t('market.analysis.rsiOversold')
                              : technical.rsiSignal === 'overbought'
                                ? t('market.analysis.rsiOverbought')
                                : t('market.analysis.rsiNeutral')}
                          </Badge>
                        )}
                    </div>
                  </div>
                  {technical.rsi14 != null && <RsiZoneBar rsi={technical.rsi14} />}
                </div>

                {/* MACD */}
                <div className="flex flex-col gap-2 rounded-md border bg-card p-3">
                  <div className="flex items-center justify-between gap-2">
                    <span className="text-xs text-muted-foreground">
                      {t('market.analysis.macd')}
                    </span>
                    {technical.macdState &&
                      technical.macdState !== 'insufficient_data' && (
                        <Badge
                          variant={
                            technical.macdState.toLowerCase().includes('bull')
                              ? 'up'
                              : technical.macdState.toLowerCase().includes('bear')
                                ? 'down'
                                : 'secondary'
                          }
                        >
                          {technical.macdState.toLowerCase().includes('bull')
                            ? t('market.analysis.macdBullish')
                            : technical.macdState.toLowerCase().includes('bear')
                              ? t('market.analysis.macdBearish')
                              : t('market.analysis.macdNeutral')}
                        </Badge>
                      )}
                  </div>
                  {hasFinite(
                    technical.macdLine,
                    technical.macdSignal,
                    technical.macdHistogram,
                  ) ? (
                    <div className="grid grid-cols-3 gap-2 text-xs tabular-nums">
                      <div>
                        <div className="text-muted-foreground">MACD</div>
                        <div className="font-medium">
                          {technical.macdLine != null
                            ? formatMacdNumber(technical.macdLine)
                            : noData}
                        </div>
                      </div>
                      <div>
                        <div className="text-muted-foreground">Signal</div>
                        <div className="font-medium">
                          {technical.macdSignal != null
                            ? formatMacdNumber(technical.macdSignal)
                            : noData}
                        </div>
                      </div>
                      <div>
                        <div className="text-muted-foreground">Hist</div>
                        <div
                          className={cn(
                            'font-medium',
                            (technical.macdHistogram ?? 0) > 0
                              ? 'text-up'
                              : (technical.macdHistogram ?? 0) < 0
                                ? 'text-down'
                                : '',
                          )}
                        >
                          {technical.macdHistogram != null
                            ? formatMacdNumber(technical.macdHistogram)
                            : noData}
                        </div>
                      </div>
                    </div>
                  ) : (
                    <p className="text-xs text-muted-foreground">{noData}</p>
                  )}
                </div>
              </>
            ) : null}

            {/* Moving Averages & Bollinger */}
            {showMovingAverages ? (
              <div className="grid grid-cols-2 gap-px overflow-hidden rounded-md border bg-border">
                <div className="bg-card px-3 py-2">
                  <div className="text-[11px] text-muted-foreground">
                    {t('market.analysis.sma7')} / {t('market.analysis.sma25')}
                  </div>
                  <div className="text-xs font-medium tabular-nums">
                    {priceOr(technical.sma7)} / {priceOr(technical.sma25)}
                  </div>
                </div>
                <div className="bg-card px-3 py-2">
                  <div className="text-[11px] text-muted-foreground">
                    {t('market.analysis.ema12')} / {t('market.analysis.ema26')}
                  </div>
                  <div className="text-xs font-medium tabular-nums">
                    {priceOr(technical.ema12)} / {priceOr(technical.ema26)}
                  </div>
                </div>
                <div className="bg-card px-3 py-2">
                  <div className="text-[11px] text-muted-foreground">
                    {t('market.analysis.percentB')}
                  </div>
                  <div className="text-xs font-medium tabular-nums">
                    {technical.bollingerPercentB != null
                      ? `${(technical.bollingerPercentB * 100).toFixed(1)}%`
                      : noData}
                  </div>
                </div>
                <div className="bg-card px-3 py-2">
                  <div className="text-[11px] text-muted-foreground">
                    {t('market.analysis.bandwidth')}
                  </div>
                  <div className="text-xs font-medium tabular-nums">
                    {technical.bollingerBandwidthPct != null
                      ? `${technical.bollingerBandwidthPct.toFixed(2)}%`
                      : noData}
                  </div>
                </div>
              </div>
            ) : null}

            {!showOscillators && !showMovingAverages && (
              <p className="rounded-md border border-dashed px-3 py-4 text-xs text-muted-foreground">
                {noData}
              </p>
            )}

            {/* Support / Resistance */}
            <div className="flex flex-col gap-1.5 rounded-md border bg-card p-3">
              <div className="flex items-center justify-between text-xs text-muted-foreground">
                <span>{t('market.analysis.support')}</span>
                <span>{t('market.analysis.resistance')}</span>
              </div>
              <div className="flex items-center justify-between text-xs font-medium tabular-nums">
                <span className="text-up">{priceOr(technical.supportLevel)}</span>
                <span className="text-down">{priceOr(technical.resistanceLevel)}</span>
              </div>
              <SupportResistanceBar
                priceValue={data.price}
                support={technical.supportLevel}
                resistance={technical.resistanceLevel}
              />
            </div>
          </section>

          {/* Quantitative Risk */}
          <section className="flex flex-col gap-3 rounded-lg border bg-background/40 p-4">
            <div className="flex items-center gap-2 text-sm font-semibold">
              <ShieldAlert aria-hidden className="size-4 text-link" />
              <span>{t('market.analysis.compositeScore')}</span>
            </div>

            {showQuantitative ? (
              <div className="grid grid-cols-1 gap-px overflow-hidden rounded-md border bg-border sm:grid-cols-2 lg:grid-cols-1">
                <div className="flex items-center justify-between bg-card px-3.5 py-3">
                  <span className="text-xs text-muted-foreground">
                    {t('market.analysis.periodReturn')}
                  </span>
                  <span
                    className={cn(
                      'text-sm font-semibold tabular-nums',
                      (quantitative.periodReturnPct ?? 0) > 0
                        ? 'text-up'
                        : (quantitative.periodReturnPct ?? 0) < 0
                          ? 'text-down'
                          : '',
                    )}
                  >
                    {quantitative.periodReturnPct != null
                      ? percent(quantitative.periodReturnPct)
                      : noData}
                  </span>
                </div>

                <div className="flex items-center justify-between bg-card px-3.5 py-3">
                  <span className="text-xs text-muted-foreground">
                    {t('market.analysis.volatility')}
                  </span>
                  <span className="text-sm font-semibold tabular-nums">
                    {quantitative.annualizedVolatilityPct != null
                      ? `${quantitative.annualizedVolatilityPct.toFixed(2)}%`
                      : noData}
                  </span>
                </div>

                <div className="flex items-center justify-between bg-card px-3.5 py-3">
                  <span className="text-xs text-muted-foreground">
                    {t('market.analysis.maxDrawdown')}
                  </span>
                  <span className="text-sm font-semibold text-down tabular-nums">
                    {quantitative.maxDrawdownPct != null
                      ? `${quantitative.maxDrawdownPct.toFixed(2)}%`
                      : noData}
                  </span>
                </div>

                <div className="flex items-center justify-between bg-card px-3.5 py-3">
                  <span className="text-xs text-muted-foreground">
                    {t('market.analysis.sharpe')}
                  </span>
                  <span
                    className={cn(
                      'text-sm font-semibold tabular-nums',
                      (quantitative.sharpeLikeRatio ?? 0) > 0
                        ? 'text-up'
                        : (quantitative.sharpeLikeRatio ?? 0) < 0
                          ? 'text-down'
                          : '',
                    )}
                  >
                    {quantitative.sharpeLikeRatio != null
                      ? formatRatio(quantitative.sharpeLikeRatio, 2)
                      : noData}
                  </span>
                </div>
              </div>
            ) : (
              <p className="rounded-md border border-dashed px-3 py-4 text-xs text-muted-foreground">
                {noData}
              </p>
            )}

            <div className="mt-auto rounded-md border bg-card px-3.5 py-2.5 text-xs text-muted-foreground">
              <div className="flex items-center justify-between">
                <span>{t('market.analysis.bollinger')}</span>
                <span className="font-medium text-foreground tabular-nums">
                  {technical.bollingerLower != null && technical.bollingerUpper != null
                    ? `${price(technical.bollingerLower)} đến ${price(technical.bollingerUpper)}`
                    : noData}
                </span>
              </div>
            </div>
          </section>

          {/* Fundamental & Tokenomics */}
          <section className="flex flex-col gap-3 rounded-lg border bg-background/40 p-4">
            <div className="flex items-center gap-2 text-sm font-semibold">
              <Layers aria-hidden className="size-4 text-link" />
              <span>{t('analyst.methodologies.fundamental')}</span>
            </div>

            <div className="grid grid-cols-1 gap-px overflow-hidden rounded-md border bg-border">
              <div className="flex items-center justify-between bg-card px-3.5 py-3">
                <span className="flex items-center gap-1.5 text-xs text-muted-foreground">
                  <BarChart3 aria-hidden className="size-3.5" />
                  {t('market.analysis.liquidityRatio')}
                </span>
                <div className="flex items-center gap-1.5">
                  <span className="text-sm font-semibold tabular-nums">
                    {fundamental.liquidityRatioPct != null
                      ? `${fundamental.liquidityRatioPct.toFixed(2)}%`
                      : noData}
                  </span>
                  {fundamental.liquidityTier &&
                    fundamental.liquidityTier !== 'insufficient_data' && (
                      <Badge variant="outline">
                        {fundamental.liquidityTier.toLowerCase() === 'high'
                          ? t('market.analysis.liquidityHigh')
                          : fundamental.liquidityTier.toLowerCase() === 'moderate'
                            ? t('market.analysis.liquidityModerate')
                            : fundamental.liquidityTier.toLowerCase() === 'low'
                              ? t('market.analysis.liquidityLow')
                              : fundamental.liquidityTier}
                      </Badge>
                    )}
                </div>
              </div>

              <div className="flex flex-col gap-1.5 bg-card px-3.5 py-3">
                <div className="flex items-center justify-between text-xs">
                  <span className="flex items-center gap-1.5 text-muted-foreground">
                    <Coins aria-hidden className="size-3.5" />
                    {t('market.analysis.supplyProgress')}
                  </span>
                  <span className="font-semibold tabular-nums">
                    {supplyPct != null ? `${supplyPct.toFixed(1)}%` : noData}
                  </span>
                </div>
                {supplyPct != null ? (
                  <>
                    <div className="h-1.5 w-full overflow-hidden rounded-full bg-muted">
                      <div
                        aria-hidden
                        className="h-full rounded-full bg-primary"
                        style={{ width: `${supplyPct}%` }}
                      />
                    </div>
                    <div className="flex justify-between text-[11px] text-muted-foreground tabular-nums">
                      <span>
                        {fundamental.circulatingSupply != null
                          ? compactNumber(fundamental.circulatingSupply)
                          : noData}{' '}
                        {fundamental.circulatingSupply != null && upperSymbol}
                      </span>
                      <span>
                        {fundamental.maxSupply == null
                          ? '∞'
                          : `${compactNumber(fundamental.maxSupply)} ${upperSymbol}`}
                      </span>
                    </div>
                  </>
                ) : null}
              </div>

              <div className="flex items-center justify-between bg-card px-3.5 py-3">
                <span className="text-xs text-muted-foreground">
                  {t('market.analysis.fdvRatio')}
                </span>
                <span className="text-sm font-medium tabular-nums">
                  {fundamental.fdv != null ? compactCurrency(fundamental.fdv) : noData}
                  {fundamental.fdv != null &&
                    fundamental.fdvToMcapRatio != null &&
                    ` (${fundamental.fdvToMcapRatio.toFixed(2)}x)`}
                </span>
              </div>

              <div className="flex items-center justify-between bg-card px-3.5 py-3">
                <span className="text-xs text-muted-foreground">
                  {t('market.analysis.athDrawdown')}
                </span>
                <span className="text-sm font-semibold text-down tabular-nums">
                  {fundamental.athDrawdownPct != null
                    ? `${fundamental.athDrawdownPct.toFixed(2)}%`
                    : noData}
                </span>
              </div>
            </div>
          </section>
        </div>

        {/* Evidence & underlying metrics: a two-column table instead of a tag strip (PICKS #6). */}
        {data.factors.length > 0 && (
          <div className="flex flex-col gap-2">
            <h3 className="text-xs font-semibold text-muted-foreground">
              {t('analyst.evidenceTitle')}
            </h3>
            <div className="overflow-hidden rounded-lg border">
              <table className="w-full text-sm">
                <thead>
                  <tr className="border-b bg-muted/40 text-xs text-muted-foreground">
                    <th scope="col" className="px-3 py-2 text-left font-medium">
                      {t('market.analysis.factorName')}
                    </th>
                    <th scope="col" className="px-3 py-2 text-right font-medium">
                      {t('market.analysis.factorValue')}
                    </th>
                  </tr>
                </thead>
                <tbody>
                  {data.factors.map((factor) => {
                    const labelKey = FACTOR_LABEL_KEYS[factor.key]
                    return (
                      <tr key={factor.key} className="border-b last:border-0">
                        <td className="px-3 py-2 text-muted-foreground">
                          {labelKey ? t(labelKey) : factor.label}
                        </td>
                        <td className="px-3 py-2 text-right font-medium tabular-nums">
                          {factorText(factor.valueText)}
                        </td>
                      </tr>
                    )
                  })}
                </tbody>
              </table>
            </div>
          </div>
        )}
      </CardContent>
    </Card>
  )
}
