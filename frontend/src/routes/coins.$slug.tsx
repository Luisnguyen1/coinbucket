import { createFileRoute, Link } from '@tanstack/react-router'
import { ArrowLeft } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'

import { Badge } from '@/components/ui/badge'
import { Button, buttonVariants } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { useAuth } from '@/features/auth/hooks/use-auth'
import { marketQueries } from '@/features/market/api/market-api'
import { CandleChart } from '@/features/market/components/candle-chart'
import { CoinIcon } from '@/features/market/components/coin-icon'
import { CoinStats } from '@/features/market/components/coin-stats'
import { LivePrice } from '@/features/market/components/live-price'
import { PriceChange } from '@/features/market/components/price-change'
import { WatchButton } from '@/features/market/components/watch-button'
import { useCandles, useCoin } from '@/features/market/hooks/use-market-queries'
import { useWatchedSlugs } from '@/features/market/hooks/use-watchlist'
import { ApiError } from '@/lib/api/client'
import type { CandleInterval } from '@/lib/api/types'
import { cn } from '@/lib/utils'

const INTERVALS: CandleInterval[] = ['15m', '1h', '4h', '1d']

export const Route = createFileRoute('/coins/$slug')({
  // Start fetching while the route chunk loads; errors are handled by the component.
  loader: ({ context, params }) => {
    void context.queryClient.prefetchQuery(marketQueries.coin(params.slug))
  },
  component: CoinPage,
})

function CoinPage() {
  const { t } = useTranslation()
  const { slug } = Route.useParams()
  const [interval, setCandleInterval] = useState<CandleInterval>('1h')
  const { isAuthenticated } = useAuth()
  const watchedSlugs = useWatchedSlugs()
  const coin = useCoin(slug)
  const candles = useCandles(slug, interval)

  if (coin.isError) {
    const notFound = coin.error instanceof ApiError && coin.error.status === 404
    return (
      <div className="flex flex-col items-center gap-4 py-20 text-center">
        <h1 className="text-2xl font-semibold">
          {notFound ? t('market.coin.notFound') : t('market.coin.error')}
        </h1>
        <p className="text-sm text-muted-foreground">{coin.error.message}</p>
        <Link to="/" className={buttonVariants({ variant: 'outline' })}>
          {t('common.backToMarkets')}
        </Link>
      </div>
    )
  }

  if (!coin.data) {
    return (
      <div className="flex flex-col gap-6">
        <Skeleton className="h-16 w-72" />
        <Skeleton className="h-[440px]" />
      </div>
    )
  }

  const data = coin.data

  return (
    <div className="flex flex-col gap-6">
      <Link
        to="/"
        className="inline-flex w-fit items-center gap-1 text-sm text-muted-foreground hover:text-foreground"
      >
        <ArrowLeft aria-hidden className="size-4" /> {t('nav.markets')}
      </Link>

      <div className="flex flex-wrap items-end justify-between gap-4">
        <div className="flex items-center gap-3">
          <CoinIcon src={data.imageUrl} symbol={data.symbol} className="size-10" />
          <div className="flex flex-col">
            <div className="flex items-center gap-2">
              <h1 className="text-2xl font-semibold">{data.name}</h1>
              <span className="text-muted-foreground uppercase">{data.symbol}</span>
              {data.rank != null && <Badge variant="secondary">#{data.rank}</Badge>}
              {isAuthenticated && <WatchButton coin={data} watched={watchedSlugs.has(data.slug)} />}
            </div>
            <div className="flex items-baseline gap-3">
              <LivePrice valueUsd={data.price} className="-ml-1 text-3xl font-semibold" />
              <PriceChange value={data.change24hPct} />
            </div>
          </div>
        </div>
      </div>

      <div className="grid gap-6 lg:grid-cols-3">
        <Card className="lg:col-span-2">
          <CardHeader className="flex-row items-center justify-between">
            <CardTitle>{t('market.coin.chartTitle')}</CardTitle>
            <div className="flex gap-1" role="group" aria-label={t('market.coin.intervalLabel')}>
              {INTERVALS.map((i) => (
                <Button
                  key={i}
                  size="sm"
                  variant={i === interval ? 'secondary' : 'ghost'}
                  aria-pressed={i === interval}
                  onClick={() => setCandleInterval(i)}
                >
                  {i}
                </Button>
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

        <Card>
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
