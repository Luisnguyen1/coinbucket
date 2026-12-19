import { createFileRoute, Link } from '@tanstack/react-router'
import { ArrowLeft, GitCompareArrows, SearchX, Sparkles } from 'lucide-react'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'

import { Badge } from '@/components/ui/badge'
import { Button, buttonVariants } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { analysisApi } from '@/features/analysis/analysis-api'
import { IndicatorPanel } from '@/features/analysis/components/indicator-panel'
import { OscillatorChart } from '@/features/analysis/components/oscillator-chart'
import { useAiDrawer } from '@/features/analysis/use-ai-drawer'
import { useCoinAnalysis } from '@/features/analysis/use-analysis-queries'
import { useAuth } from '@/features/auth/hooks/use-auth'
import { AlertsDialogButton } from '@/features/alerts/components/alerts-dialog'
import { marketQueries } from '@/features/market/api/market-api'
import { CandleChart } from '@/features/market/components/candle-chart'
import { OVERLAY_COLORS, type CandleChartOverlays } from '@/features/market/components/chart-overlays'
import { CoinIcon } from '@/features/market/components/coin-icon'
import { CoinStats } from '@/features/market/components/coin-stats'
import { DcaSimulator } from '@/features/market/components/dca-simulator'
import { LivePrice } from '@/features/market/components/live-price'
import { PriceChange } from '@/features/market/components/price-change'
import { ReferenceConverter } from '@/features/market/components/reference-converter'
import { WatchButton } from '@/features/market/components/watch-button'
import { useCandles, useCoin } from '@/features/market/hooks/use-market-queries'
import { useVisitorWatchedSlugs } from '@/features/market/hooks/use-watchlist'
import { ApiError } from '@/lib/api/client'
import type { CandleInterval } from '@/lib/api/types'
import { useFormat } from '@/lib/format'
import { DEFAULT_DESCRIPTION, seoMeta } from '@/lib/seo'
import { cn } from '@/lib/utils'
import { useTickerSubscription } from '@/features/market/hooks/use-ticker-subscription'

const INTERVALS: CandleInterval[] = ['15m', '1h', '4h', '1d']

/** Below this many candles the chart shows a sparse explanatory line under the canvas. */
const SPARSE_CANDLE_NOTE = 40

const OVERLAY_OPTIONS: Array<{
  key: keyof CandleChartOverlays
  label: string
  color: string
}> = [
  { key: 'sma7', label: 'SMA 7', color: OVERLAY_COLORS.sma7 },
  { key: 'sma25', label: 'SMA 25', color: OVERLAY_COLORS.sma25 },
  { key: 'ema12', label: 'EMA 12', color: OVERLAY_COLORS.ema12 },
  { key: 'bollinger', label: 'Bollinger', color: OVERLAY_COLORS.bollinger },
]

export const Route = createFileRoute('/coins/$slug')({
  // Start fetching while the route chunk loads; errors are handled by the component.
  loader: async ({ context, params }) => {
    try {
      return await context.queryClient.ensureQueryData(marketQueries.coin(params.slug))
    } catch {
      return undefined // the component renders its own error/404 state
    }
  },
  // SEO: coin name + live price in the title (VI default market, see lib/seo.ts).
  head: ({ loaderData }) =>
    loaderData
      ? seoMeta({
          title: `Giá ${loaderData.name} (${loaderData.symbol}) hôm nay | CoinBucket`,
          description: `Giá ${loaderData.name} (${loaderData.symbol}) hiện tại ${usd(loaderData.price)} — vốn hóa thị trường, khối lượng 24h, biến động giá và biểu đồ trực tiếp trên CoinBucket.`,
        })
      : seoMeta({ title: 'CoinBucket', description: DEFAULT_DESCRIPTION }),
  component: CoinPage,
})

/** Plain USD text for meta copy (no display-currency conversion — crawlers see USD). */
function usd(value: number): string {
  return new Intl.NumberFormat('en-US', {
    style: 'currency',
    currency: 'USD',
    maximumFractionDigits: Math.abs(value) >= 1 ? 2 : 6,
  }).format(value)
}


function CoinPage() {
  const { t } = useTranslation()
  const { time } = useFormat()
  const { slug } = Route.useParams()
  const [interval, setCandleInterval] = useState<CandleInterval>('1h')
  const [overlays, setOverlays] = useState<CandleChartOverlays>({
    sma7: true,
    sma25: false,
    ema12: false,
    bollinger: false,
  })
  const openAiDrawer = useAiDrawer((s) => s.openWith)
  const { isAuthenticated } = useAuth()
  // Star column semantics for everyone (server set signed in, guest set otherwise).
  const watchedSlugs = useVisitorWatchedSlugs()
  const coin = useCoin(slug)
  const candles = useCandles(slug, interval)
  const analysisQuery = useCoinAnalysis(slug, interval)
  useTickerSubscription([slug])

  // Record a page-view beacon once per slug visit for Market Trending counters.
  useEffect(() => {
    analysisApi.recordView(slug)
  }, [slug])

  const toggleOverlay = (key: keyof CandleChartOverlays) => {
    setOverlays((prev) => ({ ...prev, [key]: !prev[key] }))
  }

  if (coin.isError) {
    const notFound = coin.error instanceof ApiError && coin.error.status === 404
    return (
      <div className="flex flex-col items-center gap-4 py-20 text-center">
        <span
          aria-hidden
          className="flex size-12 items-center justify-center rounded-full bg-muted"
        >
          <SearchX className="size-6 text-muted-foreground" />
        </span>
        <h1 className="text-2xl font-semibold">
          {notFound ? t('market.coin.notFound') : t('market.coin.error')}
        </h1>
        <p className="max-w-md text-sm text-muted-foreground">{coin.error.message}</p>
        <Link to="/" className={buttonVariants({ variant: 'outline' })}>
          {t('common.backToMarkets')}
        </Link>
      </div>
    )
  }

  if (!coin.data) {
    return (
      <div className="flex flex-col gap-6" aria-busy>
        <Skeleton className="h-5 w-32" />
        <div className="flex items-center gap-4">
          <Skeleton className="size-14 rounded-full" />
          <div className="flex flex-col gap-2">
            <Skeleton className="h-7 w-64" />
            <Skeleton className="h-9 w-44" />
          </div>
        </div>
        <div className="grid gap-6 lg:grid-cols-3">
          <Skeleton className="h-[460px] rounded-lg lg:col-span-2" />
          <Skeleton className="h-[460px] rounded-lg" />
        </div>
      </div>
    )
  }

  const data = coin.data
  // The DCA card is hidden entirely while there are not enough candles to simulate (PICKS #5).
  const dcaReady =
    (candles.data ?? []).filter((c) => Number.isFinite(c.close) && c.close > 0).length >= 2

  return (
    <div className="flex flex-col gap-6">
      <Link
        to="/"
        className="group inline-flex w-fit items-center gap-1.5 text-sm text-muted-foreground transition-colors hover:text-foreground"
      >
        <ArrowLeft
          aria-hidden
          className="size-4 transition-transform duration-150 group-hover:-translate-x-0.5"
        />{' '}
        {t('nav.markets')}
      </Link>

      {/* Header: brand mark with a soft halo, live price with direction. */}
      <header className="enter-up flex flex-wrap items-start justify-between gap-x-6 gap-y-4">
        <div className="flex items-center gap-4">
          {/* Halo is a pseudo-element so the decorative glow never widens the layout box. */}
          <span className="relative inline-flex before:absolute before:inset-0 before:-z-10 before:scale-[1.9] before:rounded-full before:bg-primary/10 before:blur-lg dark:before:bg-primary/15">
            <CoinIcon
              src={data.imageUrl}
              symbol={data.symbol}
              slug={data.slug}
              className="size-12 text-base md:size-14"
            />
          </span>
          <div className="flex flex-col gap-1.5">
            <div className="flex flex-wrap items-center gap-2">
              <h1 className="text-2xl font-semibold tracking-tight md:text-3xl">{data.name}</h1>
              <span className="text-sm text-muted-foreground">{data.symbol}</span>
              {data.rank != null && <Badge variant="secondary">#{data.rank}</Badge>}
              <WatchButton coin={data} watched={watchedSlugs.has(data.slug)} />
              {isAuthenticated && (
                <AlertsDialogButton slug={data.slug} symbol={data.symbol} name={data.name} />
              )}
            </div>
            <div className="flex flex-wrap items-baseline gap-3">
              <LivePrice
                valueUsd={data.price}
                className="-ml-1 text-3xl font-semibold tracking-tight md:text-4xl"
              />
              <PriceChange value={data.change24hPct} />
            </div>
            <div className="flex flex-wrap items-center gap-x-3 gap-y-1.5 pt-0.5 text-xs text-muted-foreground">
              <span className="tabular-nums">
                {t('market.updatedAt', { time: time(data.lastUpdatedAt) })}
              </span>
            </div>
            {data.categories.length > 0 && (
              <div
                className="flex flex-wrap items-center gap-1.5 pt-0.5"
                role="list"
                aria-label={t('market.coin.categories')}
              >
                {data.categories.map((category) => (
                  <Badge
                    key={category.id}
                    variant="outline"
                    className="text-muted-foreground"
                    role="listitem"
                  >
                    {category.name}
                  </Badge>
                ))}
              </div>
            )}
          </div>
        </div>

        <div className="grid w-full grid-cols-2 gap-2 sm:flex sm:w-auto sm:flex-wrap sm:items-center">
          <Link
            to="/compare"
            search={{ coins: `${slug},${slug === 'bitcoin' ? 'ethereum' : 'bitcoin'}` }}
            className={buttonVariants({ variant: 'outline', size: 'sm' })}
          >
            <GitCompareArrows aria-hidden className="size-4" />
            {t('market.analysis.compareAction')}
          </Link>
          <Button
            type="button"
            size="sm"
            onClick={() => openAiDrawer([slug], 'comprehensive')}
          >
            <Sparkles aria-hidden className="size-4" />
            {t('market.analysis.askAiAction')}
          </Button>
        </div>
      </header>

      {/* items-start: the stats card keeps its own height instead of stretching to the chart. */}
      <div className="grid items-start gap-6 lg:grid-cols-3">
        <Card className="enter-up enter-delay-1 min-w-0 lg:col-span-2">
          <CardHeader className="flex-row flex-wrap items-center justify-between gap-3">
            <CardTitle>{t('market.coin.chartTitle')}</CardTitle>
            <div className="flex flex-wrap items-center gap-2">
              <div
                className="flex flex-wrap items-center gap-1"
                role="group"
                aria-label={t('market.analysis.overlays')}
              >
                {OVERLAY_OPTIONS.map((opt) => {
                  const active = Boolean(overlays[opt.key])
                  return (
                    <button
                      key={opt.key}
                      type="button"
                      aria-pressed={active}
                      onClick={() => toggleOverlay(opt.key)}
                      className={cn(
                        'inline-flex h-7 items-center gap-1.5 rounded-md border px-2 text-xs font-medium transition-colors focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none',
                        active
                          ? 'border-foreground/25 bg-secondary text-foreground'
                          : 'border-border bg-transparent text-muted-foreground hover:text-foreground',
                      )}
                    >
                      <span
                        aria-hidden
                        className="size-2 rounded-full"
                        style={{ backgroundColor: opt.color, opacity: active ? 1 : 0.4 }}
                      />
                      {opt.label}
                    </button>
                  )
                })}
              </div>

              <div
                className="flex gap-0.5 rounded-lg border bg-muted/40 p-0.5"
                role="group"
                aria-label={t('market.coin.intervalLabel')}
              >
                {INTERVALS.map((i) => (
                  <button
                    key={i}
                    type="button"
                    aria-pressed={i === interval}
                    onClick={() => setCandleInterval(i)}
                    className={cn(
                      'h-7 rounded-md px-2.5 text-xs font-medium tabular-nums transition-colors duration-150 focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none',
                      i === interval
                        ? 'bg-card text-foreground'
                        : 'text-muted-foreground hover:text-foreground',
                    )}
                  >
                    {i}
                  </button>
                ))}
              </div>
            </div>
          </CardHeader>
          <CardContent
            className={cn('min-w-0 overflow-hidden', candles.isFetching && 'opacity-70 transition-opacity')}
          >
            {candles.isError ? (
              <p className="py-20 text-center text-sm text-muted-foreground">
                {t('market.coin.chartUnavailable')}
              </p>
            ) : candles.data && candles.data.length === 0 ? (
              <p className="py-20 text-center text-sm text-muted-foreground">
                {t('market.coin.noHistory')}
              </p>
            ) : candles.data ? (
              <>
                <CandleChart candles={candles.data} overlays={overlays} height={400} />
                {candles.data.length < SPARSE_CANDLE_NOTE && (
                  <p className="pt-2 text-[11px] text-muted-foreground">
                    {t('market.coin.chartSparse', {
                      time: time(new Date(Math.min(...candles.data.map((c) => c.time)) * 1000)),
                      count: candles.data.length,
                    })}
                  </p>
                )}
                <OscillatorChart series={analysisQuery.data?.series} />
              </>
            ) : (
              <Skeleton className="h-[380px]" />
            )}
          </CardContent>
        </Card>

        <div className="flex min-w-0 flex-col gap-6">
          <Card className="enter-up enter-delay-2">
            <CardHeader>
              <CardTitle>{t('market.coin.statsTitle')}</CardTitle>
            </CardHeader>
            <CardContent>
              <CoinStats coin={data} />
            </CardContent>
          </Card>
          {/* Fills the column beside the tall chart instead of leaving a dead gap (CB4-11). */}
          <ReferenceConverter coin={data} />
        </div>
      </div>

      {dcaReady && <DcaSimulator coin={data} candles={candles.data ?? []} />}

      <IndicatorPanel slug={slug} symbol={data.symbol} interval={interval} />
    </div>
  )
}
