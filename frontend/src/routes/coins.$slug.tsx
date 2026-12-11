import { createFileRoute, Link } from '@tanstack/react-router'
import { ArrowLeft, SearchX } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'

import { Badge } from '@/components/ui/badge'
import { buttonVariants } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { useAuth } from '@/features/auth/hooks/use-auth'
import { AlertsDialogButton } from '@/features/alerts/components/alerts-dialog'
import { marketQueries } from '@/features/market/api/market-api'
import { CandleChart } from '@/features/market/components/candle-chart'
import { CoinIcon } from '@/features/market/components/coin-icon'
import { CoinStats } from '@/features/market/components/coin-stats'
import { LivePrice } from '@/features/market/components/live-price'
import { PriceChange } from '@/features/market/components/price-change'
import { WatchButton } from '@/features/market/components/watch-button'
import { useCandles, useCoin } from '@/features/market/hooks/use-market-queries'
import { StaleBadge } from '@/features/market/components/stale-badge'
import { useVisitorWatchedSlugs } from '@/features/market/hooks/use-watchlist'
import { ApiError } from '@/lib/api/client'
import type { CandleInterval } from '@/lib/api/types'
import { DEFAULT_DESCRIPTION, seoMeta } from '@/lib/seo'
import { cn } from '@/lib/utils'
import { useTickerSubscription } from '@/features/market/hooks/use-ticker-subscription'

const INTERVALS: CandleInterval[] = ['15m', '1h', '4h', '1d']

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
  const { slug } = Route.useParams()
  const [interval, setCandleInterval] = useState<CandleInterval>('1h')
  const { isAuthenticated } = useAuth()
  // Star column semantics for everyone (server set signed in, guest set otherwise).
  const watchedSlugs = useVisitorWatchedSlugs()
  const coin = useCoin(slug)
  const candles = useCandles(slug, interval)
  useTickerSubscription([slug])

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
          <span className="relative inline-flex">
            <span
              aria-hidden
              className="absolute inset-0 -z-10 scale-[1.9] rounded-full bg-primary/10 blur-lg dark:bg-primary/15"
            />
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
              <span className="text-sm text-muted-foreground uppercase">{data.symbol}</span>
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
              <StaleBadge className="self-center" />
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
      </header>

      <div className="grid gap-6 lg:grid-cols-3">
        <Card className="enter-up enter-delay-1 lg:col-span-2">
          <CardHeader className="flex-row items-center justify-between">
            <CardTitle>{t('market.coin.chartTitle')}</CardTitle>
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
          </CardHeader>
          <CardContent className={cn(candles.isFetching && 'opacity-70 transition-opacity')}>
            {candles.isError ? (
              <p className="py-20 text-center text-sm text-muted-foreground">
                {t('market.coin.chartUnavailable')}
              </p>
            ) : candles.data && candles.data.length === 0 ? (
              <p className="py-20 text-center text-sm text-muted-foreground">
                {t('market.coin.noHistory')}
              </p>
            ) : candles.data ? (
              <CandleChart candles={candles.data} />
            ) : (
              <Skeleton className="h-[380px]" />
            )}
          </CardContent>
        </Card>

        <Card className="enter-up enter-delay-2">
          <CardHeader>
            <CardTitle>{t('market.coin.statsTitle')}</CardTitle>
          </CardHeader>
          <CardContent>
            <CoinStats coin={data} />
          </CardContent>
        </Card>
      </div>
    </div>
  )
}
