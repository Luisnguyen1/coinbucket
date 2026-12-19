import { createFileRoute, Link } from '@tanstack/react-router'
import {
  ArrowRight,
  Calculator,
  GitCompareArrows,
  Layers,
  Radar,
  RefreshCw,
  Sparkles,
  X,
} from 'lucide-react'
import {
  ColorType,
  CrosshairMode,
  LineSeries,
  createChart,
  type IChartApi,
  type ISeriesApi,
  type LineData,
  type UTCTimestamp,
} from 'lightweight-charts'
import { useEffect, useMemo, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'

import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select'
import { Skeleton } from '@/components/ui/skeleton'
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table'
import { CoinSearchPopover } from '@/features/analysis/components/coin-search-popover'
import { TrendSignalBadge } from '@/features/analysis/components/indicator-panel'
import { RadarScoreChart } from '@/features/analysis/components/radar-score-chart'
import type {
  AnalysisInterval,
  CoinAnalysisDto,
  ComparisonSeriesDto,
  CorrelationEntryDto,
} from '@/features/analysis/types'
import { useAiDrawer } from '@/features/analysis/use-ai-drawer'
import { useCoinComparison } from '@/features/analysis/use-analysis-queries'
import { CoinIcon } from '@/features/market/components/coin-icon'
import { EMPTY, formatPercent, useFormat, formatDecimal } from '@/lib/format'
import { localeOf } from '@/lib/i18n'
import { seriesColor } from '@/lib/series-colors'
import { seoMeta } from '@/lib/seo'
import { useThemeStore, type Theme } from '@/lib/theme'
import { cn } from '@/lib/utils'

const DEFAULT_COMPARE_SLUGS = ['bitcoin', 'ethereum', 'solana']
const MAX_COMPARE_COINS = 4
const INTERVALS: AnalysisInterval[] = ['15m', '1h', '4h', '1d']

const COMPARE_PRESETS: Array<{
  id: string
  labelKey: 'compare.presetTop3' | 'compare.presetLayer1' | 'compare.presetDeFiAi'
  slugs: string[]
}> = [
  {
    id: 'majors',
    labelKey: 'compare.presetTop3',
    slugs: ['bitcoin', 'ethereum', 'solana'],
  },
  {
    id: 'layer1',
    labelKey: 'compare.presetLayer1',
    slugs: ['ethereum', 'solana', 'cardano', 'avalanche-2'],
  },
  {
    id: 'defiAi',
    labelKey: 'compare.presetDeFiAi',
    slugs: ['solana', 'near', 'chainlink', 'polkadot'],
  },
]

const CHART_PALETTE: Record<
  Theme,
  { text: string; grid: string; crosshair: string; labelBg: string }
> = {
  dark: {
    text: '#848E9C',
    grid: 'rgba(255,255,255,0.06)',
    crosshair: 'rgba(132,142,156,0.5)',
    labelBg: '#2B3139',
  },
  light: {
    text: '#52525b',
    grid: 'rgba(0,0,0,0.06)',
    crosshair: 'rgba(82,82,91,0.4)',
    labelBg: '#ECEEF2',
  },
}

type CompareSearch = {
  coins?: string
  interval?: AnalysisInterval
}

function parseSlugs(coinsParam?: string): string[] {
  if (!coinsParam) return DEFAULT_COMPARE_SLUGS
  const parsed = Array.from(
    new Set(
      coinsParam
        .split(',')
        .map((s) => s.trim().toLowerCase())
        .filter(Boolean),
    ),
  ).slice(0, MAX_COMPARE_COINS)
  return parsed.length > 0 ? parsed : DEFAULT_COMPARE_SLUGS
}

export const Route = createFileRoute('/compare')({
  validateSearch: (search: Record<string, unknown>): CompareSearch => {
    const rawCoins = typeof search.coins === 'string' ? search.coins : undefined
    const rawInterval = search.interval
    const interval: AnalysisInterval =
      rawInterval === '15m' ||
      rawInterval === '1h' ||
      rawInterval === '4h' ||
      rawInterval === '1d'
        ? rawInterval
        : '1d'
    return {
      ...(rawCoins ? { coins: rawCoins } : {}),
      interval,
    }
  },
  head: () =>
    seoMeta({
      title: 'So sánh tiền mã hóa | CoinBucket',
      description:
        'So sánh hiệu suất chuẩn hóa, chỉ báo kỹ thuật, mức độ tương quan và mô phỏng vốn hóa giữa các đồng tiền mã hóa.',
    }),
  component: ComparePage,
})

type ChartMode = 'pctReturn' | 'base100'

function toUnixSeconds(time: number | string): UTCTimestamp {
  if (typeof time === 'number') return time as UTCTimestamp
  const ms = Date.parse(time)
  return Math.floor((Number.isFinite(ms) ? ms : Date.now()) / 1000) as UTCTimestamp
}

function ComparisonChart({
  series,
  mode,
  height = 360,
}: {
  series: ComparisonSeriesDto[]
  mode: ChartMode
  height?: number
}) {
  const containerRef = useRef<HTMLDivElement>(null)
  const chartRef = useRef<IChartApi | null>(null)
  const lineRefs = useRef<ISeriesApi<'Line'>[]>([])
  const theme = useThemeStore((s) => s.theme)
  // Axis date labels follow the UI language ("12 thg 12" vs "12 Dec").
  const { i18n } = useTranslation()
  const locale = localeOf(i18n.language)

  useEffect(() => {
    const container = containerRef.current
    if (!container) return

    const colors = CHART_PALETTE[theme]
    const chart = createChart(container, {
      autoSize: true,
      layout: {
        background: { type: ColorType.Solid, color: 'transparent' },
        attributionLogo: false,
        textColor: colors.text,
      },
      rightPriceScale: { borderVisible: false, scaleMargins: { top: 0.12, bottom: 0.12 } },
      localization: { locale },
      timeScale: { borderVisible: false, timeVisible: true, secondsVisible: false },
      grid: {
        vertLines: { color: colors.grid },
        horzLines: { color: colors.grid },
      },
      crosshair: {
        mode: CrosshairMode.Normal,
        vertLine: { color: colors.crosshair, labelBackgroundColor: colors.labelBg },
        horzLine: { color: colors.crosshair, labelBackgroundColor: colors.labelBg },
      },
    })
    chartRef.current = chart

    return () => {
      chart.remove()
      chartRef.current = null
      lineRefs.current = []
    }
  }, [theme, locale])

  useEffect(() => {
    const chart = chartRef.current
    if (!chart) return

    for (const existing of lineRefs.current) {
      chart.removeSeries(existing)
    }
    lineRefs.current = []

    series.forEach((item, index) => {
      const color = seriesColor(theme, index)
      const lineSeries = chart.addSeries(LineSeries, {
        color,
        lineWidth: 2,
        priceFormat:
          mode === 'pctReturn'
            ? { type: 'custom', formatter: (v: number) => `${v >= 0 ? '+' : ''}${formatDecimal(v, 2)}%` }
            : { type: 'price', precision: 2, minMove: 0.01 },
      })

      const points: LineData<UTCTimestamp>[] = [...item.points]
        .map((pt) => ({
          time: toUnixSeconds(pt.time),
          value: mode === 'pctReturn' ? pt.pctReturn : pt.base100,
        }))
        .sort((a, b) => a.time - b.time)

      lineSeries.setData(points)
      lineRefs.current.push(lineSeries)
    })

    chart.timeScale().fitContent()
  }, [series, mode, theme])

  return <div ref={containerRef} style={{ height }} className="w-full" />
}

function findBestIndex(
  coins: CoinAnalysisDto[],
  selector: (c: CoinAnalysisDto) => number | null | undefined,
  mode: 'max' | 'min',
): number | null {
  let bestIdx: number | null = null
  let bestVal: number | null = null

  coins.forEach((coin, idx) => {
    const val = selector(coin)
    if (val == null || !Number.isFinite(val)) return
    if (bestVal == null || (mode === 'max' ? val > bestVal : val < bestVal)) {
      bestVal = val
      bestIdx = idx
    }
  })

  return bestIdx
}

function getCorrelation(
  matrix: CorrelationEntryDto[],
  slugA: string,
  slugB: string,
): number | null {
  if (slugA === slugB) return 1
  const entry = matrix.find(
    (m) =>
      (m.slugA === slugA && m.slugB === slugB) ||
      (m.slugA === slugB && m.slugB === slugA),
  )
  return entry ? entry.correlation : null
}

function correlationCellClass(corr: number | null, isDiagonal: boolean): string {
  if (isDiagonal) return 'bg-muted/60 text-muted-foreground font-semibold'
  if (corr == null) return 'text-muted-foreground'
  if (corr >= 0.7) return 'bg-primary/15 text-foreground font-semibold'
  if (corr >= 0.3) return 'bg-primary/8 text-foreground font-medium'
  if (corr < 0) return 'bg-muted text-muted-foreground font-medium'
  return 'bg-muted/50 text-muted-foreground font-medium'
}

function WhatIfSimulator({ coins }: { coins: CoinAnalysisDto[] }) {
  const { t } = useTranslation()
  const { price, compactCurrency } = useFormat()

  const [slugA, setSlugA] = useState<string>(() => coins[1]?.slug ?? coins[0]?.slug ?? '')
  const [slugB, setSlugB] = useState<string>(() => coins[0]?.slug ?? '')

  // Keep selections valid when compared coins change.
  const effectiveSlugA = coins.some((c) => c.slug === slugA) ? slugA : (coins[1]?.slug ?? coins[0]?.slug ?? '')
  const effectiveSlugB = coins.some((c) => c.slug === slugB) ? slugB : (coins[0]?.slug ?? '')

  const coinA = coins.find((c) => c.slug === effectiveSlugA)
  const coinB = coins.find((c) => c.slug === effectiveSlugB)

  const simulation = useMemo(() => {
    if (!coinA || !coinB || !coinB.marketCap || coinB.marketCap <= 0 || coinA.price <= 0) {
      return null
    }
    const supply = coinA.fundamental.circulatingSupply
    let impliedPrice: number | null = null
    if (supply && supply > 0) {
      impliedPrice = coinB.marketCap / supply
    } else if (coinA.marketCap && coinA.marketCap > 0) {
      impliedPrice = (coinB.marketCap / coinA.marketCap) * coinA.price
    }
    if (impliedPrice == null || !Number.isFinite(impliedPrice)) return null
    const multiplier = impliedPrice / coinA.price
    return { impliedPrice, multiplier }
  }, [coinA, coinB])

  if (coins.length < 2) return null

  return (
    <Card>
      <CardHeader>
        <CardTitle className="flex items-center gap-2 text-base">
          <Calculator aria-hidden className="size-4 text-link" />
          {t('compare.simulatorTitle')}
        </CardTitle>
        <CardDescription>{t('compare.simulatorSubtitle')}</CardDescription>
      </CardHeader>
      <CardContent className="flex flex-col gap-4">
        <div className="flex flex-wrap items-center gap-3">
          <div className="flex items-center gap-2">
            <span className="text-xs text-muted-foreground">{t('compare.simulatorIf')}</span>
            <Select value={effectiveSlugA} onValueChange={setSlugA}>
              <SelectTrigger className="w-40">
                <SelectValue />
              </SelectTrigger>
              <SelectContent>
                {coins.map((c) => (
                  <SelectItem key={c.slug} value={c.slug}>
                    {c.symbol.toUpperCase()} ({c.name})
                  </SelectItem>
                ))}
              </SelectContent>
            </Select>
          </div>

          <ArrowRight aria-hidden className="size-4 text-muted-foreground" />

          <div className="flex items-center gap-2">
            <span className="text-xs text-muted-foreground">{t('compare.simulatorHadMcapOf')}</span>
            <Select value={effectiveSlugB} onValueChange={setSlugB}>
              <SelectTrigger className="w-40">
                <SelectValue />
              </SelectTrigger>
              <SelectContent>
                {coins.map((c) => (
                  <SelectItem key={c.slug} value={c.slug}>
                    {c.symbol.toUpperCase()} ({c.name})
                  </SelectItem>
                ))}
              </SelectContent>
            </Select>
          </div>
        </div>

        {simulation && coinA && coinB ? (
          <div className="flex flex-wrap items-center justify-between gap-4 rounded-lg border bg-background/60 px-4 py-3.5">
            <div className="text-sm leading-relaxed">
              <span className="font-semibold">{coinA.symbol.toUpperCase()}</span>{' '}
              {t('compare.simulatorHadMcapOf')}{' '}
              <span className="font-semibold">{coinB.symbol.toUpperCase()}</span>{' '}
              <span className="text-muted-foreground tabular-nums">
                ({compactCurrency(coinB.marketCap)})
              </span>
            </div>
            <div className="flex items-baseline gap-2.5 tabular-nums">
              <span className="text-xs text-muted-foreground">
                {t('compare.simulatorImpliedPrice')}:
              </span>
              <span className="text-xl font-semibold text-foreground">
                {price(simulation.impliedPrice)}
              </span>
              <Badge
                variant={simulation.multiplier >= 1 ? 'up' : 'down'}
                title={t('compare.simulatorMultiplier')}
              >
                {formatDecimal(simulation.multiplier, 2)}x
              </Badge>
            </div>
          </div>
        ) : (
          <p className="text-xs text-muted-foreground">{t('market.analysis.insufficientData')}</p>
        )}
      </CardContent>
    </Card>
  )
}

function ComparePage() {
  const { t } = useTranslation()
  const search = Route.useSearch()
  const navigate = Route.useNavigate()
  const { price, compactCurrency, percent } = useFormat()
  const openAiDrawer = useAiDrawer((s) => s.openWith)
  const theme = useThemeStore((s) => s.theme)

  const selectedSlugs = useMemo(() => parseSlugs(search.coins), [search.coins])
  const interval: AnalysisInterval = search.interval ?? '1h'
  const [chartMode, setChartMode] = useState<ChartMode>('pctReturn')

  const comparison = useCoinComparison(selectedSlugs, interval)

  const updateParams = (nextSlugs: string[], nextInterval: AnalysisInterval = interval) => {
    const normalized = Array.from(new Set(nextSlugs.map((s) => s.trim().toLowerCase()).filter(Boolean))).slice(
      0,
      MAX_COMPARE_COINS,
    )
    void navigate({
      search: {
        coins: normalized.length > 0 ? normalized.join(',') : DEFAULT_COMPARE_SLUGS.join(','),
        interval: nextInterval,
      },
      replace: true,
    })
  }

  const coins = comparison.data?.coins ?? []
  const series = comparison.data?.series ?? []
  const correlationMatrix = comparison.data?.correlationMatrix ?? []
  // A matrix of dashes is noise: when no pair has a value, say so once.
  const hasAnyCorrelation = coins.some((a, i) =>
    coins.some((b, j) => i !== j && getCorrelation(correlationMatrix, a.slug, b.slug) != null),
  )
  /** A row where every coin is "—" or flat "0,00%" carries no information: hide it. */
  const rowIsFlat = (values: Array<number | null | undefined>) =>
    values.length > 0 && values.every((value) => value == null || value === 0)
  const hiddenRows = {
    change24h: rowIsFlat(coins.map((c) => c.change24hPct)),
    volatility: rowIsFlat(coins.map((c) => c.quantitative.annualizedVolatilityPct)),
    maxDrawdown: rowIsFlat(coins.map((c) => c.quantitative.maxDrawdownPct)),
    sharpe: rowIsFlat(coins.map((c) => c.quantitative.sharpeLikeRatio)),
    rsi14: rowIsFlat(coins.map((c) => c.technical.rsi14)),
  }
  const hiddenMetricCount = Object.values(hiddenRows).filter(Boolean).length

  // Highlight indices for quantitative/fundamental matrix
  const bestMcapIdx = findBestIndex(coins, (c) => c.marketCap, 'max')
  const bestVolumeIdx = findBestIndex(coins, (c) => c.volume24h, 'max')
  const bestLiqIdx = findBestIndex(coins, (c) => c.fundamental.liquidityRatioPct, 'max')
  const bestReturnIdx = findBestIndex(coins, (c) => c.quantitative.periodReturnPct, 'max')
  const lowestVolIdx = findBestIndex(coins, (c) => c.quantitative.annualizedVolatilityPct, 'min')
  const smallestDdIdx = findBestIndex(coins, (c) => c.quantitative.maxDrawdownPct, 'max') // least negative
  const bestSharpeIdx = findBestIndex(coins, (c) => c.quantitative.sharpeLikeRatio, 'max')
  const bestScoreIdx = findBestIndex(coins, (c) => c.compositeScore, 'max')

  return (
    <div className="flex flex-col gap-6">
      {/* Page Header */}
      <header className="enter-up flex flex-wrap items-end justify-between gap-4">
        <div className="flex flex-col gap-1">
          <h1 className="flex items-center gap-2 text-2xl font-semibold tracking-tight">
            <GitCompareArrows aria-hidden className="size-6 text-link" />
            {t('compare.title')}
          </h1>
        </div>
        <Button
          type="button"
          onClick={() => openAiDrawer(selectedSlugs, 'comparative')}
        >
          <Sparkles aria-hidden className="size-4" />
          {t('compare.askAiCompare')}
        </Button>
      </header>

      {/* Coin Picker + Presets + Interval Bar */}
      <Card className="enter-up enter-delay-1 py-3.5">
        <CardContent className="flex flex-col gap-3">
          <div className="flex flex-wrap items-center justify-between gap-3">
            <div className="flex flex-wrap items-center gap-2">
              {selectedSlugs.map((slug, idx) => {
                const coinInfo = coins.find((c) => c.slug === slug)
                const color = seriesColor(theme, idx)
                return (
                  <Badge
                    key={slug}
                    variant="secondary"
                    className="gap-1.5 py-1 pr-1.5 pl-2.5 text-xs"
                  >
                    <span
                      aria-hidden
                      className="size-2 shrink-0 rounded-full"
                      style={{ backgroundColor: color }}
                    />
                    <CoinIcon
                      src={null}
                      symbol={coinInfo?.symbol ?? slug}
                      slug={slug}
                      className="size-4"
                    />
                    <span className="font-medium">
                      {coinInfo ? `${coinInfo.name} (${coinInfo.symbol.toUpperCase()})` : slug}
                    </span>
                    {selectedSlugs.length > 1 && (
                      <button
                        type="button"
                        aria-label={t('compare.removeCoin', { name: coinInfo?.name ?? slug })}
                        onClick={() =>
                          updateParams(selectedSlugs.filter((s) => s !== slug))
                        }
                        className="rounded-sm p-0.5 text-muted-foreground transition-colors hover:bg-background hover:text-foreground"
                      >
                        <X aria-hidden className="size-3" />
                      </button>
                    )}
                  </Badge>
                )
              })}

              <CoinSearchPopover
                selectedSlugs={selectedSlugs}
                maxCoins={MAX_COMPARE_COINS}
                onSelectSlug={(slug) => updateParams([...selectedSlugs, slug])}
                buttonLabel={t('analyst.addCoin')}
              />
              <span className="text-xs font-medium text-muted-foreground tabular-nums">
                {selectedSlugs.length}/{MAX_COMPARE_COINS}
              </span>
            </div>

            <div
              className="flex gap-0.5 rounded-lg border bg-muted/40 p-0.5"
              role="group"
              aria-label={t('market.coin.intervalLabel')}
            >
              {INTERVALS.map((iv) => (
                <button
                  key={iv}
                  type="button"
                  aria-pressed={iv === interval}
                  onClick={() => updateParams(selectedSlugs, iv)}
                  className={cn(
                    'h-8 rounded-md px-2.5 text-xs font-medium tabular-nums transition-colors',
                    iv === interval
                      ? 'bg-card text-foreground'
                      : 'text-muted-foreground hover:text-foreground',
                  )}
                >
                  {iv}
                </button>
              ))}
            </div>
          </div>

          {/* Preset pills */}
          <div className="flex flex-wrap items-center gap-2 border-t pt-2.5">
            <span className="text-xs text-muted-foreground">{t('compare.presetsLabel')}</span>
            {COMPARE_PRESETS.map((preset) => (
              <button
                key={preset.id}
                type="button"
                onClick={() => updateParams(preset.slugs)}
                className="rounded-md border bg-background/60 px-2.5 py-1.5 text-xs font-medium text-muted-foreground transition-colors hover:border-primary/40 hover:text-foreground"
              >
                {t(preset.labelKey)}
              </button>
            ))}
          </div>
        </CardContent>
      </Card>

      {comparison.isError ? (
        <Card>
          <CardContent className="flex flex-wrap items-center justify-between gap-3 py-6">
            <p className="text-sm text-destructive">{comparison.error.message}</p>
            <Button variant="outline" size="sm" onClick={() => void comparison.refetch()}>
              <RefreshCw aria-hidden className="size-3.5" />
              {t('market.errorRetry')}
            </Button>
          </CardContent>
        </Card>
      ) : comparison.isLoading && !comparison.data ? (
        <div className="flex flex-col gap-6" aria-busy>
          <Skeleton className="h-[420px] rounded-lg" />
          <Skeleton className="h-80 rounded-lg" />
        </div>
      ) : (
        <>
          {/* Multi-Coin Normalized Performance Chart */}
          <Card className="enter-up enter-delay-2">
            <CardHeader className="flex-row flex-wrap items-center justify-between gap-3">
              <div className="flex flex-col gap-1">
                <CardTitle>{t('compare.chartTitle')}</CardTitle>
                <div className="flex flex-wrap items-center gap-3 pt-1">
                  {series.map((s, idx) => {
                    const color = seriesColor(theme, idx)
                    const lastPt = s.points[s.points.length - 1]
                    const ret = lastPt?.pctReturn ?? null
                    return (
                      <div key={s.slug} className="flex items-center gap-1.5 text-xs tabular-nums">
                        <span
                          aria-hidden
                          className="h-0.5 w-3 rounded-full"
                          style={{ backgroundColor: color }}
                        />
                        <span className="font-semibold">{s.symbol.toUpperCase()}</span>
                        <span
                          className={cn(
                            'font-medium',
                            (ret ?? 0) > 0 ? 'text-up' : (ret ?? 0) < 0 ? 'text-down' : 'text-muted-foreground',
                          )}
                        >
                          {formatPercent(ret)}
                        </span>
                      </div>
                    )
                  })}
                </div>
              </div>

              <div
                className="flex gap-0.5 rounded-lg border bg-muted/40 p-0.5"
                role="group"
                aria-label={t('compare.chartTitle')}
              >
                <button
                  type="button"
                  aria-pressed={chartMode === 'pctReturn'}
                  onClick={() => setChartMode('pctReturn')}
                  className={cn(
                    'h-8 rounded-md px-2.5 text-xs font-medium transition-colors',
                    chartMode === 'pctReturn'
                      ? 'bg-card text-foreground'
                      : 'text-muted-foreground hover:text-foreground',
                  )}
                >
                  {t('compare.modePct')}
                </button>
                <button
                  type="button"
                  aria-pressed={chartMode === 'base100'}
                  onClick={() => setChartMode('base100')}
                  className={cn(
                    'h-8 rounded-md px-2.5 text-xs font-medium transition-colors',
                    chartMode === 'base100'
                      ? 'bg-card text-foreground'
                      : 'text-muted-foreground hover:text-foreground',
                  )}
                >
                  {t('compare.modeBase100')}
                </button>
              </div>
            </CardHeader>
            <CardContent className={cn(comparison.isFetching && 'opacity-70 transition-opacity')}>
              {series.length > 0 ? (
                <ComparisonChart series={series} mode={chartMode} />
              ) : (
                <p className="py-16 text-center text-sm text-muted-foreground">
                  {t('market.coin.noHistory')}
                </p>
              )}
            </CardContent>
          </Card>

          {/* 5-Axis Quantitative Radar Score Chart */}
          {coins.length >= 2 && (
            <Card>
              <CardHeader>
                <CardTitle className="flex items-center gap-2 text-base">
                  <Radar aria-hidden className="size-4 text-link" />
                  {t('compare.radarTitle')}
                </CardTitle>
              </CardHeader>
              <CardContent>
                <RadarScoreChart coins={coins} />
              </CardContent>
            </Card>
          )}

          {/* Side-by-Side Quantitative & Fundamental Matrix */}
          <Card>
            <CardHeader>
              <CardTitle className="flex items-center gap-2 text-base">
                <Layers aria-hidden className="size-4 text-link" />
                {t('compare.matrixTitle')}
              </CardTitle>
            </CardHeader>
            <CardContent>
              <Table className="max-md:[&_td]:px-1.5 max-md:[&_th]:px-1.5">
                <TableHeader>
                  <TableRow>
                    <TableHead className="sticky left-0 z-10 min-w-[5.5rem] bg-card max-md:border-r md:min-w-[180px]">
                      {t('compare.metricColumn')}
                    </TableHead>
                    {coins.map((c, idx) => (
                      <TableHead key={c.slug} className="text-right">
                        <Link
                          to="/coins/$slug"
                          params={{ slug: c.slug }}
                          className="inline-flex items-center justify-end gap-1.5 font-semibold text-foreground hover:text-link"
                        >
                          <span
                            aria-hidden
                            className="size-2 rounded-full"
                            style={{ backgroundColor: seriesColor(theme, idx) }}
                          />
                          <span>{c.symbol.toUpperCase()}</span>
                        </Link>
                      </TableHead>
                    ))}
                  </TableRow>
                </TableHeader>
                <TableBody className="tabular-nums">
                  <TableRow>
                    <TableCell className="sticky left-0 z-[1] bg-card text-xs whitespace-normal text-muted-foreground max-md:border-r">{t('compare.metrics.price')}</TableCell>
                    {coins.map((c) => (
                      <TableCell key={c.slug} className="text-right font-medium">
                        {price(c.price)}
                      </TableCell>
                    ))}
                  </TableRow>

                  {!hiddenRows.change24h && (
                    <TableRow>
                      <TableCell className="sticky left-0 z-[1] bg-card text-xs whitespace-normal text-muted-foreground max-md:border-r">{t('compare.metrics.change24h')}</TableCell>
                      {coins.map((c) => (
                        <TableCell
                          key={c.slug}
                          className={cn(
                            'text-right font-medium',
                            (c.change24hPct ?? 0) > 0
                              ? 'text-up'
                              : (c.change24hPct ?? 0) < 0
                                ? 'text-down'
                                : '',
                          )}
                        >
                          {percent(c.change24hPct)}
                        </TableCell>
                      ))}
                    </TableRow>
                  )}

                  <TableRow>
                    <TableCell className="sticky left-0 z-[1] bg-card text-xs whitespace-normal text-muted-foreground max-md:border-r">{t('compare.metrics.marketCap')}</TableCell>
                    {coins.map((c, idx) => (
                      <TableCell
                        key={c.slug}
                        className={cn(
                          'text-right',
                          idx === bestMcapIdx && 'bg-primary/10 font-semibold text-link',
                        )}
                      >
                        {compactCurrency(c.marketCap)}
                      </TableCell>
                    ))}
                  </TableRow>

                  <TableRow>
                    <TableCell className="sticky left-0 z-[1] bg-card text-xs whitespace-normal text-muted-foreground max-md:border-r">{t('compare.metrics.volume24h')}</TableCell>
                    {coins.map((c, idx) => (
                      <TableCell
                        key={c.slug}
                        className={cn(
                          'text-right',
                          idx === bestVolumeIdx && 'bg-primary/10 font-semibold text-link',
                        )}
                      >
                        {compactCurrency(c.volume24h)}
                      </TableCell>
                    ))}
                  </TableRow>

                  <TableRow>
                    <TableCell className="sticky left-0 z-[1] bg-card text-xs whitespace-normal text-muted-foreground max-md:border-r">{t('compare.metrics.liquidity')}</TableCell>
                    {coins.map((c, idx) => (
                      <TableCell
                        key={c.slug}
                        className={cn(
                          'text-right',
                          idx === bestLiqIdx && 'bg-primary/10 font-semibold',
                        )}
                      >
                        {c.fundamental.liquidityRatioPct != null
                          ? `${formatDecimal(c.fundamental.liquidityRatioPct, 2)}%`
                          : EMPTY}
                      </TableCell>
                    ))}
                  </TableRow>

                  <TableRow>
                    <TableCell className="sticky left-0 z-[1] bg-card text-xs whitespace-normal text-muted-foreground max-md:border-r">{t('compare.metrics.supplyCirculating')}</TableCell>
                    {coins.map((c) => (
                      <TableCell key={c.slug} className="text-right">
                        {c.fundamental.circulatingSupplyPct != null
                          ? `${formatDecimal(c.fundamental.circulatingSupplyPct, 1)}%`
                          : EMPTY}
                      </TableCell>
                    ))}
                  </TableRow>

                  <TableRow>
                    <TableCell className="sticky left-0 z-[1] bg-card text-xs whitespace-normal text-muted-foreground max-md:border-r">{t('compare.metrics.fdv')}</TableCell>
                    {coins.map((c) => (
                      <TableCell key={c.slug} className="text-right">
                        {compactCurrency(c.fundamental.fdv)}
                        {c.fundamental.fdvToMcapRatio != null &&
                          ` (${formatDecimal(c.fundamental.fdvToMcapRatio, 2)}x)`}
                      </TableCell>
                    ))}
                  </TableRow>

                  <TableRow>
                    <TableCell className="sticky left-0 z-[1] bg-card text-xs whitespace-normal text-muted-foreground max-md:border-r">{t('compare.metrics.athDrawdown')}</TableCell>
                    {coins.map((c) => (
                      <TableCell key={c.slug} className="text-right text-foreground">
                        {c.fundamental.athDrawdownPct != null
                          ? `${formatDecimal(c.fundamental.athDrawdownPct, 2)}%`
                          : EMPTY}
                      </TableCell>
                    ))}
                  </TableRow>

                  <TableRow>
                    <TableCell className="sticky left-0 z-[1] bg-card text-xs whitespace-normal text-muted-foreground max-md:border-r">{t('compare.metrics.periodReturn')}</TableCell>
                    {coins.map((c, idx) => (
                      <TableCell
                        key={c.slug}
                        className={cn(
                          'text-right font-medium',
                          (c.quantitative.periodReturnPct ?? 0) > 0 ? 'text-up' : 'text-down',
                          idx === bestReturnIdx && 'bg-up/10 font-semibold',
                        )}
                      >
                        {percent(c.quantitative.periodReturnPct)}
                      </TableCell>
                    ))}
                  </TableRow>

                  {!hiddenRows.volatility && (
                    <TableRow>
                      <TableCell className="sticky left-0 z-[1] bg-card text-xs whitespace-normal text-muted-foreground max-md:border-r">{t('compare.metrics.volatility')}</TableCell>
                      {coins.map((c, idx) => (
                        <TableCell
                          key={c.slug}
                          className={cn(
                            'text-right',
                            idx === lowestVolIdx && 'bg-primary/10 font-semibold',
                          )}
                        >
                          {c.quantitative.annualizedVolatilityPct != null
                            ? `${formatDecimal(c.quantitative.annualizedVolatilityPct, 2)}%`
                            : EMPTY}
                        </TableCell>
                      ))}
                    </TableRow>
                  )}

                  {!hiddenRows.maxDrawdown && (
                    <TableRow>
                      <TableCell className="sticky left-0 z-[1] bg-card text-xs whitespace-normal text-muted-foreground max-md:border-r">{t('compare.metrics.maxDrawdown')}</TableCell>
                      {coins.map((c, idx) => (
                        <TableCell
                          key={c.slug}
                          className={cn(
                            'text-right',
                            idx === smallestDdIdx && 'bg-primary/10 font-semibold',
                          )}
                        >
                          {c.quantitative.maxDrawdownPct != null
                            ? `${formatDecimal(c.quantitative.maxDrawdownPct, 2)}%`
                            : EMPTY}
                        </TableCell>
                      ))}
                    </TableRow>
                  )}

                  {!hiddenRows.sharpe && (
                    <TableRow>
                      <TableCell className="sticky left-0 z-[1] bg-card text-xs whitespace-normal text-muted-foreground max-md:border-r">{t('compare.metrics.sharpe')}</TableCell>
                      {coins.map((c, idx) => (
                        <TableCell
                          key={c.slug}
                          className={cn(
                            'text-right',
                            idx === bestSharpeIdx && 'bg-primary/10 font-semibold',
                          )}
                        >
                          {c.quantitative.sharpeLikeRatio != null
                            ? formatDecimal(c.quantitative.sharpeLikeRatio, 2)
                            : EMPTY}
                        </TableCell>
                      ))}
                    </TableRow>
                  )}

                  {!hiddenRows.rsi14 && (
                    <TableRow>
                      <TableCell className="sticky left-0 z-[1] bg-card text-xs whitespace-normal text-muted-foreground max-md:border-r">{t('compare.metrics.rsi14')}</TableCell>
                      {coins.map((c) => (
                        <TableCell key={c.slug} className="text-right">
                          {c.technical.rsi14 != null ? formatDecimal(c.technical.rsi14, 1) : EMPTY}
                        </TableCell>
                      ))}
                    </TableRow>
                  )}

                  <TableRow>
                    <TableCell className="sticky left-0 z-[1] bg-card text-xs whitespace-normal text-muted-foreground max-md:border-r">{t('compare.metrics.trend')}</TableCell>
                    {coins.map((c, idx) => (
                      <TableCell
                        key={c.slug}
                        className={cn('text-right', idx === bestScoreIdx && 'bg-up/10')}
                      >
                        <div className="inline-flex items-center justify-end gap-2">
                          <span className="font-semibold">
                            {c.compositeScore > 0 ? `+${c.compositeScore}` : c.compositeScore}
                          </span>
                          <TrendSignalBadge signal={c.trendSignal} />
                        </div>
                      </TableCell>
                    ))}
                  </TableRow>
                  {hiddenMetricCount > 0 && (
                    <TableRow className="hover:bg-transparent">
                      <TableCell
                        colSpan={coins.length + 1}
                        className="text-xs font-normal text-muted-foreground"
                      >
                        {t('compare.hiddenMetrics', { count: hiddenMetricCount })}
                      </TableCell>
                    </TableRow>
                  )}
                </TableBody>
              </Table>
            </CardContent>
          </Card>

          {/* Pairwise Correlation + What-If Simulator */}
          <div className={cn('grid gap-6', hasAnyCorrelation && 'lg:grid-cols-2')}>
            <Card>
              <CardHeader className={hasAnyCorrelation ? undefined : 'pb-3'}>
                <CardTitle className="text-base">{t('compare.correlationTitle')}</CardTitle>
                {hasAnyCorrelation && (
                  <CardDescription>{t('compare.correlationSubtitle')}</CardDescription>
                )}
              </CardHeader>
              <CardContent className={hasAnyCorrelation ? undefined : 'pt-0'}>
                {!hasAnyCorrelation ? (
                  <p className="text-xs text-muted-foreground">
                    {t('compare.correlationInsufficient')}
                  </p>
                ) : (
                <div className="overflow-x-auto">
                  <table className="w-full border-collapse text-xs tabular-nums">
                    <thead>
                      <tr className="border-b">
                        <th className="sticky left-0 z-[1] bg-card p-2 text-left text-muted-foreground" />
                        {coins.map((c) => (
                          <th key={c.slug} className="p-2 text-center font-semibold">
                            {c.symbol.toUpperCase()}
                          </th>
                        ))}
                      </tr>
                    </thead>
                    <tbody>
                      {coins.map((rowCoin) => (
                        <tr key={rowCoin.slug} className="border-b last:border-0">
                          <td className="sticky left-0 z-[1] bg-card p-2 font-semibold">{rowCoin.symbol.toUpperCase()}</td>
                          {coins.map((colCoin) => {
                            const isDiag = rowCoin.slug === colCoin.slug
                            const corr = getCorrelation(correlationMatrix, rowCoin.slug, colCoin.slug)
                            return (
                              <td
                                key={colCoin.slug}
                                className={cn(
                                  'border border-border/50 p-2.5 text-center',
                                  correlationCellClass(corr, isDiag),
                                )}
                              >
                                {corr != null ? formatDecimal(corr, 2) : EMPTY}
                              </td>
                            )
                          })}
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
                )}
              </CardContent>
            </Card>

            <WhatIfSimulator coins={coins} />
          </div>
        </>
      )}
    </div>
  )
}
