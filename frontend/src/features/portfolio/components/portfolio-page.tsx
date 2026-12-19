import { Link } from '@tanstack/react-router'
import { useMemo, useState } from 'react'
import { useTranslation } from 'react-i18next'

import { buttonVariants } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table'
import { useMyAssets } from '@/features/trading/hooks/use-trading-queries'
import { AssetIcon } from '@/features/wallet/components/asset-icon'
import { useCountUp } from '@/features/wallet/hooks/use-count-up'
import { PriceChange } from '@/features/market/components/price-change'
import { useFormat, formatDecimal } from '@/lib/format'
import { cn } from '@/lib/utils'

import { PORTFOLIO_RANGES, type PortfolioRange } from '../api/portfolio-api'
import { usePortfolio, usePortfolioHistory } from '../hooks/use-portfolio-queries'
import { ValueAreaChart } from './value-area-chart'

/**
 * /portfolio — account value hero (count-up + 24h and period deltas), an amber
 * area chart with segmented range tabs, and the per-asset breakdown with a
 * stacked allocation bar and quiet per-row share bars. Honest empty state while
 * the hourly snapshot worker has nothing yet (snapshotsAvailable=false).
 */
export function PortfolioPage() {
  const { t } = useTranslation()
  const fmt = useFormat()
  const [range, setRange] = useState<PortfolioRange>(30)

  const summary = usePortfolio(true)
  const history = usePortfolioHistory(range, true)
  const assets = useMyAssets(true)

  const points = useMemo(() => history.data ?? [], [history.data])
  const animatedValue = useCountUp(summary.data ? Number(summary.data.currentValueUsd) : null)
  // A zero-value portfolio gets one compact state, not an empty chart plus a table of zeros.
  const isEmpty = summary.data != null && Number(summary.data.currentValueUsd) <= 0

  /** Change across the selected range: last snapshot vs first, real data only. */
  const periodDelta = useMemo(() => {
    if (points.length < 2) return null
    const first = Number(points[0]?.totalUsd)
    const last = Number(points[points.length - 1]?.totalUsd)
    if (!Number.isFinite(first) || !Number.isFinite(last) || first <= 0) return null
    return { percent: ((last - first) / first) * 100, usd: last - first }
  }, [points])

  /** Rows sorted by estimated value desc; share computed against the total. */
  const rows = useMemo(() => {
    const data = assets.data
    if (!data) return []
    const total = Number(data.estimatedUsdTotal)
    return data.balances
      .map((b) => ({
        asset: b.assetCode,
        amount: b.available,
        usd: data.estimatedUsdPerAsset[b.assetCode] ?? '0',
      }))
      .sort((a, b) => Number(b.usd) - Number(a.usd))
      .map((r) => ({ ...r, share: total > 0 ? (Number(r.usd) / total) * 100 : 0 }))
  }, [assets.data])

  return (
    <div className="flex flex-col gap-6">
      <div className="ambient-glow" aria-hidden />
      <div className="enter-up flex flex-col gap-1">
        <h1 className="text-2xl font-semibold tracking-tight">{t('portfolio.title')}</h1>
      </div>

      {summary.isError ? (
        <p className="py-10 text-center text-sm text-destructive">
          {t('portfolio.loadError', { message: summary.error.message })}
        </p>
      ) : (
        <>
          {/* An empty portfolio skips the value hero and shows one honest state below. */}
          {!isEmpty && (
          <section className="enter-up relative overflow-hidden rounded-xl border bg-card px-5 py-6 sm:px-7 sm:py-7">
            {summary.isLoading || animatedValue == null ? (
              <Skeleton className="skeleton-shimmer h-11 w-56 sm:h-12 sm:w-72" />
            ) : (
              <p
                className="text-4xl font-semibold tracking-tight tabular-nums sm:text-5xl"
                aria-live="polite"
              >
                {fmt.price(animatedValue)}
              </p>
            )}
            <div className="mt-2 flex flex-wrap items-center gap-x-4 gap-y-1 text-sm">
              <span className="text-muted-foreground">{t('portfolio.valueLabel')}</span>
              {summary.data?.change24hPct != null && (
                <PriceChange value={Number(summary.data.change24hPct)} />
              )}
              {summary.data && summary.data.change24hPct == null && (
                <span className="text-xs text-muted-foreground">{t('portfolio.noChange')}</span>
              )}
              {periodDelta && (
                <span
                  className={cn(
                    'tabular-nums',
                    periodDelta.percent > 0
                      ? 'text-up'
                      : periodDelta.percent < 0
                        ? 'text-down'
                        : 'text-muted-foreground',
                  )}
                >
                  {t('portfolio.rangeChange', { range })}:{' '}
                  <span className="font-medium">
                    {periodDelta.usd >= 0 ? '+' : ''}
                    {fmt.price(periodDelta.usd)} ({fmt.percent(periodDelta.percent)})
                  </span>
                </span>
              )}
            </div>
          </section>
          )}

          {isEmpty ? (
            <Card className="enter-up enter-delay-1">
              <CardContent className="flex flex-col items-center gap-4 px-6 py-12 text-center">
                <p className="text-base font-semibold">{t('portfolio.emptyTitle')}</p>
                <p className="max-w-md text-sm leading-relaxed text-muted-foreground">
                  {t('portfolio.emptyBody')}
                </p>
                <div className="flex flex-wrap items-center justify-center gap-2">
                  <Link
                    to="/trade/$pair"
                    params={{ pair: 'BTCUSDT' }}
                    className={buttonVariants({ variant: 'outline' })}
                  >
                    {t('trading.assets.cta')}
                  </Link>
                  <Link to="/wallet" className={buttonVariants({ variant: 'ghost' })}>
                    {t('nav.wallet')}
                  </Link>
                </div>
              </CardContent>
            </Card>
          ) : (
            <>
          {/* History chart */}
          <Card className="enter-up enter-delay-1">
            <CardHeader className="flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
              <CardTitle>{t('portfolio.chartTitle')}</CardTitle>
              <div
                role="group"
                aria-label={t('portfolio.rangeLabel')}
                className="flex w-fit gap-1 rounded-lg bg-muted p-1"
              >
                {PORTFOLIO_RANGES.map((r) => (
                  <button
                    key={r}
                    type="button"
                    aria-pressed={r === range}
                    onClick={() => setRange(r)}
                    className={cn(
                      'inline-flex h-8 items-center rounded-md px-3 text-sm font-medium transition-colors outline-none focus-visible:ring-[3px] focus-visible:ring-ring/50',
                      r === range
                        ? 'bg-background text-foreground'
                        : 'text-muted-foreground hover:text-foreground',
                    )}
                  >
                    {t(`portfolio.range_${r}`)}
                  </button>
                ))}
              </div>
            </CardHeader>
            <CardContent className={cn('transition-opacity', history.isFetching && 'opacity-70')}>
              {summary.data && !summary.data.snapshotsAvailable ? (
                <div className="flex flex-col items-center gap-1 py-16 text-center">
                  <p className="text-sm font-medium">{t('portfolio.snapshotsPendingTitle')}</p>
                  <p className="max-w-md text-sm leading-relaxed text-muted-foreground">
                    {t('portfolio.snapshotsPendingBody')}
                  </p>
                </div>
              ) : history.isError ? (
                <p className="py-16 text-center text-sm text-destructive">
                  {t('portfolio.loadError', { message: history.error.message })}
                </p>
              ) : points.length === 0 ? (
                history.isLoading ? (
                  <Skeleton className="skeleton-shimmer h-[280px]" />
                ) : (
                  <p className="py-16 text-center text-sm text-muted-foreground">
                    {t('portfolio.chartEmpty')}
                  </p>
                )
              ) : (
                <ValueAreaChart points={points} />
              )}
            </CardContent>
          </Card>

          {/* Per-asset breakdown */}
          <Card className="enter-up enter-delay-2">
            <CardHeader>
              <CardTitle>{t('portfolio.assetsTitle')}</CardTitle>
            </CardHeader>
            <CardContent className="px-0">
              {assets.isError ? (
                <p className="px-6 py-10 text-center text-sm text-destructive">
                  {t('portfolio.loadError', { message: assets.error.message })}
                </p>
              ) : !assets.data ? (
                <div className="flex flex-col gap-2 px-6">
                  {Array.from({ length: 4 }, (_, i) => (
                    <Skeleton key={i} className="skeleton-shimmer h-10 w-full" />
                  ))}
                </div>
              ) : rows.length === 0 ? (
                <div className="flex flex-col items-center gap-4 px-6 py-12 text-center">
                  <p className="text-base font-semibold">{t('portfolio.emptyTitle')}</p>
                  <p className="max-w-md text-sm leading-relaxed text-muted-foreground">
                    {t('portfolio.emptyBody')}
                  </p>
                  <Link
                    to="/trade/$pair"
                    params={{ pair: 'BTCUSDT' }}
                    className={buttonVariants({ variant: 'outline' })}
                  >
                    {t('trading.assets.cta')}
                  </Link>
                </div>
              ) : (
                <div className="flex flex-col gap-4">
                  {/* Stacked allocation bar in the chart palette, quiet alphas */}
                  <div className="px-6">
                    <div
                      role="img"
                      aria-label={t('portfolio.assetsTitle')}
                      className="flex h-2.5 w-full overflow-hidden rounded-full bg-muted"
                    >
                      {rows.map((row, i) => (
                        <span
                          key={row.asset}
                          className="h-full"
                          style={{
                            width: `${Math.min(100, row.share)}%`,
                            backgroundColor: `color-mix(in oklab, var(--chart-${(i % 4) + 1}) 70%, transparent)`,
                          }}
                          title={`${row.asset} — ${formatDecimal(row.share, 2)}%`}
                        />
                      ))}
                    </div>
                  </div>
                  <div className="overflow-x-auto">
                    <Table>
                      <TableHeader>
                        <TableRow>
                          <TableHead>{t('portfolio.colAsset')}</TableHead>
                          <TableHead className="text-right">{t('portfolio.colAmount')}</TableHead>
                          <TableHead className="text-right">{t('portfolio.colValue')}</TableHead>
                          <TableHead className="text-right">{t('portfolio.colShare')}</TableHead>
                        </TableRow>
                      </TableHeader>
                      <TableBody>
                        {rows.map((row, i) => (
                          <TableRow
                            key={row.asset}
                            className="transition-colors hover:bg-accent/40"
                          >
                            <TableCell>
                              <span className="flex items-center gap-2.5 font-medium">
                                <AssetIcon assetCode={row.asset} />
                                {row.asset}
                              </span>
                            </TableCell>
                            <TableCell className="text-right tabular-nums">
                              {fmtAmount(row.amount)}
                            </TableCell>
                            <TableCell className="text-right tabular-nums">
                              {fmt.price(Number(row.usd))}
                            </TableCell>
                            <TableCell>
                              <div className="flex items-center justify-end gap-2">
                                <span
                                  aria-hidden
                                  className="h-1.5 w-16 overflow-hidden rounded-full bg-muted"
                                >
                                  <span
                                    className="block h-full rounded-full transition-colors duration-500"
                                    style={{
                                      width: `${Math.min(100, row.share)}%`,
                                      backgroundColor: `color-mix(in oklab, var(--chart-${(i % 4) + 1}) 70%, transparent)`,
                                    }}
                                  />
                                </span>
                                <span className="w-14 text-right tabular-nums">
                                  {formatDecimal(row.share, 2)}%
                                </span>
                              </div>
                            </TableCell>
                          </TableRow>
                        ))}
                      </TableBody>
                    </Table>
                  </div>
                </div>
              )}
            </CardContent>
          </Card>
            </>
          )}
        </>
      )}
    </div>
  )
}

/** Crypto amounts: up to 8dp, no trailing-zero noise, grouped. */
function fmtAmount(value: string): string {
  const n = Number(value)
  if (!Number.isFinite(n)) return '—'
  return new Intl.NumberFormat('en-US', { maximumFractionDigits: 8 }).format(n)
}
