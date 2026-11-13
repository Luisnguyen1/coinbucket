import { useMemo, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link } from '@tanstack/react-router'
import { Wallet } from 'lucide-react'

import { buttonVariants } from '@/components/ui/button'
import { Skeleton } from '@/components/ui/skeleton'
import { Switch } from '@/components/ui/switch'
import {
  Table,
  TableBody,
  TableCell,
  TableFooter,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table'
import { useFormat } from '@/lib/format'

import { useMyAssets } from '../hooks/use-trading-queries'
import { useCountUp } from '../hooks/use-count-up'
import { dec } from '../lib/math'
import { AssetIcon } from './asset-icon'

/** Balances under 1 USD are hidden when the toggle is on. */
const SMALL_BALANCE_USD = 1

/**
 * /assets — wallet overview: per-asset available/locked balances, estimated USD
 * values and a total row in the active display currency. Honest empty state:
 * testnet funds arrive via admin adjustments; deposits ship in a later phase.
 */
export function AssetsPage() {
  const { t } = useTranslation()
  const fmt = useFormat()
  const assetsQuery = useMyAssets(true)
  const [hideSmall, setHideSmall] = useState(true)

  const data = assetsQuery.data
  const rows = useMemo(() => {
    if (!data) return []
    return data.balances
      .map((balance) => ({
        ...balance,
        estimatedUsd: data.estimatedUsdPerAsset[balance.assetCode] ?? '0',
      }))
      .filter((row) => !hideSmall || Number(row.estimatedUsd) >= SMALL_BALANCE_USD)
  }, [data, hideSmall])

  // Balance hero: count-up on first paint only (≤800ms, tabular, no layout
  // shift); later refreshes snap — a balance update must not re-run a showy
  // animation (DESIGN.md elevation layer).
  const totalUsd = data ? Number(data.estimatedUsdTotal) : null
  const counted = useCountUp(totalUsd !== null && Number.isFinite(totalUsd) ? totalUsd : null)
  const shownTotal = counted ?? totalUsd

  return (
    <div className="flex flex-col gap-6">
      <div className="flex flex-wrap items-end justify-between gap-3">
        <div className="flex flex-col gap-1">
          <h1 className="text-2xl font-semibold tracking-tight">{t('trading.assets.title')}</h1>
          <p className="text-sm text-muted-foreground">{t('trading.assets.subtitle')}</p>
        </div>
        <label className="flex items-center gap-2 text-sm text-muted-foreground">
          <Switch
            checked={hideSmall}
            onCheckedChange={setHideSmall}
            aria-label={t('trading.assets.hideSmall')}
          />
          {t('trading.assets.hideSmall')}
        </label>
      </div>

      {assetsQuery.isError ? (
        <p className="py-10 text-center text-sm text-destructive">
          {t('trading.assets.loadError', { message: assetsQuery.error.message })}
        </p>
      ) : !data ? (
        <div className="flex flex-col gap-2">
          <Skeleton className="h-14 w-72" />
          {Array.from({ length: 5 }, (_, i) => (
            <Skeleton key={i} className="h-12 w-full" />
          ))}
        </div>
      ) : (
        <>
          {/* Balance hero: the page's one big numeral, quiet count beside it. */}
          <section aria-label={t('trading.assets.totalValue')} className="flex flex-col gap-1">
            <span className="text-xs text-muted-foreground">
              {t('trading.assets.totalValue')}
            </span>
            <div className="flex flex-wrap items-baseline gap-x-3 gap-y-1">
              <span className="text-3xl font-semibold tracking-tight tabular-nums">
                {shownTotal !== null ? fmt.price(shownTotal) : '—'}
              </span>
              <span className="text-xs text-muted-foreground">
                {t('trading.assets.assetsCount', { total: data.balances.length })}
              </span>
            </div>
          </section>

            {data.balances.length === 0 ? (
              <div className="flex flex-col items-center gap-4 rounded-xl border bg-card px-6 py-14 text-center">
                <span
                  aria-hidden
                  className="flex size-12 items-center justify-center rounded-full bg-accent text-muted-foreground"
                >
                  <Wallet className="size-5" />
                </span>
                <h2 className="text-base font-semibold">{t('trading.assets.emptyTitle')}</h2>
                <p className="max-w-md text-sm leading-relaxed text-muted-foreground">
                  {t('trading.assets.emptyBody')}
                </p>
                <Link
                  to="/trade/$pair"
                  params={{ pair: 'BTCUSDT' }}
                  className={buttonVariants({ variant: 'outline' })}
                >
                  {t('trading.assets.cta')}
                </Link>
              </div>
            ) : rows.length === 0 ? (
              <p className="py-10 text-center text-sm text-muted-foreground">
                {t('trading.assets.allHidden')}
              </p>
            ) : (
              <div className="rounded-xl border bg-card">
                <Table>
                  <TableHeader>
                    <TableRow>
                      <TableHead>{t('trading.assets.colAsset')}</TableHead>
                      <TableHead className="text-right">{t('trading.assets.colAvailable')}</TableHead>
                      <TableHead className="text-right">{t('trading.assets.colLocked')}</TableHead>
                      <TableHead className="text-right">{t('trading.assets.colEstimated')}</TableHead>
                      <TableHead className="text-right">{t('trading.assets.colTotal')}</TableHead>
                    </TableRow>
                  </TableHeader>
                  <TableBody>
                    {rows.map((row) => (
                      <TableRow key={row.assetCode}>
                        <TableCell>
                          <span className="flex items-center gap-2.5">
                            <AssetIcon asset={row.assetCode} className="size-5" />
                            <span className="font-medium">{row.assetCode}</span>
                          </span>
                        </TableCell>
                        <TableCell className="text-right tabular-nums">
                          {fmtAmount(row.available)}
                        </TableCell>
                        <TableCell className="text-right text-muted-foreground tabular-nums">
                          {fmtAmount(row.locked)}
                        </TableCell>
                        <TableCell className="text-right tabular-nums">
                          {fmt.price(Number(row.estimatedUsd))}
                        </TableCell>
                        <TableCell className="text-right tabular-nums">
                          {fmtAmount(totalOf(row.available, row.locked))}
                        </TableCell>
                      </TableRow>
                    ))}
                  </TableBody>
                  <TableFooter>
                    <TableRow>
                      <TableCell colSpan={3} className="font-medium">
                        {t('trading.assets.totalRow')}
                      </TableCell>
                      <TableCell className="text-right font-semibold tabular-nums">
                        {fmt.price(Number(data.estimatedUsdTotal))}
                      </TableCell>
                      <TableCell />
                    </TableRow>
                  </TableFooter>
                </Table>
              </div>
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

/** available + locked via decimal.js (never float). */
function totalOf(available: string, locked: string): string {
  const a = dec(available)
  const b = dec(locked)
  if (!a || !b) return '—'
  return a.plus(b).toFixed()
}
